namespace NetWorthTracker.Application.Entries;

/// <summary>A complete set of PLN balances for one Warsaw calendar date. Edits require the last read version.</summary>
public sealed record EntryRequest
{
    public required DateOnly EntryDate { get; init; }

    public required IReadOnlyList<Balance?> Values { get; init; }

    public Guid? Version { get; init; }

    /// <summary>A non-negative amount with up to two decimal places.</summary>
    public sealed record Balance
    {
        public required long DefinitionId { get; init; }

        public required decimal Amount { get; init; }
    }
}
