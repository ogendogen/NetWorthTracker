namespace NetWorthTracker.Application.Entries;

/// <summary>One newest-first page of history, including dates without remaining balances.</summary>
public sealed record EntryPageResponse(IReadOnlyList<EntrySummaryResponse> Entries, bool HasMore);
