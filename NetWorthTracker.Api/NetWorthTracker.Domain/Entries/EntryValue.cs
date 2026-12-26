using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Domain.Entries;

public sealed class EntryValue
{
    public EntryValue(FinancialDefinition definition)
    {
        Definition = definition;
        DefinitionId = definition.Id;
        UserId = definition.UserId;
    }

    private EntryValue()
    {
    }

    public long EntryId { get; private set; }

    public Guid UserId { get; private set; }

    public long DefinitionId { get; private set; }

    public FinancialDefinition Definition { get; private set; } = null!;

    public decimal Amount { get; private set; }

    public static bool IsValid(decimal amount) =>
        amount is >= 0 and <= 9999999999999999.99m && amount.Scale <= 2;

    internal void SetAmount(decimal amount)
    {
        Amount = IsValid(amount) ? amount : throw new ArgumentOutOfRangeException(nameof(amount));
    }
}
