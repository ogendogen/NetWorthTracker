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

    public Task<FinancialDefinition?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        OwnedDefinition(userId, id).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public async Task AddAsync(FinancialDefinition definition, CancellationToken cancellationToken)
    {
        context.FinancialDefinitions.Add(definition);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task<FinancialDefinition?> UpdateAsync(
        Guid userId, Guid id, string name, string? notes, CancellationToken cancellationToken)
    {
        var definition = await OwnedDefinition(userId, id).SingleOrDefaultAsync(cancellationToken);
        if (definition is null)
        {
            return null;
        }

        definition.UpdateDetails(name, notes);
        var entry = context.Entry(definition);
        entry.Property(item => item.Name).IsModified = true;
        entry.Property(item => item.NameKey).IsModified = true;
        entry.Property(item => item.Notes).IsModified = true;

        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        return definition;
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await OwnedDefinition(userId, id).ExecuteDeleteAsync(cancellationToken) > 0;

    private IQueryable<FinancialDefinition> OwnedDefinition(Guid userId, Guid id) =>
        context.FinancialDefinitions.Where(definition => definition.UserId == userId && definition.Id == id);

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: FinancialDefinitionConfiguration.UniqueNameIndex
        })
        {
            throw new DuplicateFinancialDefinitionNameException(exception);
        }
    }
}
