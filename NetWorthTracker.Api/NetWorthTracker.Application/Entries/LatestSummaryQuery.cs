using Mediator;

namespace NetWorthTracker.Application.Entries;

public sealed record LatestSummaryQuery(Guid Owner) : IQuery<EntrySummaryResponse?>;
