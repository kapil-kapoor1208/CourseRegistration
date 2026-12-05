using System.Text.RegularExpressions;

namespace CourseRegistration.Core.Common;

/// <summary>
/// Validation and normalisation rules for learner email addresses (DESIGN.md §2 A10, D-011).
/// </summary>
/// <remarks>
/// <para>
/// Emails are trimmed and lower-cased before they are validated, stored or compared, so the
/// unique-email rule (invariant I8) is case-insensitive and ignores surrounding whitespace.
/// </para>
/// <para>
/// The format check is deliberately pragmatic (one <c>@</c>, a non-empty local part, a dotted
/// domain, no whitespace). Full RFC 5322 validation is out of scope; the identity provider is the
/// authority on real addresses.
/// </para>
/// </remarks>
public static partial class EmailAddress
{
    /// <summary>Maximum length of an email address (RFC 5321 path limit).</summary>
    public const int MaxLength = 254;

    /// <summary>
    /// Trims, lower-cases and validates <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The raw address, as supplied by a caller or a token claim.</param>
    /// <param name="normalized">The canonical address when valid; otherwise an empty string.</param>
    /// <returns><see langword="true"/> when the address is valid after normalisation.</returns>
    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim().ToLowerInvariant();
        if (candidate.Length > MaxLength || !EmailRegex().IsMatch(candidate))
        {
            return false;
        }

        normalized = candidate;
        return true;
    }

    /// <summary>
    /// Returns the canonical form of an address without validating its format. Use it to compare
    /// an address from a trusted source (such as a token claim) with stored addresses.
    /// </summary>
    /// <param name="value">The raw address.</param>
    public static string Canonicalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToLowerInvariant();
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();
}
