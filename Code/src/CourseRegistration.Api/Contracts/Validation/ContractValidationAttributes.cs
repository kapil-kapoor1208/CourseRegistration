using System.ComponentModel.DataAnnotations;
using CourseRegistration.Core.Common;

namespace CourseRegistration.Api.Contracts.Validation;

/// <summary>
/// Validates a course code: 2–20 letters, digits or hyphens (openapi <c>CourseCode</c>).
/// <see langword="null"/> is valid; combine with <see cref="RequiredAttribute"/> when the value is required.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class CourseCodeAttribute : ValidationAttribute
{
    /// <summary>Creates the attribute with the default message.</summary>
    public CourseCodeAttribute()
        : base("{0} must be 2-20 letters, digits or hyphens.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value) => value is null || (value is string code && CourseCode.IsValid(code));
}

/// <summary>
/// Validates a list of course codes: each code well formed, no duplicates ignoring case, and at most
/// <see cref="MaxItems"/> items (openapi <c>uniqueItems</c> and <c>maxItems</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class CourseCodeListAttribute : ValidationAttribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="maxItems">The maximum number of codes.</param>
    public CourseCodeListAttribute(int maxItems)
    {
        MaxItems = maxItems;
    }

    /// <summary>The maximum number of codes.</summary>
    public int MaxItems { get; }

    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        ArgumentNullException.ThrowIfNull(validationContext);
        if (value is null)
        {
            return ValidationResult.Success;
        }

        var name = validationContext.DisplayName;
        if (value is not IReadOnlyCollection<string?> codes)
        {
            return new ValidationResult($"{name} must be a list of course codes.");
        }

        if (codes.Count > MaxItems)
        {
            return new ValidationResult($"{name} may contain at most {MaxItems} codes.");
        }

        var invalid = codes.Where(c => !CourseCode.IsValid(c)).ToList();
        if (invalid.Count > 0)
        {
            return new ValidationResult($"{name} contains invalid course codes: {string.Join(", ", invalid.Select(c => $"'{c}'"))}.");
        }

        return codes.Distinct(CourseCode.Comparer).Count() == codes.Count
            ? ValidationResult.Success
            : new ValidationResult($"{name} must not contain duplicates.");
    }
}

/// <summary>
/// Validates a learner email after trimming and lower-casing it (D-011).
/// <see langword="null"/> is valid; combine with <see cref="RequiredAttribute"/> when the value is required.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class LearnerEmailAttribute : ValidationAttribute
{
    /// <summary>Creates the attribute with the default message.</summary>
    public LearnerEmailAttribute()
        : base($"{{0}} must be a valid email address of at most {EmailAddress.MaxLength} characters.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value) => value is null || (value is string email && EmailAddress.TryNormalize(email, out _));
}
