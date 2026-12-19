using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Api.Models;

/// <summary>Creates a reusable definition in the caller's asset or liability list.</summary>
public sealed record CreateFinancialDefinitionRequest
{
    public required FinancialDefinitionKind Kind { get; init; }

    public required string Name { get; init; }

    public string? Notes { get; init; }
}
