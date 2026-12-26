using Mediator;

namespace NetWorthTracker.Application.Entries;

public sealed record PreviousEntryQuery(Guid Owner, DateOnly Date) : IQuery<EntryResponse?>;
