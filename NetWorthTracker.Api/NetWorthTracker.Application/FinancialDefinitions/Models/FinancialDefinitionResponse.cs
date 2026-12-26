using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.Models;

/// <summary>A reusable asset or liability definition owned by the signed-in user.</summary>
public sealed record FinancialDefinitionResponse(
    long Id,
    FinancialDefinitionKind Kind,
    string Name,
    string? Notes,
    bool IsArchived);
