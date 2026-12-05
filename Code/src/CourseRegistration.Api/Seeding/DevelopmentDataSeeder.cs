using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.Learners;

namespace CourseRegistration.Api.Seeding;

/// <summary>
/// Seeds sample data in Development (US-0.2): three courses, two small offerings, and four learner records
/// whose emails match the Development tokens in <c>appsettings.Development.json</c>.
/// </summary>
/// <remarks>
/// The data goes through the application services, so it obeys every rule. The seeder runs only when
/// the catalog is empty, which on the InMemory provider means once per process start.
/// </remarks>
public static class DevelopmentDataSeeder
{
    /// <summary>Seeds the sample data if the catalog is empty.</summary>
    /// <param name="services">The application's root service provider.</param>
    /// <param name="cancellationToken">Cancels seeding.</param>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var learners = scope.ServiceProvider.GetRequiredService<ILearnerService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DevelopmentDataSeeder));

        if ((await catalog.ListCoursesAsync(cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return;
        }

        await Require(catalog.CreateCourseAsync(new("CS101", "Introduction to Programming", []), cancellationToken)).ConfigureAwait(false);
        await Require(catalog.CreateCourseAsync(new("CS201", "Data Structures", ["CS101"]), cancellationToken)).ConfigureAwait(false);
        await Require(catalog.CreateCourseAsync(new("CS401", "Advanced Algorithms", ["CS101"]), cancellationToken)).ConfigureAwait(false);
        var cs201 = await Require(catalog.CreateOfferingAsync(new("CS201", "2027-Spring", 2), cancellationToken)).ConfigureAwait(false);
        var cs401 = await Require(catalog.CreateOfferingAsync(new("CS401", "2027-Spring", 2), cancellationToken)).ConfigureAwait(false);

        // Learner A is eligible for CS201; Learner B is not (no CS101), which demonstrates the 422 rule.
        await Require(learners.CreateAsync(new("learner.a@example.test", "Learner A", ["CS101"]), cancellationToken)).ConfigureAwait(false);
        await Require(learners.CreateAsync(new("learner.b@example.test", "Learner B", []), cancellationToken)).ConfigureAwait(false);

        // Learners C and D are eligible for both offerings, so together with A they fill a capacity-2
        // offering and put a third learner on the waitlist, which demonstrates promotion on drop.
        await Require(learners.CreateAsync(new("learner.c@example.test", "Learner C", ["CS101"]), cancellationToken)).ConfigureAwait(false);
        await Require(learners.CreateAsync(new("learner.d@example.test", "Learner D", ["CS101"]), cancellationToken)).ConfigureAwait(false);

        logger.LogInformation(
            "Seeded Development data: courses CS101, CS201 and CS401, offerings {Cs201OfferingId} and {Cs401OfferingId} (capacity 2 each), four learners.",
            cs201.Id,
            cs401.Id);
    }

    private static async Task<T> Require<T>(Task<Core.Results.Result<T>> operation)
    {
        var result = await operation.ConfigureAwait(false);
        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException($"Seeding failed: {result.Error.Code} {result.Error.Message}");
    }
}
