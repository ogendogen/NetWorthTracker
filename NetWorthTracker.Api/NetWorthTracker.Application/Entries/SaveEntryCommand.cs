using Mediator;
using NetWorthTracker.Domain.Entries;

namespace NetWorthTracker.Application.Entries;

public sealed record SaveEntryCommand(Guid Owner, long? Id, EntryRequest Request) : ICommand<SaveEntryCommand.Outcome>
{
    public sealed record Outcome(EntryResponse? Entry, EntryFailure? Failure = null, long? ExistingId = null);
}
