using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace CourseRegistration.Core.Common;

/// <summary>
/// Validation and normalisation rules for course codes (DESIGN.md §2 A1, openapi <c>CourseCode</c>).
/// </summary>
/// <remarks>
/// A course code is 2–20 characters of letters, digits and hyphens. Codes are compared
/// case-insensitively, and are stored and returned upper-case.
/// </remarks>
public static partial class CourseCode
{
    /// <summary>Minimum length of a course code.</summary>
    public const int MinLength = 2;

    /// <summary>Maximum length of a course code.</summary>
    public const int MaxLength = 20;

    /// <summary>The pattern a course code must match, as published in the API contract.</summary>
    public const string Pattern = "^[A-Za-z0-9-]{2,20}$";

    /// <summary>Comparer to use wherever course codes are compared or de-duplicated.</summary>
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    /// <summary>Returns <see langword="true"/> when <paramref name="value"/> is a well-formed course code.</summary>
    /// <param name="value">The raw code, as supplied by a caller.</param>
    public static bool IsValid([NotNullWhen(true)] string? value) =>
        value is not null && CodeRegex().IsMatch(value);

    /// <summary>
    /// Validates <paramref name="value"/> and returns its canonical (upper-case) form.
    /// </summary>
    /// <param name="value">The raw code. Surrounding whitespace is <b>not</b> trimmed: a padded code is invalid.</param>
    /// <param name="normalized">The upper-case code when valid; otherwise an empty string.</param>
    /// <returns><see langword="true"/> when the code is valid.</returns>
    public static bool TryNormalize(string? value, out string normalized)
    {
        if (!IsValid(value))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = value.ToUpperInvariant();
        return true;
    }

    /// <summary>
    /// Returns the canonical form of a code already known to be valid.
    /// </summary>
    /// <exception cref="ArgumentException">The code is not well formed.</exception>
    public static string Normalize(string value) =>
        TryNormalize(value, out var normalized)
            ? normalized
            : throw new ArgumentException($"'{value}' is not a valid course code.", nameof(value));

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex CodeRegex();
}
