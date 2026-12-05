using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Infrastructure.DependencyInjection;
using CourseRegistration.Infrastructure.Persistence;
using CourseRegistration.Infrastructure.Repositories;
using CourseRegistration.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CourseRegistration.Tests.Infrastructure;

/// <summary>INF-01 … INF-04: provider selection, exception translation, repository queries and SQL Server DDL.</summary>
public sealed class InfrastructureTests
{
    private static readonly DateTimeOffset Now = TestClock.DefaultStart;

    [Theory]
    [InlineData("Development", "Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Testing", "Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Production", "Microsoft.EntityFrameworkCore.SqlServer")]
    public void INF_01_Provider_is_selected_by_environment(string environment, string expectedProvider)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                // A dummy value: building the context does not connect to the server.
                ["ConnectionStrings:CourseRegistration"] = "Server=sql.example.test;Database=CourseRegistration;Integrated Security=true",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddInfrastructure(configuration, new ServiceTestHarness.TestHostEnvironment(environment));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RegistrationDbContext>();

        Assert.Equal(expectedProvider, db.Database.ProviderName);
    }

    [Fact]
    public void INF_01_Production_without_a_connection_string_fails_fast()
    {
        var services = new ServiceCollection();
        var error = Assert.Throws<InvalidOperationException>(() =>
            services.AddInfrastructure(new ConfigurationBuilder().Build(), new ServiceTestHarness.TestHostEnvironment("Production")));

        Assert.Contains("ConnectionStrings__CourseRegistration", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task INF_02_DbUpdateConcurrencyException_is_translated_into_the_Core_exception()
    {
        await using var db = new RegistrationDbContext(new DbContextOptionsBuilder<RegistrationDbContext>()
            .UseInMemoryDatabase($"inf02-{Guid.NewGuid():N}")
            .AddInterceptors(new ThrowingSaveInterceptor())
            .Options);
        db.Courses.Add(Course.Create("CS101", "Intro", []));
        IUnitOfWork unitOfWork = new EfUnitOfWork(db);

        var error = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => unitOfWork.SaveChangesAsync());

        Assert.IsType<DbUpdateConcurrencyException>(error.InnerException);
    }

    [Fact]
    public async Task INF_03_Repository_queries_honour_status_and_FIFO_order()
    {
        await using var db = new RegistrationDbContext(new DbContextOptionsBuilder<RegistrationDbContext>()
            .UseInMemoryDatabase($"inf03-{Guid.NewGuid():N}")
            .Options);
        var course = Course.Create("CS101", "Intro", []);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        var offering = Offering.Create(course, "2027-Spring", 2);
        db.Offerings.Add(offering);
        for (var i = 1; i <= 6; i++)
        {
            db.Learners.Add(Learner.Create($"learner{i}@example.test", $"Learner {i}", []));
        }

        await db.SaveChangesAsync();

        // Learner 1: dropped then enrolled again. Learners 2-4 waitlisted, inserted out of queue order.
        var dropped = Registration.Enroll(offering.Id, 1, Now);
        dropped.Drop(Now);
        var third = Registration.Waitlist(offering.Id, 4, 3, Now);
        var first = Registration.Waitlist(offering.Id, 2, 1, Now);
        var second = Registration.Waitlist(offering.Id, 3, 2, Now);
        var left = Registration.Waitlist(offering.Id, 5, 4, Now);
        left.LeaveWaitlist(Now);
        db.Registrations.AddRange(dropped, Registration.Enroll(offering.Id, 1, Now), Registration.Enroll(offering.Id, 6, Now), third, first, second, left);
        await db.SaveChangesAsync();

        IRegistrationRepository repository = new EfRegistrationRepository(db);

        var active = await repository.GetActiveAsync(offering.Id, 1);
        Assert.Equal(RegistrationStatus.Enrolled, active?.Status);
        Assert.Null(await repository.GetActiveAsync(offering.Id, 5));
        Assert.Equal(new RegistrationCounts(2, 3), await repository.GetCountsAsync(offering.Id));
        Assert.Equal([2, 3, 4], (await repository.GetWaitlistAsync(offering.Id)).Select(r => r.LearnerId));
        Assert.Equal(2, await repository.GetWaitlistPositionAsync(offering.Id, 2));

        var roster = await repository.ListAsync(offering.Id, status: null);
        Assert.Equal(
            [RegistrationStatus.Enrolled, RegistrationStatus.Enrolled, RegistrationStatus.Waitlisted, RegistrationStatus.Waitlisted,
             RegistrationStatus.Waitlisted, RegistrationStatus.Dropped, RegistrationStatus.LeftWaitlist],
            roster.Select(r => r.Status));
        Assert.Equal([2, 3, 4], roster.Where(r => r.Status == RegistrationStatus.Waitlisted).Select(r => r.LearnerId));
    }

    [Fact]
    public void INF_04_SQL_Server_schema_contains_the_backstop_constraints()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        var script = db.Database.GenerateCreateScript();

        Assert.Contains("CREATE UNIQUE INDEX [UX_Registration_Offering_Learner_Active] ON [Registration] ([OfferingId], [LearnerId]) WHERE [Status] IN (N'Enrolled', N'Waitlisted')", script, StringComparison.Ordinal);
        Assert.Contains("CREATE UNIQUE INDEX [IX_Learner_Email] ON [Learner] ([Email])", script, StringComparison.Ordinal);
        Assert.Contains("CREATE UNIQUE INDEX [IX_Course_Code] ON [Course] ([Code])", script, StringComparison.Ordinal);
        Assert.Contains("CONSTRAINT [CK_Offering_Capacity] CHECK ([Capacity] BETWEEN 1 AND 1000)", script, StringComparison.Ordinal);
        Assert.Contains("CREATE INDEX [IX_Registration_Offering_Status_Queue] ON [Registration] ([OfferingId], [Status], [QueueNumber])", script, StringComparison.Ordinal);
    }

    [Fact]
    public void INF_04_The_committed_migration_matches_the_model()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.NotEmpty(db.Database.GetMigrations());
        Assert.False(db.Database.HasPendingModelChanges(), "The EF model has changed since the last migration; add a new migration.");
    }

    /// <summary>Simulates another writer winning the race, as SQL Server would report it.</summary>
    private sealed class ThrowingSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateConcurrencyException("Simulated: the row was changed by another writer.");
    }
}
