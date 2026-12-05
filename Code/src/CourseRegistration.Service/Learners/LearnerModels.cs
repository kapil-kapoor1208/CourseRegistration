namespace CourseRegistration.Service.Learners;

/// <summary>Input for creating a learner.</summary>
/// <param name="Email">Unique email; trimmed and lower-cased before it is checked and stored.</param>
/// <param name="DisplayName">Display name, 1–100 characters.</param>
/// <param name="CompletedCourseCodes">Codes of courses the learner has completed; may be empty.</param>
public sealed record CreateLearnerCommand(string? Email, string? DisplayName, IReadOnlyCollection<string>? CompletedCourseCodes);

/// <summary>A learner as returned to callers. Only the learner themself or an Admin may see it (D-023).</summary>
/// <param name="Id">The learner id used in URLs.</param>
/// <param name="Email">Normalised email.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="CompletedCourseCodes">Completed course codes in ordinal order.</param>
public sealed record LearnerView(int Id, string Email, string DisplayName, IReadOnlyList<string> CompletedCourseCodes);
