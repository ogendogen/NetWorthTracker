using Microsoft.EntityFrameworkCore;
using NetWorthTracker.Domain.FinancialDefinitions.Exceptions;
using NetWorthTracker.Domain.FinancialDefinitions.Interfaces;
using NetWorthTracker.Domain.FinancialDefinitions.Models;
using NetWorthTracker.Infrastructure.Configurations;
using Npgsql;

namespace NetWorthTracker.Infrastructure.Repositories;

public sealed class FinancialDefinitionRepository(NetWorthTrackerDbContext context)
    : IFinancialDefinitionRepository
{
    public async Task<IReadOnlyList<FinancialDefinition>> ListAsync(
        Guid userId, FinancialDefinitionKind kind, CancellationToken cancellationToken) =>
        await context.FinancialDefinitions
            .AsNoTracking()
            .Where(definition => definition.UserId == userId && definition.Kind == kind)
            .OrderBy(definition => definition.NameKey)
            .ToListAsync(cancellationToken);

    public Task<FinancialDefinition?> GetAsync(Guid userId, long id, CancellationToken cancellationToken) =>
        OwnedDefinition(userId, id).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> NameExistsAsync(
        Guid userId, FinancialDefinitionKind kind, string name, long? excludedId, CancellationToken cancellationToken)
    {
        var nameKey = FinancialDefinition.CreateNameKey(name);
        var query = context.FinancialDefinitions.Where(definition =>
            definition.UserId == userId && definition.Kind == kind && definition.NameKey == nameKey);
        if (excludedId is { } id)
        {
            query = query.Where(definition => definition.Id != id);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public async Task AddAsync(FinancialDefinition definition, CancellationToken cancellationToken)
    {
        context.FinancialDefinitions.Add(definition);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateName(exception))
        {
            throw new DuplicateFinancialDefinitionNameException(exception);
        }
    }

    public async Task<FinancialDefinition?> UpdateAsync(
        Guid userId, long id, string name, string? notes, CancellationToken cancellationToken)
    {
        var normalizedName = FinancialDefinition.NormalizeName(name);
        var nameKey = FinancialDefinition.CreateNameKey(name);
        var normalizedNotes = FinancialDefinition.NormalizeNotes(notes);

        int updated;
        try
        {
            updated = await OwnedDefinition(userId, id).ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(definition => definition.Name, normalizedName)
                    .SetProperty(definition => definition.NameKey, nameKey)
                    .SetProperty(definition => definition.Notes, normalizedNotes),
                cancellationToken);
        }
        catch (Exception exception) when (IsDuplicateName(exception))
        {
            throw new DuplicateFinancialDefinitionNameException(exception);
        }

        return updated == 0 ? null : await GetAsync(userId, id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid userId, long id, CancellationToken cancellationToken) =>
        await OwnedDefinition(userId, id).ExecuteDeleteAsync(cancellationToken) > 0;

    // SaveChanges wraps the provider error in DbUpdateException; ExecuteUpdate does not.
    private static bool IsDuplicateName(Exception exception) =>
        (exception as PostgresException ?? exception.InnerException as PostgresException) is
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: FinancialDefinitionConfiguration.UniqueNameIndex
        };

    private IQueryable<FinancialDefinition> OwnedDefinition(Guid userId, long id) =>
        context.FinancialDefinitions.Where(definition => definition.UserId == userId && definition.Id == id);
}
