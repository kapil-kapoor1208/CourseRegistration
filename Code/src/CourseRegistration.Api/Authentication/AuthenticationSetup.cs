using CourseRegistration.Infrastructure.DependencyInjection;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace CourseRegistration.Api.Authentication;

/// <summary>
/// Registers exactly one authentication scheme, chosen by environment (D-012):
/// static Development tokens in Development and Testing, JWT bearer tokens everywhere else.
/// </summary>
public static class AuthenticationSetup
{
    /// <summary>Adds the authentication scheme for the current environment.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="environment">The hosting environment.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// Development tokens are configured outside Development and Testing, or the JWT settings are missing.
    /// </exception>
    public static IServiceCollection AddCourseRegistrationAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (UsesDevTokens(environment))
        {
            services.AddAuthentication(AuthConstants.DevBearerScheme)
                .AddScheme<DevBearerTokenOptions, DevBearerTokenHandler>(AuthConstants.DevBearerScheme, options =>
                {
                    foreach (var token in configuration.GetSection(AuthConstants.DevTokensSection).Get<List<DevTokenDefinition>>() ?? [])
                    {
                        options.Tokens.Add(token);
                    }
                });
            return services;
        }

        // Safeguard (DESIGN.md §8.2): refuse to start if Development tokens leak into a real environment.
        EnsureNoDevTokens(configuration, environment);

        var jwt = configuration.GetSection(AuthConstants.JwtSection);
        var authority = jwt["Authority"];
        var audience = jwt["Audience"];
        if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                $"'{AuthConstants.JwtSection}:Authority' and '{AuthConstants.JwtSection}:Audience' must be configured outside Development.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = true;

                // Keep the provider's claim names ("email", "roles") instead of mapping them to long URIs,
                // so the principal has the same shape as in Development (DESIGN.md §8.1).
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = AuthConstants.EmailClaim;
                options.TokenValidationParameters.RoleClaimType = AuthConstants.RoleClaim;
                options.TokenValidationParameters.ValidateIssuer = true;
                options.TokenValidationParameters.ValidateAudience = true;
                options.TokenValidationParameters.ValidateLifetime = true;
                options.TokenValidationParameters.ValidateIssuerSigningKey = true;
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromMinutes(1);
            });
        return services;
    }

    /// <summary>Returns <see langword="true"/> for the environments that accept static Development tokens.</summary>
    public static bool UsesDevTokens(IHostEnvironment environment) =>
        InfrastructureServiceCollectionExtensions.UsesInMemoryDatabase(environment);

    /// <summary>Throws when Development tokens are configured in an environment that must not accept them.</summary>
    /// <exception cref="InvalidOperationException">Development tokens are configured.</exception>
    public static void EnsureNoDevTokens(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        if (configuration.GetSection(AuthConstants.DevTokensSection).GetChildren().Any())
        {
            throw new InvalidOperationException(
                $"Development tokens ('{AuthConstants.DevTokensSection}') must not be configured in the '{environment.EnvironmentName}' environment. Refusing to start.");
        }
    }
}
