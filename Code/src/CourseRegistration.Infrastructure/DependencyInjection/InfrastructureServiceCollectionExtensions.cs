using CourseRegistration.Core.Abstractions;
using CourseRegistration.Infrastructure.Persistence;
using CourseRegistration.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CourseRegistration.Infrastructure.DependencyInjection;

/// <summary>Registers the persistence layer and selects the EF Core provider by environment (D-006).</summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>The environment name the test hosts use.</summary>
    public const string TestingEnvironment = "Testing";

    /// <summary>The connection string name used for SQL Server.</summary>
    public const string ConnectionStringName = "CourseRegistration";

    /// <summary>Configuration key for the InMemory database name.</summary>
    public const string InMemoryDatabaseNameKey = "Persistence:InMemoryDatabaseName";

    /// <summary>
    /// Adds <see cref="RegistrationDbContext"/>, the repositories and the unit of work.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>Development</b> and <b>Testing</b>: the EF Core InMemory provider. The database name comes
    /// from <c>Persistence:InMemoryDatabaseName</c>, so each test host can use its own database.</item>
    /// <item><b>Any other environment</b>: SQL Server, using the <c>CourseRegistration</c> connection string.
    /// It must come from a secret store or an environment variable (<c>ConnectionStrings__CourseRegistration</c>)
    /// and is never committed.</item>
    /// </list>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="environment">The hosting environment.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException">SQL Server is selected but no connection string is configured.</exception>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (UsesInMemoryDatabase(environment))
        {
            var databaseName = configuration[InMemoryDatabaseNameKey] ?? "CourseRegistration";
            services.AddDbContext<RegistrationDbContext>(options => options.UseInMemoryDatabase(databaseName));
        }
        else
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"Connection string '{ConnectionStringName}' is required outside Development. " +
                    $"Set it with the environment variable ConnectionStrings__{ConnectionStringName} or a secret store.");
            }

            services.AddDbContext<RegistrationDbContext>(options => options.UseSqlServer(connectionString));
        }

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ICourseRepository, EfCourseRepository>();
        services.AddScoped<IOfferingRepository, EfOfferingRepository>();
        services.AddScoped<ILearnerRepository, EfLearnerRepository>();
        services.AddScoped<IRegistrationRepository, EfRegistrationRepository>();
        return services;
    }

    /// <summary>Returns <see langword="true"/> for the environments that use the InMemory provider.</summary>
    public static bool UsesInMemoryDatabase(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsDevelopment() || environment.IsEnvironment(TestingEnvironment);
    }
}
