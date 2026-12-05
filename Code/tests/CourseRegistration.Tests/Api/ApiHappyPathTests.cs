using System.Net;
using System.Net.Http.Json;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Api;

/// <summary>API-01, API-06, API-07, API-08: every operation's success path through real HTTP.</summary>
public sealed class ApiHappyPathTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private HttpClient _admin = null!;
    private HttpClient _ava = null!;

    public Task InitializeAsync()
    {
        _admin = _factory.CreateClient(ApiFactory.AdminToken);
        _ava = _factory.CreateClient(ApiFactory.AvaToken);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.Db(async db =>
        {
            await InvariantChecker.AssertAllAsync(db);
            return true;
        });
        _admin.Dispose();
        _ava.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task API_01_All_16_operations_succeed_with_the_documented_status_and_Location_headers()
    {
        // Catalog
        var course = await _admin.PostAsJsonAsync("/api/courses", new { code = "cs101", title = "Intro", prerequisiteCourseCodes = Array.Empty<string>() });
        Assert.Equal("CS101", (string?)(await course.ExpectAsync(HttpStatusCode.Created))!["code"]);
        Assert.Equal("/api/courses/CS101", course.Headers.Location?.AbsolutePath);
        await _admin.CreateCourseAsync("CS201", "CS101");
        Assert.Equal(2, (await (await _ava.GetAsync("/api/courses")).ExpectAsync(HttpStatusCode.OK))!.AsArray().Count);
        Assert.Equal(["CS101"], (await (await _ava.GetAsync("/api/courses/cs201")).ExpectAsync(HttpStatusCode.OK))!["prerequisiteCourseCodes"]!.AsArray().Select(n => (string?)n));

        var offering = await _admin.PostAsJsonAsync("/api/offerings", new { courseCode = "CS201", term = "2027-Spring", capacity = 1 });
        var offeringBody = await offering.ExpectAsync(HttpStatusCode.Created);
        var offeringId = (int)offeringBody!["id"]!;
        Assert.Equal($"/api/offerings/{offeringId}", offering.Headers.Location?.AbsolutePath);
        Assert.Equal("CS201 title", (string?)offeringBody["courseTitle"]);
        Assert.Single((await (await _ava.GetAsync("/api/offerings")).ExpectAsync(HttpStatusCode.OK))!.AsArray());
        Assert.Equal(1, (int?)(await (await _ava.GetAsync($"/api/offerings/{offeringId}")).ExpectAsync(HttpStatusCode.OK))!["seats"]!["seatsAvailable"]);

        // Learners
        var learner = await _admin.PostAsJsonAsync("/api/learners", new { email = " Ava@Example.TEST ", displayName = "Ava", completedCourseCodes = new[] { "cs101" } });
        var ava = (int)(await learner.ExpectAsync(HttpStatusCode.Created))!["id"]!;
        Assert.Equal($"/api/learners/{ava}", learner.Headers.Location?.AbsolutePath);
        var ben = await _admin.CreateLearnerAsync("ben@example.test", "CS101");
        Assert.Equal(ava, (int?)(await (await _admin.GetAsync("/api/learners?email=AVA@example.test")).ExpectAsync(HttpStatusCode.OK))![0]!["id"]);
        Assert.Equal("ava@example.test", (string?)(await (await _ava.GetAsync("/api/learners/me")).ExpectAsync(HttpStatusCode.OK))!["email"]);
        Assert.Equal(ava, (int?)(await (await _ava.GetAsync($"/api/learners/{ava}")).ExpectAsync(HttpStatusCode.OK))!["id"]);
        var completed = await (await _admin.PutJsonAsync($"/api/learners/{ben}/completed-courses", new { completedCourseCodes = new[] { "CS101", "ma101" } })).ExpectAsync(HttpStatusCode.OK);
        Assert.Equal(["CS101", "MA101"], completed!["completedCourseCodes"]!.AsArray().Select(n => (string?)n));

        // Registrations: Ava enrolls (self), Ben is waitlisted (registrar on his behalf).
        var enrolled = await _ava.EnrollAsync(offeringId, ava);
        Assert.Equal("Enrolled", (string?)(await enrolled.ExpectAsync(HttpStatusCode.Created))!["status"]);
        Assert.Equal($"/api/offerings/{offeringId}/registrations/{ava}", enrolled.Headers.Location?.AbsolutePath);
        var waitlisted = await (await _admin.EnrollAsync(offeringId, ben)).ExpectAsync(HttpStatusCode.Created);
        Assert.Equal("Waitlisted", (string?)waitlisted!["status"]);
        Assert.Equal(1, (int?)waitlisted["waitlistPosition"]);

        Assert.Equal("Enrolled", (string?)(await (await _ava.GetAsync($"/api/offerings/{offeringId}/registrations/{ava}")).ExpectAsync(HttpStatusCode.OK))!["status"]);
        Assert.Equal(2, (await (await _admin.GetAsync($"/api/offerings/{offeringId}/registrations")).ExpectAsync(HttpStatusCode.OK))!.AsArray().Count);
        Assert.Equal(ben, (int?)(await (await _admin.GetAsync($"/api/offerings/{offeringId}/waitlist")).ExpectAsync(HttpStatusCode.OK))!["entries"]![0]!["learnerId"]);

        var drop = await (await _ava.DropAsync(offeringId, ava)).ExpectAsync(HttpStatusCode.OK);
        Assert.Equal("Enrolled", (string?)drop!["previousStatus"]);
        Assert.Equal("Dropped", (string?)drop["newStatus"]);
        Assert.Equal(ben, (int?)drop["promoted"]!["learnerId"]);
        Assert.Empty(drop["skipped"]!.AsArray());
        Assert.Equal(0, (int?)drop["seats"]!["seatsAvailable"]);
    }

    [Fact]
    public async Task API_06_Offering_listing_filters_by_course_and_reports_derived_seat_counts()
    {
        var s = await ApiScenario.CreateAsync(_factory);
        await _admin.CreateOfferingAsync("CS101", 3);
        await (await _ava.EnrollAsync(s.OfferingId, s.Ava)).ExpectAsync(HttpStatusCode.Created);

        var all = (await (await _ava.GetAsync("/api/offerings")).ExpectAsync(HttpStatusCode.OK))!.AsArray();
        var filtered = (await (await _ava.GetAsync("/api/offerings?courseCode=cs201")).ExpectAsync(HttpStatusCode.OK))!.AsArray();
        var unknown = (await (await _ava.GetAsync("/api/offerings?courseCode=NOPE1")).ExpectAsync(HttpStatusCode.OK))!.AsArray();

        Assert.Equal(2, all.Count);
        var seats = Assert.Single(filtered)!["seats"]!;
        Assert.Equal([2, 1, 0, 1], new[] { "capacity", "enrolledCount", "waitlistCount", "seatsAvailable" }.Select(k => (int)seats[k]!));
        Assert.Empty(unknown);
        Assert.All(all, o => Assert.True((int)o!["seats"]!["seatsAvailable"]! >= 0));
    }

    [Fact]
    public async Task API_07_Roster_filters_by_status_and_the_waitlist_is_ordered_with_positions()
    {
        var s = await ApiScenario.CreateAsync(_factory, capacity: 1);
        await (await _admin.EnrollAsync(s.OfferingId, s.Ava)).ExpectAsync(HttpStatusCode.Created);
        await (await _admin.EnrollAsync(s.OfferingId, s.Ben)).ExpectAsync(HttpStatusCode.Created);
        await (await _admin.EnrollAsync(s.OfferingId, s.Cara)).ExpectAsync(HttpStatusCode.Created);
        await (await _admin.DropAsync(s.OfferingId, s.Ava)).ExpectAsync(HttpStatusCode.OK); // Ben promoted

        var roster = (await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/registrations")).ExpectAsync(HttpStatusCode.OK))!.AsArray();
        var waitlistedOnly = (await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/registrations?status=Waitlisted")).ExpectAsync(HttpStatusCode.OK))!.AsArray();
        var waitlist = (await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/waitlist")).ExpectAsync(HttpStatusCode.OK))!["entries"]!.AsArray();

        Assert.Equal(["Enrolled", "Waitlisted", "Dropped"], roster.Select(r => (string?)r!["status"]));
        Assert.Equal("PromotedFromWaitlist", (string?)roster[0]!["statusReason"]);
        Assert.Equal(s.Cara, (int?)Assert.Single(waitlistedOnly)!["learnerId"]);
        Assert.Equal(1, (int?)waitlistedOnly[0]!["waitlistPosition"]);
        Assert.Equal([1], waitlist.Select(e => (int)e!["position"]!));
        await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/registrations?status=Bogus")).ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task API_08_Registration_waitlist_drop_and_roster_responses_never_expose_email()
    {
        var s = await ApiScenario.CreateAsync(_factory, capacity: 1);
        var bodies = new List<string>
        {
            await (await _admin.EnrollAsync(s.OfferingId, s.Ava)).Content.ReadAsStringAsync(),
            await (await _admin.EnrollAsync(s.OfferingId, s.Ben)).Content.ReadAsStringAsync(),
            await (await _admin.EnrollAsync(s.OfferingId, s.Ben)).Content.ReadAsStringAsync(), // 409 with currentRegistration
            await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/waitlist")).Content.ReadAsStringAsync(),
            await (await _admin.GetAsync($"/api/offerings/{s.OfferingId}/registrations")).Content.ReadAsStringAsync(),
            await (await _admin.DropAsync(s.OfferingId, s.Ava)).Content.ReadAsStringAsync(),
        };

        Assert.All(bodies, body =>
        {
            Assert.DoesNotContain("email", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@", body, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Each_factory_has_its_own_database()
    {
        await _admin.CreateCourseAsync("CS101");
        await using var other = new ApiFactory();
        using var otherAdmin = other.CreateClient(ApiFactory.AdminToken);

        Assert.Empty((await (await otherAdmin.GetAsync("/api/courses")).ExpectAsync(HttpStatusCode.OK))!.AsArray());
    }
}
