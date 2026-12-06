using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Domain.FinancialDefinitions.Interfaces;

public interface IFinancialDefinitionRepository
{
    Task<IReadOnlyList<FinancialDefinition>> ListAsync(
        Guid userId, FinancialDefinitionKind kind, CancellationToken cancellationToken);

    Task<FinancialDefinition?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    Task AddAsync(FinancialDefinition definition, CancellationToken cancellationToken);

    Task<FinancialDefinition?> UpdateAsync(
        Guid userId, Guid id, string name, string? notes, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
