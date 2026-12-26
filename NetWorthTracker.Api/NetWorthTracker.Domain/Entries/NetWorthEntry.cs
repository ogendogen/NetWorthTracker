using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Domain.Entries;

public sealed class NetWorthEntry
{
    public long Id { get; private set; }

    public Guid UserId { get; init; }

    public DateOnly EntryDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid Version { get; private set; }

    public List<EntryValue> Values { get; } = [];

    public decimal Total(FinancialDefinitionKind kind) =>
        Values.Where(value => value.Definition.Kind == kind).Sum(value => value.Amount);

    public void Record(
        DateOnly date,
        IReadOnlyList<FinancialDefinition> definitions,
        IReadOnlyDictionary<long, decimal> amounts,
        DateTimeOffset now)
    {
        if (definitions.Count == 0 || definitions.Count != amounts.Count
            || definitions.Any(d => d.UserId != UserId || !amounts.ContainsKey(d.Id)))
        {
            throw new ArgumentException("Balances must match the entry's definitions.", nameof(amounts));
        }

        if (Values.Count == 0)
        {
            Values.AddRange(definitions.Select(definition => new EntryValue(definition)));
        }

        foreach (var value in Values)
        {
            value.SetAmount(amounts[value.DefinitionId]);
        }

        EntryDate = date;
        if (Id == 0)
        {
            CreatedAt = now;
        }

        UpdatedAt = now;
        Version = Guid.NewGuid();
    }
}
