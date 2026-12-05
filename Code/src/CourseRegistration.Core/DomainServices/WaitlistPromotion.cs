namespace CourseRegistration.Core.DomainServices;

/// <summary>
/// The promotion decision (DESIGN.md §6.2, D-009, D-033): given the free seats and the FIFO waitlist,
/// decide who is promoted and who is skipped and removed.
/// </summary>
/// <remarks>
/// <para>
/// A pure function: it neither changes its inputs nor performs I/O, so FIFO order and the
/// skip-and-remove policy are unit-tested without a database (UT-WP-01 … UT-WP-09).
/// </para>
/// <para>
/// Candidates are considered only while a seat remains. A learner behind the filled seats is never
/// evaluated, so an ineligible learner further back is <b>not</b> removed early (UT-WP-08): eligibility
/// is checked lazily, when the learner reaches the head (AS-10).
/// </para>
/// </remarks>
public static class WaitlistPromotion
{
    /// <summary>Plans the promotions for <paramref name="seats"/> free seats.</summary>
    /// <param name="seats">The number of free seats; zero or more.</param>
    /// <param name="waitlist">The waitlisted candidates in FIFO order (ascending queue number).</param>
    /// <param name="prerequisiteCodes">The course's prerequisite codes.</param>
    /// <returns>The promoted and skipped registrations, each in FIFO order.</returns>
    public static PromotionPlan Plan(int seats, IReadOnlyList<WaitlistCandidate> waitlist, IReadOnlyCollection<string> prerequisiteCodes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seats);
        ArgumentNullException.ThrowIfNull(waitlist);
        ArgumentNullException.ThrowIfNull(prerequisiteCodes);

        if (seats == 0 || waitlist.Count == 0)
        {
            return PromotionPlan.Empty;
        }

        var promoted = new List<Entities.Registration>();
        var skipped = new List<SkippedCandidate>();
        var remainingSeats = seats;

        foreach (var candidate in waitlist)
        {
            if (remainingSeats == 0)
            {
                break;
            }

            var missing = PrerequisitePolicy.Missing(prerequisiteCodes, candidate.CompletedCourseCodes);
            if (missing.Count == 0)
            {
                promoted.Add(candidate.Registration);
                remainingSeats--;
            }
            else
            {
                skipped.Add(new SkippedCandidate(candidate.Registration, missing));
            }
        }

        return new PromotionPlan(promoted, skipped);
    }
}
