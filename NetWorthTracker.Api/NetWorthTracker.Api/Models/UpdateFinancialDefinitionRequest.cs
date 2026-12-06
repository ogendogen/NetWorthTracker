namespace NetWorthTracker.Api.Models;

/// <summary>Replaces a definition's name and notes without changing its ID or kind.</summary>
public sealed record UpdateFinancialDefinitionRequest
{
    public required string Name { get; init; }

    public string? Notes { get; init; }
}
