using System.Text.Json.Serialization;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.Entries;

/// <summary>One entry with exact decimal PLN balances and the current names of the original definitions.</summary>
public sealed record EntryResponse(
    long Id, DateOnly EntryDate, Guid Version, DateTimeOffset UpdatedAt, IReadOnlyList<EntryResponse.Balance> Values)
{
    internal static EntryResponse From(NetWorthEntry entry) =>
        new(entry.Id, entry.EntryDate, entry.Version, entry.UpdatedAt,
            entry.Values.OrderBy(v => v.Definition.NameKey)
                .Select(v => new Balance(v.DefinitionId, v.Definition.Name, v.Definition.Kind, v.Amount)).ToArray());

    /// <summary>Amount recorded for one definition, including archived definitions.</summary>
    public sealed record Balance(
        long DefinitionId, string Name, FinancialDefinitionKind Kind,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal Amount);
}
