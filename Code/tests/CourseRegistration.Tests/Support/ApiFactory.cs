using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CourseRegistration.Tests.Support;

/// <summary>
/// Hosts the real API in memory (US-0.5). By default it runs in the <c>Testing</c> environment with the
/// Development token scheme, fixed test tokens and its own InMemory database, so instances are isolated.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Registrar (Admin) token.</summary>
    public const string AdminToken = "test-admin-token";

    /// <summary>Token of learner Ava (<c>ava@example.test</c>).</summary>
    public const string AvaToken = "test-ava-token";

    /// <summary>Token of learner Ben (<c>ben@example.test</c>).</summary>
    public const string BenToken = "test-ben-token";

    /// <summary>A Learner token whose email has no learner record (A11).</summary>
    public const string GhostToken = "test-ghost-token";

    /// <summary>Ava's token, but with her email in a different case (AT-LID-07).</summary>
    public const string AvaUpperCaseToken = "test-ava-upper-token";

    private readonly string _environment;
    private readonly Dictionary<string, string?> _settings;
    private readonly Action<IServiceCollection>? _configureServices;

    /// <summary>Creates a factory.</summary>
    /// <param name="environment">The host environment; <c>Testing</c> unless a test needs Production.</param>
    /// <param name="settings">Configuration to add or override.</param>
    /// <param name="configureServices">Service overrides applied after the application's registrations.</param>
    /// <param name="includeDevTokens">Whether to configure the test tokens.</param>
    public ApiFactory(
        string environment = "Testing",
        IDictionary<string, string?>? settings = null,
        Action<IServiceCollection>? configureServices = null,
        bool includeDevTokens = true)
    {
        _environment = environment;
        _configureServices = configureServices;
        _settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Persistence:InMemoryDatabaseName"] = $"api-tests-{Guid.NewGuid():N}",
        };

        if (includeDevTokens)
        {
            AddToken(0, AdminToken, "registrar@example.test", "Admin");
            AddToken(1, AvaToken, "ava@example.test", "Learner");
            AddToken(2, BenToken, "ben@example.test", "Learner");
            AddToken(3, GhostToken, "ghost@example.test", "Learner");
            AddToken(4, AvaUpperCaseToken, "AVA@Example.TEST", "Learner");
        }

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            _settings[key] = value;
        }
    }

    /// <summary>Every log message the host wrote, for logging-hygiene checks.</summary>
    public ConcurrentQueue<string> Logs { get; } = new();

    /// <summary>Creates a client that sends <paramref name="token"/> as a bearer token (none when null).</summary>
    public HttpClient CreateClient(string? token)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    /// <summary>Runs <paramref name="action"/> against the host's database.</summary>
    public async Task<T> Db<T>(Func<RegistrationDbContext, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<RegistrationDbContext>());
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment(_environment);
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.AddProvider(new QueueLoggerProvider(Logs)));
        if (_configureServices is not null)
        {
            builder.ConfigureTestServices(_configureServices);
        }
    }

    private void AddToken(int index, string token, string email, string role)
    {
        _settings[$"Authentication:DevTokens:{index}:Token"] = token;
        _settings[$"Authentication:DevTokens:{index}:Email"] = email;
        _settings[$"Authentication:DevTokens:{index}:Roles:0"] = role;
    }

    /// <summary>Captures formatted log messages, including exception text, into a queue.</summary>
    private sealed class QueueLoggerProvider(ConcurrentQueue<string> sink) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new QueueLogger(categoryName, sink);

        public void Dispose()
        {
        }

        private sealed class QueueLogger(string category, ConcurrentQueue<string> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                sink.Enqueue($"{logLevel} {category}: {formatter(state, exception)} {exception}");
        }
    }
}

/// <summary>
/// A Production-mode host: JWT bearer authentication against a locally generated signing key, and an
/// InMemory database in place of SQL Server so no server is needed (DESIGN.md §10.1, "Production steps").
/// </summary>
public static class ProductionHost
{
    /// <summary>Issuer of the test tokens.</summary>
    public const string Issuer = "https://login.example.test/tenant/v2.0";

    /// <summary>Audience of the API.</summary>
    public const string Audience = "api://course-registration";

    private static readonly SymmetricSecurityKey SigningKey = new(RandomNumberGenerator.GetBytes(32));

    /// <summary>The configuration a Production host needs. No Development tokens.</summary>
    public static Dictionary<string, string?> Settings() => new(StringComparer.Ordinal)
    {
        ["Authentication:Jwt:Authority"] = Issuer,
        ["Authentication:Jwt:Audience"] = Audience,
        ["ConnectionStrings:CourseRegistration"] = "Server=sql.example.test;Database=CourseRegistration;Integrated Security=true",
    };

    /// <summary>Creates a Production-mode factory.</summary>
    public static ApiFactory Create(IDictionary<string, string?>? extraSettings = null)
    {
        var settings = Settings();
        foreach (var (key, value) in extraSettings ?? new Dictionary<string, string?>())
        {
            settings[key] = value;
        }

        return new ApiFactory("Production", settings, ConfigureServices, includeDevTokens: false);
    }

    /// <summary>Creates a signed access token, as the identity provider would.</summary>
    /// <param name="email">The <c>email</c> claim; omitted when null.</param>
    /// <param name="roles">The <c>roles</c> claim.</param>
    /// <param name="audience">The audience; the API's by default.</param>
    /// <param name="preferredUsername">An optional <c>preferred_username</c> claim.</param>
    public static string CreateToken(string? email, string[] roles, string audience = Audience, string? preferredUsername = null)
    {
        var claims = new Dictionary<string, object> { ["roles"] = roles };
        if (email is not null)
        {
            claims["email"] = email;
        }

        if (preferredUsername is not null)
        {
            claims["preferred_username"] = preferredUsername;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Validate against the local key instead of downloading the provider's discovery document.
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(SigningKey);
            options.Configuration = configuration;
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            options.TokenValidationParameters.ValidIssuer = Issuer;
            options.TokenValidationParameters.IssuerSigningKey = SigningKey;
        });

        // Swap SQL Server for InMemory: remove every registration of the context's options, then add InMemory.
        var databaseName = $"prod-tests-{Guid.NewGuid():N}";
        foreach (var descriptor in services.Where(d =>
                     d.ServiceType == typeof(DbContextOptions<RegistrationDbContext>)
                     || d.ServiceType == typeof(DbContextOptions)
                     || d.ServiceType == typeof(IDbContextOptionsConfiguration<RegistrationDbContext>)).ToList())
        {
            services.Remove(descriptor);
        }

        services.AddDbContext<RegistrationDbContext>(options => options.UseInMemoryDatabase(databaseName));
    }
}
