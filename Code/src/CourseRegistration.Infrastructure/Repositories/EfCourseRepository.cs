using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Entities;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Repositories;

/// <summary>EF Core implementation of <see cref="ICourseRepository"/>.</summary>
internal sealed class EfCourseRepository(RegistrationDbContext db) : ICourseRepository
{
    public Task<Course?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        db.Courses
            .Include(c => c.Prerequisites)
            .SingleOrDefaultAsync(c => c.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Course>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Courses
            .AsNoTracking()
            .Include(c => c.Prerequisites)
            .OrderBy(c => c.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<bool> ExistsAsync(string code, CancellationToken cancellationToken = default) =>
        db.Courses.AnyAsync(c => c.Code == code, cancellationToken);

    public async Task<IReadOnlySet<string>> GetExistingCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var found = await db.Courses
            .Where(c => codes.Contains(c.Code))
            .Select(c => c.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return found.ToHashSet(StringComparer.Ordinal);
    }

    public void Add(Course course) => db.Courses.Add(course);
}
