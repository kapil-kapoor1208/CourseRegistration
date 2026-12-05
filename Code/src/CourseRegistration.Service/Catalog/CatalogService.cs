using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Common;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Common;
using CourseRegistration.Service.Concurrency;

namespace CourseRegistration.Service.Catalog;

/// <summary>Default <see cref="ICatalogService"/>: validates, checks the catalog rules and saves once.</summary>
public sealed class CatalogService(
    ICourseRepository courses,
    IOfferingRepository offerings,
    IRegistrationRepository registrations,
    IUnitOfWork unitOfWork,
    CatalogWriteLock writeLock) : ICatalogService
{
    /// <summary>Maximum course title length.</summary>
    public const int TitleMaxLength = 200;

    /// <summary>Maximum number of prerequisites per course.</summary>
    public const int MaxPrerequisites = 20;

    /// <inheritdoc />
    public async Task<Result<CourseView>> CreateCourseAsync(CreateCourseCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = new ValidationErrors();
        if (!CourseCode.TryNormalize(command.Code, out var code))
        {
            validation.Add("code", "code must be 2-20 letters, digits or hyphens.");
        }

        validation.RequireText("title", command.Title, TitleMaxLength);
        var prerequisites = validation.NormalizeCourseCodes("prerequisiteCourseCodes", command.PrerequisiteCourseCodes, MaxPrerequisites);
        if (validation.HasErrors)
        {
            return validation.ToError();
        }

        // Serialise catalog writes so the duplicate-code check and the insert cannot interleave.
        using var _ = await writeLock.AcquireAsync(cancellationToken).ConfigureAwait(false);

        if (await courses.ExistsAsync(code, cancellationToken).ConfigureAwait(false))
        {
            return new Error(ErrorCode.CourseCodeExists, $"A course with code {code} already exists.");
        }

        if (prerequisites.Contains(code, StringComparer.Ordinal))
        {
            return new Error(ErrorCode.UnknownPrerequisite, $"Course {code} cannot be its own prerequisite.");
        }

        var existing = await courses.GetExistingCodesAsync(prerequisites, cancellationToken).ConfigureAwait(false);
        var unknown = prerequisites.Where(p => !existing.Contains(p)).ToList();
        if (unknown.Count > 0)
        {
            return new Error(ErrorCode.UnknownPrerequisite, $"These prerequisites are not in the catalog: {string.Join(", ", unknown)}.");
        }

        var course = Course.Create(code, command.Title!, prerequisites);
        courses.Add(course);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToView(course);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CourseView>> ListCoursesAsync(CancellationToken cancellationToken = default)
    {
        var all = await courses.ListAsync(cancellationToken).ConfigureAwait(false);
        return all.Select(ToView).ToList();
    }

    /// <inheritdoc />
    public async Task<Result<CourseView>> GetCourseAsync(string courseCode, CancellationToken cancellationToken = default)
    {
        // A malformed code cannot exist, so it is reported as not found (the contract has no 400 here).
        var course = CourseCode.TryNormalize(courseCode, out var code)
            ? await courses.GetByCodeAsync(code, cancellationToken).ConfigureAwait(false)
            : null;

        return course is null
            ? new Error(ErrorCode.CourseNotFound, $"Course {courseCode} does not exist.")
            : ToView(course);
    }

    /// <inheritdoc />
    public async Task<Result<OfferingView>> CreateOfferingAsync(CreateOfferingCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = new ValidationErrors();
        if (!CourseCode.TryNormalize(command.CourseCode, out var code))
        {
            validation.Add("courseCode", "courseCode must be 2-20 letters, digits or hyphens.");
        }

        validation.RequireText("term", command.Term, Offering.TermMaxLength);
        if (command.Capacity is < Offering.MinCapacity or > Offering.MaxCapacity)
        {
            validation.Add("capacity", $"capacity must be between {Offering.MinCapacity} and {Offering.MaxCapacity}.");
        }

        if (validation.HasErrors)
        {
            return validation.ToError();
        }

        using var _ = await writeLock.AcquireAsync(cancellationToken).ConfigureAwait(false);

        var course = await courses.GetByCodeAsync(code, cancellationToken).ConfigureAwait(false);
        if (course is null)
        {
            return new Error(ErrorCode.CourseNotFound, $"Course {code} does not exist.");
        }

        var offering = Offering.Create(course, command.Term!, command.Capacity);
        offerings.Add(offering);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToView(offering, default);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OfferingView>> ListOfferingsAsync(string? courseCode, CancellationToken cancellationToken = default)
    {
        string? filter = null;
        if (!string.IsNullOrEmpty(courseCode))
        {
            // A malformed filter cannot match any course.
            if (!CourseCode.TryNormalize(courseCode, out var normalized))
            {
                return [];
            }

            filter = normalized;
        }

        var list = await offerings.ListAsync(filter, cancellationToken).ConfigureAwait(false);
        var counts = await registrations.GetCountsAsync(list.Select(o => o.Id).ToList(), cancellationToken).ConfigureAwait(false);
        return list.Select(o => ToView(o, counts.GetValueOrDefault(o.Id))).ToList();
    }

    /// <inheritdoc />
    public async Task<Result<OfferingView>> GetOfferingAsync(int offeringId, CancellationToken cancellationToken = default)
    {
        var offering = await offerings.GetByIdAsync(offeringId, cancellationToken).ConfigureAwait(false);
        if (offering is null)
        {
            return new Error(ErrorCode.OfferingNotFound, $"Offering {offeringId} does not exist.");
        }

        var counts = await registrations.GetCountsAsync(offeringId, cancellationToken).ConfigureAwait(false);
        return ToView(offering, counts);
    }

    /// <summary>Builds the seat counts of an offering from its derived registration counts.</summary>
    internal static SeatCounts ToSeatCounts(Offering offering, RegistrationCounts counts) =>
        new(offering.Capacity, counts.EnrolledCount, counts.WaitlistCount, offering.SeatsAvailable(counts.EnrolledCount));

    private static CourseView ToView(Course course) => new(course.Code, course.Title, course.PrerequisiteCodes);

    private static OfferingView ToView(Offering offering, RegistrationCounts counts)
    {
        var course = offering.Course ?? throw new InvalidOperationException("The offering's course was not loaded.");
        return new OfferingView(offering.Id, course.Code, course.Title, offering.Term, course.PrerequisiteCodes, ToSeatCounts(offering, counts));
    }
}
