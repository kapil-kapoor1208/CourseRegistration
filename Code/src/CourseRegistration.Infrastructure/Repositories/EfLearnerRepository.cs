using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Entities;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Repositories;

/// <summary>EF Core implementation of <see cref="ILearnerRepository"/>.</summary>
/// <remarks>Emails are stored normalised, so an exact comparison is a case-insensitive match.</remarks>
internal sealed class EfLearnerRepository(RegistrationDbContext db) : ILearnerRepository
{
    public Task<Learner?> GetByIdAsync(int learnerId, CancellationToken cancellationToken = default) =>
        db.Learners
            .Include(l => l.CompletedCourses)
            .SingleOrDefaultAsync(l => l.Id == learnerId, cancellationToken);

    public Task<Learner?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        db.Learners
            .AsNoTracking()
            .Include(l => l.CompletedCourses)
            .SingleOrDefaultAsync(l => l.Email == normalizedEmail, cancellationToken);

    public Task<int?> GetIdByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        db.Learners
            .Where(l => l.Email == normalizedEmail)
            .Select(l => (int?)l.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(int learnerId, CancellationToken cancellationToken = default) =>
        db.Learners.AnyAsync(l => l.Id == learnerId, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        db.Learners.AnyAsync(l => l.Email == normalizedEmail, cancellationToken);

    public void Add(Learner learner) => db.Learners.Add(learner);
}
