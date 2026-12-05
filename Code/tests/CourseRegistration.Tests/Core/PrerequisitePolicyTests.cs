using CourseRegistration.Core.DomainServices;

namespace CourseRegistration.Tests.Core;

/// <summary>UT-PRE-01 … UT-PRE-06: the all-of, case-insensitive eligibility rule (A1, D-015).</summary>
public sealed class PrerequisitePolicyTests
{
    [Theory]
    [InlineData("CS101,MA101", "CS101,MA101", "")]          // UT-PRE-01 all completed
    [InlineData("CS101,MA101", "CS101", "MA101")]           // UT-PRE-02 one missing
    [InlineData("MA101,CS101", "", "CS101,MA101")]          // UT-PRE-03 nothing completed; ordinal order
    [InlineData("CS101", "cs101", "")]                      // UT-PRE-04 case-insensitive
    [InlineData("", "", "")]                                // UT-PRE-05 no prerequisites
    [InlineData("CS101", "CS101,PH100", "")]                // UT-PRE-06 extra completions ignored
    public void Missing_returns_the_uncompleted_codes_in_ordinal_order(string required, string completed, string expectedMissing)
    {
        var missing = PrerequisitePolicy.Missing(Split(required), Split(completed));

        Assert.Equal(Split(expectedMissing), missing);
        Assert.Equal(expectedMissing.Length == 0, PrerequisitePolicy.IsEligible(Split(required), Split(completed)));
    }

    [Fact]
    public void Missing_codes_are_reported_upper_case_and_once()
    {
        var missing = PrerequisitePolicy.Missing(["cs101", "CS101"], []);

        Assert.Equal(["CS101"], missing);
    }

    private static string[] Split(string csv) => csv.Length == 0 ? [] : csv.Split(',');
}
