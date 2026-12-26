using Mediator;
using NetWorthTracker.Domain.Entries;

namespace NetWorthTracker.Application.Entries;

public sealed record DeleteEntryCommand(Guid Owner, long Id, Guid Version) : ICommand<EntryFailure?>;
