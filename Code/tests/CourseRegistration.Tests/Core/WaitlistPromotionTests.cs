using CourseRegistration.Core.DomainServices;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Core;

/// <summary>
/// UT-WP-01 … UT-WP-09: the promotion decision. The waitlist is written as a compact string: each
/// learner is a letter followed by E (eligible: completed CS101) or I (ineligible), in FIFO order.
/// </summary>
public sealed class WaitlistPromotionTests
{
    private static readonly string[] Prerequisites = ["CS101"];

    [Theory]
    [InlineData("UT-WP-01 FIFO: earliest eligible is promoted", 1, "AE BE CE", "A", "")]
    [InlineData("UT-WP-02 ineligible head skipped, next promoted", 1, "AI BE", "B", "A")]
    [InlineData("UT-WP-03 consecutive ineligible skipped in order", 1, "AI BI CE", "C", "A B")]
    [InlineData("UT-WP-04 nobody eligible: seat stays open", 1, "AI BI", "", "A B")]
    [InlineData("UT-WP-05 empty waitlist", 1, "", "", "")]
    [InlineData("UT-WP-06 more seats than candidates", 3, "AE BE", "A B", "")]
    [InlineData("UT-WP-07 zero seats: nobody evaluated", 0, "AI BE", "", "")]
    [InlineData("UT-WP-08 stops once seats are filled", 1, "AE BI", "A", "")]
    public void Plan_promotes_and_skips_as_specified(string caseId, int seats, string waitlist, string expectedPromoted, string expectedSkipped)
    {
        var candidates = Candidates(waitlist);

        var plan = WaitlistPromotion.Plan(seats, candidates, Prerequisites);

        Assert.True(Names(expectedPromoted).SequenceEqual(plan.Promoted.Select(Name)), $"{caseId}: promoted");
        Assert.True(Names(expectedSkipped).SequenceEqual(plan.Skipped.Select(s => Name(s.Registration))), $"{caseId}: skipped");
        Assert.All(plan.Skipped, s => Assert.Equal(Prerequisites, s.MissingPrerequisites));
    }

    [Fact]
    public void UT_WP_09_Plan_is_pure_and_does_not_change_its_inputs()
    {
        var candidates = Candidates("AI BE");
        var before = candidates.Select(c => (c.Registration.Status, c.Registration.StatusReason, c.Registration.StatusChangedAt)).ToList();

        var plan = WaitlistPromotion.Plan(1, candidates, Prerequisites);

        Assert.Equal(["B"], plan.Promoted.Select(Name));
        Assert.Equal(["A"], plan.Skipped.Select(s => Name(s.Registration)));
        Assert.Equal(before, candidates.Select(c => (c.Registration.Status, c.Registration.StatusReason, c.Registration.StatusChangedAt)).ToList());
        Assert.All(candidates, c => Assert.Equal(RegistrationStatus.Waitlisted, c.Registration.Status));
    }

    [Fact]
    public void Plan_rejects_negative_seats() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WaitlistPromotion.Plan(-1, [], Prerequisites));

    /// <summary>Builds candidates; the learner id is the letter's position in the alphabet.</summary>
    private static List<WaitlistCandidate> Candidates(string waitlist) =>
        waitlist.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select((token, index) => new WaitlistCandidate(
                Registration.Waitlist(offeringId: 1, learnerId: token[0] - 'A' + 1, queueNumber: index + 1, TestClock.DefaultStart),
                token[1] == 'E' ? ["CS101"] : []))
            .ToList();

    private static string Name(Registration registration) => ((char)('A' + registration.LearnerId - 1)).ToString();

    private static string[] Names(string list) => list.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
