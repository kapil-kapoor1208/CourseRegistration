using System.Net;
using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>Courses and offerings. Set-up goes through the API as the registrar (D-030).</summary>
[Binding]
public sealed class CatalogSteps(AcceptanceContext context)
{
    /// <summary>Creates each course in the table (columns: code, title, prerequisites).</summary>
    [Given("the catalog contains the following courses:")]
    public async Task GivenTheCatalogContainsCourses(DataTable courses)
    {
        ArgumentNullException.ThrowIfNull(courses);
        foreach (var row in courses.Rows)
        {
            var response = await context.SendAsync(HttpMethod.Post, "/api/courses", AcceptanceContext.AdminToken, new
            {
                code = row["code"],
                title = row["title"],
                prerequisiteCourseCodes = AcceptanceContext.SplitList(row["prerequisites"]),
            });
            Assert.True(response.Status == HttpStatusCode.Created, $"Creating course {row["code"]} failed: {response}");
        }
    }

    /// <summary>Creates an offering and remembers its id under <paramref name="name"/>.</summary>
    [Given("an offering {string} of course {string} for term {string} with capacity {int}")]
    public async Task GivenAnOffering(string name, string courseCode, string term, int capacity)
    {
        var response = await context.SendAsync(HttpMethod.Post, "/api/offerings", AcceptanceContext.AdminToken, new { courseCode, term, capacity });
        Assert.True(response.Status == HttpStatusCode.Created, $"Creating offering {name} failed: {response}");
        context.AddOffering(name, response.Json["id"]!.GetValue<int>());
    }

    [When("an anonymous client lists the courses")]
    public Task WhenAnAnonymousClientListsTheCourses() =>
        context.SendAsync(HttpMethod.Get, "/api/courses", token: null);

    [When("{string} lists the courses")]
    public Task WhenLearnerListsTheCourses(string learner) =>
        context.SendAsync(HttpMethod.Get, "/api/courses", context.Learner(learner).Token);

    [When("{string} views the offering {string}")]
    public Task WhenLearnerViewsTheOffering(string learner, string offering) =>
        context.SendAsync(HttpMethod.Get, $"/api/offerings/{context.Offering(offering)}", context.Learner(learner).Token);
}
