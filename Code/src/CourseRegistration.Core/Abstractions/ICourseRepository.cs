using CourseRegistration.Core.Entities;

namespace CourseRegistration.Core.Abstractions;

/// <summary>Data access for <see cref="Course"/>. Codes passed in are already normalised (upper-case).</summary>
public interface ICourseRepository
{
    /// <summary>Returns the course with its prerequisites, or <see langword="null"/>.</summary>
    Task<Course?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Returns every course with its prerequisites, ordered by code.</summary>
    Task<IReadOnlyList<Course>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> when a course has this code.</summary>
    Task<bool> ExistsAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Returns which of <paramref name="codes"/> exist in the catalog.</summary>
    Task<IReadOnlySet<string>> GetExistingCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);

    /// <summary>Adds a new course; it is stored by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(Course course);
}
