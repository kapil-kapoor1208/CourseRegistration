using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Enums;
using CourseRegistration.Infrastructure.DependencyInjection;
using CourseRegistration.Infrastructure.Persistence;
using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.DependencyInjection;
using CourseRegistration.Service.Learners;
using CourseRegistration.Service.Registrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CourseRegistration.Tests.Support;

/// <summary>
/// Hosts the Service and Infrastructure layers on a private InMemory database, with no HTTP and no
/// authentication. Each call to <see cref="InScopeAsync{T}"/> uses a fresh scope (and DbContext), just
/// like one HTTP request.
/// </summary>
public sealed class ServiceTestHarness : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    /// <summary>Builds the harness.</summary>
    /// <param name="configure">Optional extra registrations, for example a scripted unit of work.</param>
    public ServiceTestHarness(Action<IServiceCollection>? configure = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [InfrastructureServiceCollectionExtensions.InMemoryDatabaseNameKey] = $"service-tests-{Guid.NewGuid():N}",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddServices();
        services.AddInfrastructure(configuration, new TestHostEnvironment(InfrastructureServiceCollectionExtensions.TestingEnvironment));
        configure?.Invoke(services);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>The deterministic clock used by the services.</summary>
    public TestClock Clock { get; } = new();

    /// <summary>The root provider, for singletons such as the lock provider.</summary>
    public IServiceProvider Services => _provider;

    /// <summary>Runs <paramref name="action"/> in a new scope, like one request.</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        await using var scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    /// <summary>Runs <paramref name="action"/> with the registration service in a new scope.</summary>
    public Task<T> Registrations<T>(Func<IRegistrationService, Task<T>> action) =>
        InScopeAsync(sp => action(sp.GetRequiredService<IRegistrationService>()));

    /// <summary>Runs <paramref name="action"/> with the catalog service in a new scope.</summary>
    public Task<T> Catalog<T>(Func<ICatalogService, Task<T>> action) =>
        InScopeAsync(sp => action(sp.GetRequiredService<ICatalogService>()));

    /// <summary>Runs <paramref name="action"/> with the learner service in a new scope.</summary>
    public Task<T> Learners<T>(Func<ILearnerService, Task<T>> action) =>
        InScopeAsync(sp => action(sp.GetRequiredService<ILearnerService>()));

    /// <summary>Runs <paramref name="action"/> with a fresh DbContext, for assertions on stored data.</summary>
    public Task<T> Db<T>(Func<RegistrationDbContext, Task<T>> action) =>
        InScopeAsync(sp => action(sp.GetRequiredService<RegistrationDbContext>()));

    /// <summary>Creates a course; fails the test if the service rejects it.</summary>
    public async Task CreateCourseAsync(string code, params string[] prerequisites) =>
        Assert.True((await Catalog(c => c.CreateCourseAsync(new(code, $"{code} title", prerequisites)))).IsSuccess, $"Could not create course {code}.");

    /// <summary>Creates an offering and returns its id.</summary>
    public async Task<int> CreateOfferingAsync(string courseCode, int capacity, string term = "2027-Spring")
    {
        var result = await Catalog(c => c.CreateOfferingAsync(new(courseCode, term, capacity)));
        Assert.True(result.IsSuccess, $"Could not create an offering of {courseCode}.");
        return result.Value.Id;
    }

    /// <summary>Creates a learner (email <c>{name}@example.test</c>) and returns their id.</summary>
    public async Task<int> CreateLearnerAsync(string name, params string[] completed)
    {
        var result = await Learners(l => l.CreateAsync(new($"{name.ToLowerInvariant()}@example.test", name, completed)));
        Assert.True(result.IsSuccess, $"Could not create learner {name}.");
        return result.Value.Id;
    }

    /// <summary>Enrolls and asserts the expected status.</summary>
    public async Task<RegistrationView> EnrollAsync(int offeringId, int learnerId, RegistrationStatus expected)
    {
        var result = await Registrations(r => r.EnrollAsync(offeringId, learnerId));
        Assert.True(result.IsSuccess, $"Enroll of learner {learnerId} failed: {result.Error?.Code}.");
        Assert.Equal(expected, result.Value.Status);
        return result.Value;
    }

    /// <summary>Captures what "unchanged state" means for an offering: counts, waitlist order and every row.</summary>
    public Task<string> SnapshotAsync(int offeringId) => Db(async db =>
    {
        var offering = await db.Offerings.AsNoTracking().SingleAsync(o => o.Id == offeringId);
        var rows = await db.Registrations.AsNoTracking()
            .Where(r => r.OfferingId == offeringId)
            .OrderBy(r => r.Id)
            .Select(r => $"{r.Id}:{r.LearnerId}:{r.Status}:{r.QueueNumber}:{r.StatusReason}")
            .ToListAsync();
        return $"next={offering.NextQueueNumber};version={offering.Version};rows=[{string.Join(",", rows)}]";
    });

    /// <summary>Returns the status of each of the learner's registrations in the offering, oldest first.</summary>
    public Task<List<RegistrationStatus>> StatusesAsync(int offeringId, int learnerId) => Db(db =>
        db.Registrations.AsNoTracking()
            .Where(r => r.OfferingId == offeringId && r.LearnerId == learnerId)
            .OrderBy(r => r.Id)
            .Select(r => r.Status)
            .ToListAsync());

    /// <summary>Returns the waitlisted learner ids in FIFO order.</summary>
    public async Task<IReadOnlyList<int>> WaitlistAsync(int offeringId)
    {
        var waitlist = await Registrations(r => r.GetWaitlistAsync(offeringId));
        return waitlist.Value.Entries.Select(e => e.LearnerId).ToList();
    }

    /// <summary>Asserts every invariant on the stored data.</summary>
    public Task AssertInvariantsAsync() => Db(async db =>
    {
        await InvariantChecker.AssertAllAsync(db);
        return true;
    });

    /// <summary>Replaces the registered <see cref="IUnitOfWork"/> with a scripted decorator around the real one.</summary>
    public static Action<IServiceCollection> WithScript(SaveScript script) => services =>
    {
        services.AddScoped<IUnitOfWork>(sp => new ScriptedUnitOfWork(
            new global::CourseRegistration.Infrastructure.Repositories.EfUnitOfWork(sp.GetRequiredService<RegistrationDbContext>()),
            script));
    };

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    /// <summary>A minimal <see cref="IHostEnvironment"/> for building the layers without a host.</summary>
    public sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        /// <inheritdoc />
        public string EnvironmentName { get; set; } = environmentName;

        /// <inheritdoc />
        public string ApplicationName { get; set; } = "CourseRegistration.Tests";

        /// <inheritdoc />
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        /// <inheritdoc />
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
