using CourseRegistration.Core.Common;
using CourseRegistration.Core.Results;

namespace CourseRegistration.Service.Common;

/// <summary>
/// Collects field-level validation messages and turns them into a single
/// <see cref="ErrorCode.ValidationFailed"/> error.
/// </summary>
/// <remarks>
/// The API validates request shapes before the services run (check order, D-022). The services
/// validate again so they are safe to call from any entry point, and so they own the business-facing
/// rules such as normalisation.
/// </remarks>
internal sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    /// <summary><see langword="true"/> when at least one message was added.</summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>Adds a message for a field.</summary>
    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            messages = [];
            _errors[field] = messages;
        }

        messages.Add(message);
    }

    /// <summary>Checks a required, trimmed text field against a maximum length.</summary>
    public void RequireText(string field, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, $"{field} is required.");
        }
        else if (value.Trim().Length > maxLength)
        {
            Add(field, $"{field} must be at most {maxLength} characters.");
        }
    }

    /// <summary>
    /// Validates a list of course codes and returns their normalised forms. Reports malformed codes,
    /// duplicates (ignoring case) and lists longer than <paramref name="maxItems"/>.
    /// </summary>
    public IReadOnlyList<string> NormalizeCourseCodes(string field, IReadOnlyCollection<string>? codes, int maxItems)
    {
        if (codes is null)
        {
            return [];
        }

        if (codes.Count > maxItems)
        {
            Add(field, $"{field} may contain at most {maxItems} codes.");
        }

        var normalized = new List<string>(codes.Count);
        foreach (var code in codes)
        {
            if (CourseCode.TryNormalize(code, out var value))
            {
                normalized.Add(value);
            }
            else
            {
                Add(field, $"'{code}' is not a valid course code (2-20 letters, digits or hyphens).");
            }
        }

        if (normalized.Count != normalized.Distinct(StringComparer.Ordinal).Count())
        {
            Add(field, $"{field} must not contain duplicates.");
        }

        return normalized;
    }

    /// <summary>Builds the <see cref="ErrorCode.ValidationFailed"/> error.</summary>
    public Error ToError() =>
        Error.Validation(_errors.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.Ordinal));
}
