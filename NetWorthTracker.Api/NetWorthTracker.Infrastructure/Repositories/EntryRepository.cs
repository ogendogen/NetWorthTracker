using Microsoft.EntityFrameworkCore;
using NetWorthTracker.Domain.Entries;

namespace NetWorthTracker.Infrastructure.Repositories;

public sealed class EntryRepository(NetWorthTrackerDbContext context, TimeProvider clock) : IEntryRepository
{
    public Task<NetWorthEntry?> GetAsync(Guid owner, long id, CancellationToken cancellationToken) =>
        Entries(owner).AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<NetWorthEntry?> LatestAsync(Guid owner, DateOnly? before, CancellationToken cancellationToken) =>
        Entries(owner).AsNoTracking()
            .Where(e => e.Values.Any() && (before == null || e.EntryDate < before))
            .OrderByDescending(e => e.EntryDate)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NetWorthEntry>> ListAsync(
        Guid owner, DateOnly? from, DateOnly? to, int skip, int take, CancellationToken cancellationToken) =>
        await Entries(owner).AsNoTracking()
            .Where(e => (from == null || e.EntryDate >= from) && (to == null || e.EntryDate <= to))
            .OrderByDescending(e => e.EntryDate)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);

    public async Task<(NetWorthEntry? Entry, EntryFailure? Failure)> SaveAsync(
        Guid owner, long? id, Guid? version, DateOnly date, IReadOnlyDictionary<long, decimal> amounts, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(owner, cancellationToken);
        var entry = id is null
            ? new NetWorthEntry { UserId = owner }
            : await Entries(owner).SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (entry is null)
        {
            return (null, EntryFailure.EntryNotFound);
        }

        if (id is not null && entry.Version != version)
        {
            return (null, EntryFailure.EntryModified);
        }

        var duplicate = await context.Entries.AsNoTracking().SingleOrDefaultAsync(
            e => e.UserId == owner && e.EntryDate == date && e.Id != id, cancellationToken);
        if (duplicate is not null)
        {
            return (duplicate, EntryFailure.DuplicateEntryDate);
        }

        // An empty date left by permanent deletion is refilled like a new entry.
        var definitions = entry.Values.Count == 0
            ? await context.FinancialDefinitions.Where(d => d.UserId == owner && !d.IsArchived).ToListAsync(cancellationToken)
            : entry.Values.Select(v => v.Definition).ToList();
        if (definitions.Count != amounts.Count || definitions.Any(d => !amounts.ContainsKey(d.Id)))
        {
            return (null, EntryFailure.DefinitionsChanged);
        }

        if (id is null)
        {
            context.Entries.Add(entry);
        }

        entry.Record(date, definitions, amounts, clock.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (entry, null);
    }

    public async Task<EntryFailure?> DeleteAsync(Guid owner, long id, Guid version, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(owner, cancellationToken);
        var query = context.Entries.Where(e => e.UserId == owner && e.Id == id);
        if (await query.Where(e => e.Version == version).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            return await query.AnyAsync(cancellationToken) ? EntryFailure.EntryModified : EntryFailure.EntryNotFound;
        }

        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    private IQueryable<NetWorthEntry> Entries(Guid owner) =>
        context.Entries.Where(e => e.UserId == owner).Include(e => e.Values).ThenInclude(v => v.Definition);
}
