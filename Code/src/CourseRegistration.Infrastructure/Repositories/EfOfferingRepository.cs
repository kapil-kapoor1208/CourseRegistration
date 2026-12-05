using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Entities;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Repositories;

/// <summary>EF Core implementation of <see cref="IOfferingRepository"/>.</summary>
internal sealed class EfOfferingRepository(RegistrationDbContext db) : IOfferingRepository
{
    public Task<Offering?> GetByIdAsync(int offeringId, CancellationToken cancellationToken = default) =>
        db.Offerings
            .Include(o => o.Course)
            .ThenInclude(c => c!.Prerequisites)
            .SingleOrDefaultAsync(o => o.Id == offeringId, cancellationToken);

    public Task<bool> ExistsAsync(int offeringId, CancellationToken cancellationToken = default) =>
        db.Offerings.AnyAsync(o => o.Id == offeringId, cancellationToken);

    public async Task<IReadOnlyList<Offering>> ListAsync(string? courseCode, CancellationToken cancellationToken = default)
    {
        var query = db.Offerings
            .AsNoTracking()
            .Include(o => o.Course)
            .ThenInclude(c => c!.Prerequisites)
            .AsQueryable();

        if (courseCode is not null)
        {
            query = query.Where(o => o.Course!.Code == courseCode);
        }

        return await query.OrderBy(o => o.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Add(Offering offering) => db.Offerings.Add(offering);
}
