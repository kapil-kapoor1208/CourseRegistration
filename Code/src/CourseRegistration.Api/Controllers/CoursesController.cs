using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.Contracts;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Api.OpenApi;
using CourseRegistration.Service.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

/// <summary>Minimal course catalog: create and read courses (create and read only).</summary>
[Route("api/courses")]
[Tags("Catalog")]
public sealed class CoursesController(ICatalogService catalog) : ApiControllerBase
{
    /// <summary>List courses</summary>
    /// <remarks>**Access:** Any.</remarks>
    /// <response code="200">All courses, ordered by code.</response>
    [HttpGet]
    [Access(AccessAttribute.Any)]
    [ProducesResponseType<IReadOnlyList<CourseResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<CourseResponse>>> ListCourses(CancellationToken cancellationToken)
    {
        var courses = await catalog.ListCoursesAsync(cancellationToken).ConfigureAwait(false);
        return Ok(courses.Select(c => c.ToResponse()).ToList());
    }

    /// <summary>Create a course</summary>
    /// <remarks>**Access:** Admin. The code is stored upper-case. Every prerequisite must already exist in the catalog.</remarks>
    /// <param name="request">The course to create.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">Course created.</response>
    /// <response code="400">`VALIDATION_FAILED`: malformed body or invalid field values.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="409">`COURSE_CODE_EXISTS`: a course with this code already exists.</response>
    /// <response code="422">`UNKNOWN_PREREQUISITE`: a prerequisite is not in the catalog, or is the course itself.</response>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [Consumes("application/json")]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<CourseResponse>> CreateCourse([FromBody] CreateCourseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await catalog.CreateCourseAsync(
            new CreateCourseCommand(request.Code, request.Title, request.PrerequisiteCourseCodes ?? []),
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetCourse), new { courseCode = result.Value.Code }, result.Value.ToResponse())
            : ErrorResult(result.Error);
    }

    /// <summary>Get a course</summary>
    /// <remarks>**Access:** Any. The code is matched case-insensitively.</remarks>
    /// <param name="courseCode">The course code.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The course.</response>
    /// <response code="404">`COURSE_NOT_FOUND`.</response>
    [HttpGet("{courseCode}")]
    [Access(AccessAttribute.Any)]
    [ProducesResponseType<CourseResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<CourseResponse>> GetCourse(string courseCode, CancellationToken cancellationToken)
    {
        var result = await catalog.GetCourseAsync(courseCode, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }
}
