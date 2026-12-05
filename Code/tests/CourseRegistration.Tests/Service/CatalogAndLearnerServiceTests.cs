using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Results;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Service;

/// <summary>SVC-CAT-01, SVC-CAT-02, SVC-LRN-01 … SVC-LRN-03: catalog and learner rules.</summary>
public sealed class CatalogAndLearnerServiceTests : IAsyncLifetime
{
    private readonly ServiceTestHarness _harness = new();

    public Task InitializeAsync() => _harness.CreateCourseAsync("CS101");

    public async Task DisposeAsync()
    {
        await _harness.AssertInvariantsAsync();
        await _harness.DisposeAsync();
    }

    [Fact]
    public async Task SVC_CAT_01_Course_creation_rules()
    {
        var created = await _harness.Catalog(c => c.CreateCourseAsync(new("cs201", "Data Structures", ["cs101"])));
        Assert.Equal("CS201", created.Value.Code);
        Assert.Equal(["CS101"], created.Value.PrerequisiteCourseCodes);

        var duplicate = await _harness.Catalog(c => c.CreateCourseAsync(new("CS201", "Again", [])));
        var unknown = await _harness.Catalog(c => c.CreateCourseAsync(new("CS301", "Algorithms", ["CS999"])));
        var self = await _harness.Catalog(c => c.CreateCourseAsync(new("CS302", "Self", ["cs302"])));
        var invalid = await _harness.Catalog(c => c.CreateCourseAsync(new("C", " ", ["CS101", "cs101"])));

        Assert.Equal(ErrorCode.CourseCodeExists, duplicate.Error?.Code);
        Assert.Equal(ErrorCode.UnknownPrerequisite, unknown.Error?.Code);
        Assert.Equal(ErrorCode.UnknownPrerequisite, self.Error?.Code);
        Assert.Equal(ErrorCode.ValidationFailed, invalid.Error?.Code);
        Assert.Equal(["code", "prerequisiteCourseCodes", "title"], invalid.Error!.ValidationErrors!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["CS101", "CS201"], (await _harness.Catalog(c => c.ListCoursesAsync())).Select(c => c.Code));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public async Task SVC_CAT_02_Offering_capacity_must_be_1_to_1000(int capacity, bool valid)
    {
        var result = await _harness.Catalog(c => c.CreateOfferingAsync(new("CS101", "2027-Spring", capacity)));

        Assert.Equal(valid, result.IsSuccess);
        if (!valid)
        {
            Assert.Equal(ErrorCode.ValidationFailed, result.Error?.Code);
            Assert.True(result.Error!.ValidationErrors!.ContainsKey("capacity"));
        }
    }

    [Fact]
    public async Task SVC_CAT_02_Unknown_course_and_derived_seat_counts()
    {
        var unknown = await _harness.Catalog(c => c.CreateOfferingAsync(new("CS999", "2027-Spring", 5)));
        Assert.Equal(ErrorCode.CourseNotFound, unknown.Error?.Code);

        var offeringId = await _harness.CreateOfferingAsync("CS101", capacity: 2);
        var ava = await _harness.CreateLearnerAsync("Ava");
        await _harness.EnrollAsync(offeringId, ava, RegistrationStatus.Enrolled);

        var offering = await _harness.Catalog(c => c.GetOfferingAsync(offeringId));
        Assert.Equal(new(2, 1, 0, 1), offering.Value.Seats);
        Assert.Equal(1, (await _harness.Catalog(c => c.ListOfferingsAsync("cs101"))).Single().Seats.EnrolledCount);
        Assert.Empty(await _harness.Catalog(c => c.ListOfferingsAsync("CS999")));
        Assert.Equal(ErrorCode.OfferingNotFound, (await _harness.Catalog(c => c.GetOfferingAsync(99999))).Error?.Code);
    }

    [Fact]
    public async Task SVC_LRN_01_Email_is_normalised_and_unique_regardless_of_case_or_whitespace()
    {
        var first = await _harness.Learners(l => l.CreateAsync(new("ava@example.test", "Ava", [])));
        var upper = await _harness.Learners(l => l.CreateAsync(new("AVA@example.test", "Ava 2", [])));
        var padded = await _harness.Learners(l => l.CreateAsync(new("  ava@example.test ", "Ava 3", [])));
        var invalid = await _harness.Learners(l => l.CreateAsync(new("not-an-email", "Nobody", [])));

        Assert.Equal("ava@example.test", first.Value.Email);
        Assert.Equal(ErrorCode.LearnerEmailExists, upper.Error?.Code);
        Assert.Equal(ErrorCode.LearnerEmailExists, padded.Error?.Code);
        Assert.Equal(ErrorCode.ValidationFailed, invalid.Error?.Code);
    }

    [Fact]
    public async Task SVC_LRN_02_Replacing_completed_courses_does_not_affect_an_enrollment()
    {
        var offeringId = await _harness.CreateOfferingAsync("CS101", capacity: 2);
        var ava = await _harness.CreateLearnerAsync("Ava", "CS101", "MA101");
        await _harness.EnrollAsync(offeringId, ava, RegistrationStatus.Enrolled);

        var updated = await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(ava, ["ph100"]));

        Assert.Equal(["PH100"], updated.Value.CompletedCourseCodes);
        Assert.Equal(RegistrationStatus.Enrolled, (await _harness.Registrations(r => r.GetActiveAsync(offeringId, ava))).Value.Status);
        Assert.Equal(ErrorCode.LearnerNotFound, (await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(99999, []))).Error?.Code);
        Assert.Equal(ErrorCode.ValidationFailed, (await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(ava, null))).Error?.Code);
    }

    [Fact]
    public async Task SVC_LRN_03_Lookup_by_email_is_case_insensitive()
    {
        var ava = await _harness.CreateLearnerAsync("Ava");

        var found = await _harness.Learners(l => l.FindByEmailAsync("AVA@Example.test"));
        var missing = await _harness.Learners(l => l.FindByEmailAsync("nobody@example.test"));
        var malformed = await _harness.Learners(l => l.FindByEmailAsync("nobody"));

        Assert.Equal(ava, Assert.Single(found.Value).Id);
        Assert.Empty(missing.Value);
        Assert.Equal(ErrorCode.ValidationFailed, malformed.Error?.Code);
        Assert.Equal(ava, await _harness.Learners(l => l.FindIdByEmailAsync(" Ava@EXAMPLE.test ")));
        Assert.Equal(ErrorCode.LearnerNotFound, (await _harness.Learners(l => l.GetByEmailAsync("nobody@example.test"))).Error?.Code);
    }
}
