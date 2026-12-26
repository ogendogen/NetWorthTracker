using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Domain.FinancialDefinitions.Interfaces;

public interface IFinancialDefinitionRepository
{
    Task<IReadOnlyList<FinancialDefinition>> ListAsync(
        Guid userId, FinancialDefinitionKind kind, bool includeArchived, CancellationToken cancellationToken);

    Task<FinancialDefinition?> GetAsync(Guid userId, long id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(
        Guid userId, FinancialDefinitionKind kind, string name, long? excludedId, CancellationToken cancellationToken);

    Task AddAsync(FinancialDefinition definition, CancellationToken cancellationToken);

    Task<FinancialDefinition?> UpdateAsync(
        Guid userId, long id, string name, string? notes, CancellationToken cancellationToken);

    Task<bool> SetArchivedAsync(Guid userId, long id, bool archived, CancellationToken cancellationToken);

    Task<DefinitionDeletionImpact?> GetDeletionImpactAsync(Guid userId, long id, CancellationToken cancellationToken);

    Task<DefinitionDeletionResult> DeleteAsync(Guid userId, long id, string? confirmation, CancellationToken cancellationToken);
}
