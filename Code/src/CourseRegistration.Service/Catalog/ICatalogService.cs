using CourseRegistration.Core.Results;

namespace CourseRegistration.Service.Catalog;

/// <summary>
/// The minimal course catalog: create and read courses and offerings (D-007). There are no update or
/// delete operations, so capacity and prerequisites are immutable (D-025).
/// </summary>
public interface ICatalogService
{
    /// <summary>
    /// Creates a course. Fails with <see cref="ErrorCode.ValidationFailed"/>, <see cref="ErrorCode.CourseCodeExists"/>
    /// or <see cref="ErrorCode.UnknownPrerequisite"/> (a prerequisite not in the catalog, or the course itself).
    /// </summary>
    Task<Result<CourseView>> CreateCourseAsync(CreateCourseCommand command, CancellationToken cancellationToken = default);

    /// <summary>Lists every course, ordered by code.</summary>
    Task<IReadOnlyList<CourseView>> ListCoursesAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets a course by code, case-insensitively. Fails with <see cref="ErrorCode.CourseNotFound"/>.</summary>
    Task<Result<CourseView>> GetCourseAsync(string courseCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an offering of an existing course. Fails with <see cref="ErrorCode.ValidationFailed"/> or
    /// <see cref="ErrorCode.CourseNotFound"/>.
    /// </summary>
    Task<Result<OfferingView>> CreateOfferingAsync(CreateOfferingCommand command, CancellationToken cancellationToken = default);

    /// <summary>Lists offerings with seat counts, optionally only those of one course.</summary>
    Task<IReadOnlyList<OfferingView>> ListOfferingsAsync(string? courseCode, CancellationToken cancellationToken = default);

    /// <summary>Gets an offering with seat counts. Fails with <see cref="ErrorCode.OfferingNotFound"/>.</summary>
    Task<Result<OfferingView>> GetOfferingAsync(int offeringId, CancellationToken cancellationToken = default);
}
