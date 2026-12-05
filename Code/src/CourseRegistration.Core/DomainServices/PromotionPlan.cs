using CourseRegistration.Core.Entities;

namespace CourseRegistration.Core.DomainServices;

/// <summary>
/// A waitlisted registration offered to <see cref="WaitlistPromotion.Plan"/>, with the completed
/// courses of its learner.
/// </summary>
/// <param name="Registration">The <c>Waitlisted</c> registration.</param>
/// <param name="CompletedCourseCodes">The learner's completed course codes, at planning time.</param>
public sealed record WaitlistCandidate(Registration Registration, IReadOnlyCollection<string> CompletedCourseCodes);

/// <summary>A candidate that <see cref="WaitlistPromotion.Plan"/> decided to skip and remove.</summary>
/// <param name="Registration">The <c>Waitlisted</c> registration to remove.</param>
/// <param name="MissingPrerequisites">The prerequisite codes the learner is missing.</param>
public sealed record SkippedCandidate(Registration Registration, IReadOnlyList<string> MissingPrerequisites);

/// <summary>
/// The decision returned by <see cref="WaitlistPromotion.Plan"/>: who is promoted and who is skipped.
/// The plan only describes the decision; the Service layer applies it through the entity transitions.
/// </summary>
/// <param name="Promoted">Registrations to promote, in FIFO order.</param>
/// <param name="Skipped">Registrations to remove as ineligible, in FIFO order.</param>
public sealed record PromotionPlan(IReadOnlyList<Registration> Promoted, IReadOnlyList<SkippedCandidate> Skipped)
{
    /// <summary>A plan that changes nothing.</summary>
    public static PromotionPlan Empty { get; } = new([], []);
}
