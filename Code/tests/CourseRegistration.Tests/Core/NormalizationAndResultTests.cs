using CourseRegistration.Core.Common;
using CourseRegistration.Core.Results;

namespace CourseRegistration.Tests.Core;

/// <summary>UT-NRM-01, UT-NRM-02 (normalisation) and UT-RES-01 (result types).</summary>
public sealed class NormalizationAndResultTests
{
    [Fact]
    public void UT_NRM_01_Email_is_trimmed_and_lower_cased()
    {
        Assert.True(EmailAddress.TryNormalize("  Ava.Smith@Example.TEST ", out var normalized));
        Assert.Equal("ava.smith@example.test", normalized);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("ava@")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("ava smith@example.test")]
    public void UT_NRM_01_Invalid_emails_are_rejected(string? email) =>
        Assert.False(EmailAddress.TryNormalize(email, out _));

    [Fact]
    public void UT_NRM_01_Emails_longer_than_254_characters_are_rejected()
    {
        const string suffix = "@example.test";
        var email = new string('a', 255 - suffix.Length) + suffix;

        Assert.Equal(255, email.Length);
        Assert.False(EmailAddress.TryNormalize(email, out _));
        Assert.True(EmailAddress.TryNormalize(email[1..], out _)); // 254 characters is allowed
    }

    [Fact]
    public void UT_NRM_02_Course_code_is_upper_cased()
    {
        Assert.True(CourseCode.TryNormalize("cs201", out var normalized));
        Assert.Equal("CS201", normalized);
        Assert.True(CourseCode.TryNormalize("CS-201-A", out _));
    }

    [Theory]
    [InlineData("C")]
    [InlineData("TOO-LONG-CODE-1234567")]
    [InlineData("CS 201")]
    [InlineData(" CS201")]
    [InlineData("")]
    [InlineData(null)]
    public void UT_NRM_02_Invalid_course_codes_are_rejected(string? code) =>
        Assert.False(CourseCode.TryNormalize(code, out _));

    [Fact]
    public void UT_RES_01_Failure_preserves_the_code_and_details()
    {
        Result<int> result = new Error(ErrorCode.PrerequisitesNotMet, "Missing prerequisites.") { MissingPrerequisites = ["CS101"] };

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.PrerequisitesNotMet, result.Error.Code);
        Assert.Equal(["CS101"], result.Error.MissingPrerequisites!);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void UT_RES_01_Success_carries_the_value()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Validation_error_carries_field_messages()
    {
        var error = Error.Validation("learnerId", "learnerId must be a positive integer.");

        Assert.Equal(ErrorCode.ValidationFailed, error.Code);
        Assert.Equal(["learnerId must be a positive integer."], error.ValidationErrors!["learnerId"]);
    }
}
