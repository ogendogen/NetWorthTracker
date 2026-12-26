namespace NetWorthTracker.Domain.Entries;

public interface IEntryRepository
{
    Task<NetWorthEntry?> GetAsync(Guid owner, long id, CancellationToken cancellationToken);

    Task<NetWorthEntry?> LatestAsync(Guid owner, DateOnly? before, CancellationToken cancellationToken);

    Task<IReadOnlyList<NetWorthEntry>> ListAsync(
        Guid owner, DateOnly? from, DateOnly? to, int skip, int take, CancellationToken cancellationToken);

    Task<(NetWorthEntry? Entry, EntryFailure? Failure)> SaveAsync(
        Guid owner, long? id, Guid? version, DateOnly date, IReadOnlyDictionary<long, decimal> amounts, CancellationToken cancellationToken);

    Task<EntryFailure?> DeleteAsync(Guid owner, long id, Guid version, CancellationToken cancellationToken);
}
