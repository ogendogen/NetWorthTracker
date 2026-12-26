using System.Text.Json.Serialization;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.Entries;

/// <summary>Totals for a date. Null means no recorded data, distinct from zero.</summary>
public sealed record EntrySummaryResponse(
    long Id, DateOnly EntryDate, Guid Version, DateTimeOffset UpdatedAt,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal? Assets,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal? Liabilities,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal? Amount)
{
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
    public decimal? NetWorth => Assets - Liabilities;

    public static EntrySummaryResponse From(NetWorthEntry entry, long? definitionId = null) =>
        new(entry.Id, entry.EntryDate, entry.Version, entry.UpdatedAt,
            entry.Values.Count == 0 ? null : entry.Total(FinancialDefinitionKind.Asset),
            entry.Values.Count == 0 ? null : entry.Total(FinancialDefinitionKind.Liability),
            entry.Values.SingleOrDefault(v => v.DefinitionId == definitionId)?.Amount);
}
