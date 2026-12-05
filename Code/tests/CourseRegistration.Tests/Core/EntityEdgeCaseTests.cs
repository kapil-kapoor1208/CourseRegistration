using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Core;

/// <summary>
/// Edge cases of the Core entities and exceptions that the scenario tests do not reach: guard clauses,
/// the length limit on the removal reason, and the standard exception constructors.
/// </summary>
public sealed class EntityEdgeCaseTests
{
    [Theory]
    [InlineData("not-an-email")]
    [InlineData("two@@example.test")]
    public void Learner_Create_rejects_an_invalid_email(string email)
    {
        var error = Assert.Throws<ArgumentException>(() => Learner.Create(email, "Ava", []));
        Assert.Equal("email", error.ParamName);
    }

    [Fact]
    public void Learner_Create_normalises_email_and_exposes_completed_rows()
    {
        var learner = Learner.Create("  Ava@Example.TEST ", " Ava ", ["cs101", "CS101", "MA100"]);

        Assert.Equal("ava@example.test", learner.Email);
        Assert.Equal("Ava", learner.DisplayName);
        Assert.Equal(2, learner.CompletedCourses.Count);
        Assert.Equal(["CS101", "MA100"], learner.CompletedCourseCodes);
    }

    [Fact]
    public void RemoveIneligible_requires_at_least_one_missing_code()
    {
        var registration = Registration.Waitlist(1, 1, 1, TestClock.DefaultStart);
        Assert.Throws<ArgumentException>(() => registration.RemoveIneligible([], TestClock.DefaultStart));
        Assert.Equal(RegistrationStatus.Waitlisted, registration.Status);
    }

    [Fact]
    public void RemoveIneligible_truncates_a_very_long_reason_to_the_column_limit()
    {
        var registration = Registration.Waitlist(1, 1, 1, TestClock.DefaultStart);
        var missing = Enumerable.Range(0, 60).Select(i => $"COURSE-{i:D3}").ToList();

        registration.RemoveIneligible(missing, TestClock.DefaultStart);

        Assert.Equal(Registration.StatusReasonMaxLength, registration.StatusReason!.Length);
        Assert.StartsWith(Registration.PrerequisitesNotMetReasonPrefix, registration.StatusReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Exceptions_expose_the_standard_constructors()
    {
        var cause = new InvalidOperationException("cause");

        Assert.Equal("m", new ConcurrencyConflictException("m").Message);
        Assert.Same(cause, new ConcurrencyConflictException("m", cause).InnerException);

        Assert.Empty(new InvalidRegistrationTransitionException().Transition);
        Assert.Equal("m", new InvalidRegistrationTransitionException("m").Message);
        Assert.Same(cause, new InvalidRegistrationTransitionException("m", cause).InnerException);

        var specific = new InvalidRegistrationTransitionException("Drop", RegistrationStatus.Dropped);
        Assert.Equal("Drop", specific.Transition);
        Assert.Equal(RegistrationStatus.Dropped, specific.CurrentStatus);
    }
}
