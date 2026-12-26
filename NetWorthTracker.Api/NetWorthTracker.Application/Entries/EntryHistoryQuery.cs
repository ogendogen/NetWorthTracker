using Mediator;

namespace NetWorthTracker.Application.Entries;

public sealed record EntryHistoryQuery(Guid Owner, DateOnly? From, DateOnly? To, long? DefinitionId, int Page)
    : IQuery<EntryPageResponse?>
{
    public const int PageSize = 25;
}
