using Mediator;

namespace NetWorthTracker.Application.Entries;

public sealed record GetEntryQuery(Guid Owner, long Id) : IQuery<EntryResponse?>;
