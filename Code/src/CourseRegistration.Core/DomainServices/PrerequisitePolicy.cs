using CourseRegistration.Core.Common;

namespace CourseRegistration.Core.DomainServices;

/// <summary>
/// The eligibility rule (DESIGN.md §2 A1, D-015): a learner is eligible for a course when their
/// completed course codes contain <b>all</b> of the course's prerequisite codes, compared
/// case-insensitively.
/// </summary>
/// <remarks>A pure function with no I/O, so it is unit-tested directly.</remarks>
public static class PrerequisitePolicy
{
    /// <summary>Returns the prerequisite codes the learner has not completed.</summary>
    /// <param name="requiredCodes">The course's prerequisite codes.</param>
    /// <param name="completedCodes">The learner's completed course codes.</param>
    /// <returns>
    /// The missing codes, upper-case, distinct and in ordinal order, so error messages and stored
    /// reasons are stable. Empty when the learner is eligible.
    /// </returns>
    public static IReadOnlyList<string> Missing(IEnumerable<string> requiredCodes, IEnumerable<string> completedCodes)
    {
        ArgumentNullException.ThrowIfNull(requiredCodes);
        ArgumentNullException.ThrowIfNull(completedCodes);

        var completed = completedCodes.ToHashSet(CourseCode.Comparer);
        return requiredCodes
            .Where(code => !completed.Contains(code))
            .Select(code => code.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Returns <see langword="true"/> when no prerequisite is missing.</summary>
    /// <param name="requiredCodes">The course's prerequisite codes.</param>
    /// <param name="completedCodes">The learner's completed course codes.</param>
    public static bool IsEligible(IEnumerable<string> requiredCodes, IEnumerable<string> completedCodes) =>
        Missing(requiredCodes, completedCodes).Count == 0;
}
