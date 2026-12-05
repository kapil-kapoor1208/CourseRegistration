using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Repositories;

/// <summary>EF Core implementation of <see cref="IRegistrationRepository"/>.</summary>
internal sealed class EfRegistrationRepository(RegistrationDbContext db) : IRegistrationRepository
{
    public Task<Registration?> GetActiveAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default) =>
        // SingleOrDefault (not FirstOrDefault): two active rows would break invariant I2, and must fail loudly.
        db.Registrations.SingleOrDefaultAsync(
            r => r.OfferingId == offeringId
                 && r.LearnerId == learnerId
                 && (r.Status == RegistrationStatus.Enrolled || r.Status == RegistrationStatus.Waitlisted),
            cancellationToken);

    public async Task<RegistrationCounts> GetCountsAsync(int offeringId, CancellationToken cancellationToken = default)
    {
        var counts = await GetCountsAsync([offeringId], cancellationToken).ConfigureAwait(false);
        return counts.GetValueOrDefault(offeringId);
    }

    public async Task<IReadOnlyDictionary<int, RegistrationCounts>> GetCountsAsync(IReadOnlyCollection<int> offeringIds, CancellationToken cancellationToken = default)
    {
        if (offeringIds.Count == 0)
        {
            return new Dictionary<int, RegistrationCounts>();
        }

        var rows = await db.Registrations
            .Where(r => offeringIds.Contains(r.OfferingId)
                        && (r.Status == RegistrationStatus.Enrolled || r.Status == RegistrationStatus.Waitlisted))
            .GroupBy(r => new { r.OfferingId, r.Status })
            .Select(g => new { g.Key.OfferingId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(r => r.OfferingId)
            .ToDictionary(
                g => g.Key,
                g => new RegistrationCounts(
                    g.Where(r => r.Status == RegistrationStatus.Enrolled).Sum(r => r.Count),
                    g.Where(r => r.Status == RegistrationStatus.Waitlisted).Sum(r => r.Count)));
    }

    public async Task<IReadOnlyList<Registration>> GetWaitlistAsync(int offeringId, CancellationToken cancellationToken = default) =>
        await db.Registrations
            .Include(r => r.Learner)
            .ThenInclude(l => l!.CompletedCourses)
            .Where(r => r.OfferingId == offeringId && r.Status == RegistrationStatus.Waitlisted)
            .OrderBy(r => r.QueueNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<int> GetWaitlistPositionAsync(int offeringId, long queueNumber, CancellationToken cancellationToken = default) =>
        db.Registrations.CountAsync(
            r => r.OfferingId == offeringId
                 && r.Status == RegistrationStatus.Waitlisted
                 && r.QueueNumber <= queueNumber,
            cancellationToken);

    public async Task<IReadOnlyList<Registration>> ListAsync(int offeringId, RegistrationStatus? status, CancellationToken cancellationToken = default)
    {
        var query = db.Registrations.AsNoTracking().Where(r => r.OfferingId == offeringId);
        if (status is { } wanted)
        {
            query = query.Where(r => r.Status == wanted);
        }

        var rows = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        // Sorted in memory: the status is stored as text, so a database ORDER BY would sort it
        // alphabetically instead of in lifecycle order.
        return rows
            .OrderBy(r => r.Status)
            .ThenBy(r => r.Status == RegistrationStatus.Waitlisted ? r.QueueNumber : null)
            .ThenBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .ToList();
    }

    public void Add(Registration registration) => db.Registrations.Add(registration);
}
