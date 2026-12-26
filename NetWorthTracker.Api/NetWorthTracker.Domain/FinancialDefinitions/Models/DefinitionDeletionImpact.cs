namespace NetWorthTracker.Domain.FinancialDefinitions.Models;

/// <summary>The current name and impact of permanently deleting one definition.</summary>
public sealed record DefinitionDeletionImpact(string Name, int AffectedEntries, int EmptyEntries, string Confirmation);
