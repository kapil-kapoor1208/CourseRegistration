using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.Concurrency;
using CourseRegistration.Service.Learners;
using CourseRegistration.Service.Registrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CourseRegistration.Service.DependencyInjection;

/// <summary>Registers the application services.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the application services and their concurrency primitives. The persistence abstractions they
    /// depend on are registered separately by the Infrastructure layer.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Locks must be shared by every request in the process, so they are singletons.
        services.AddSingleton<OfferingLockProvider>();
        services.AddSingleton<LearnerCreationLock>();
        services.AddSingleton<CatalogWriteLock>();
        services.AddSingleton<ConcurrencyRetry>();

        // Tests replace the clock with a fixed one; production uses the system clock.
        services.TryAddSingleton(TimeProvider.System);

        // One instance per request, sharing the request's unit of work.
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ILearnerService, LearnerService>();
        services.AddScoped<IRegistrationService, RegistrationService>();
        return services;
    }
}
