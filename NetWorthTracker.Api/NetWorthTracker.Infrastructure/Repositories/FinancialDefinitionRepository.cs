using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NetWorthTracker.Domain.Entries;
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
        Guid userId, FinancialDefinitionKind kind, bool includeArchived, CancellationToken cancellationToken) =>
        await context.FinancialDefinitions
            .AsNoTracking()
            .Where(definition => definition.UserId == userId && definition.Kind == kind)
            .Where(definition => includeArchived || !definition.IsArchived)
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
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(definition.UserId, cancellationToken);
        context.FinancialDefinitions.Add(definition);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateName(exception))
        {
            throw new DuplicateFinancialDefinitionNameException(exception);
        }
    }

    public async Task<FinancialDefinition?> UpdateAsync(
        Guid userId, long id, string name, string? notes, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(userId, cancellationToken);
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

        var result = updated == 0 ? null : await GetAsync(userId, id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<bool> SetArchivedAsync(Guid userId, long id, bool archived, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(userId, cancellationToken);
        var count = await OwnedDefinition(userId, id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.IsArchived, archived), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return count > 0;
    }

    public async Task<DefinitionDeletionImpact?> GetDeletionImpactAsync(Guid userId, long id, CancellationToken cancellationToken)
    {
        var definition = await GetAsync(userId, id, cancellationToken);
        if (definition is null)
        {
            return null;
        }

        var entries = await AffectedEntries(userId, id).OrderBy(e => e.Id)
            .Select(e => new { e.Version, Empty = e.Values.Count == 1 })
            .ToListAsync(cancellationToken);

        // Counts alone cannot detect edits or one affected entry replacing another.
        var revision = $"{id}:{definition.Name}:" + string.Join(",", entries.Select(e => e.Version));
        var confirmation = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(revision)));
        return new DefinitionDeletionImpact(definition.Name, entries.Count, entries.Count(e => e.Empty), confirmation);
    }

    public async Task<DefinitionDeletionResult> DeleteAsync(
        Guid userId, long id, string? confirmation, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockFinancesAsync(userId, cancellationToken);
        var impact = await GetDeletionImpactAsync(userId, id, cancellationToken);
        if (impact is null)
        {
            return DefinitionDeletionResult.NotFound;
        }

        if ((impact.AffectedEntries > 0 || confirmation is not null) && impact.Confirmation != confirmation)
        {
            return DefinitionDeletionResult.ImpactChanged;
        }

        if (impact.AffectedEntries > 0)
        {
            await AffectedEntries(userId, id).ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.Version, e => Guid.NewGuid())
                .SetProperty(e => e.UpdatedAt, DateTimeOffset.UtcNow), cancellationToken);
            await context.EntryValues.Where(v => v.UserId == userId && v.DefinitionId == id)
                .ExecuteDeleteAsync(cancellationToken);
        }

        await OwnedDefinition(userId, id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return DefinitionDeletionResult.Deleted;
    }

    // SaveChanges wraps the provider error in DbUpdateException; ExecuteUpdate does not.
    private static bool IsDuplicateName(Exception exception) =>
        (exception as PostgresException ?? exception.InnerException as PostgresException) is
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: FinancialDefinitionConfiguration.UniqueNameIndex
        };

    private IQueryable<NetWorthEntry> AffectedEntries(Guid userId, long id) =>
        context.Entries.Where(e => e.UserId == userId && e.Values.Any(v => v.DefinitionId == id));

    private IQueryable<FinancialDefinition> OwnedDefinition(Guid userId, long id) =>
        context.FinancialDefinitions.Where(definition => definition.UserId == userId && definition.Id == id);
}
