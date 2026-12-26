using Microsoft.EntityFrameworkCore;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.FinancialDefinitions.Models;
using NetWorthTracker.Domain.User.Models;

namespace NetWorthTracker.Infrastructure;

public class NetWorthTrackerDbContext : DbContext
{
    public NetWorthTrackerDbContext(DbContextOptions<NetWorthTrackerDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<User> Users => Set<User>();

    public DbSet<FinancialDefinition> FinancialDefinitions => Set<FinancialDefinition>();

    public DbSet<NetWorthEntry> Entries => Set<NetWorthEntry>();

    public DbSet<EntryValue> EntryValues => Set<EntryValue>();

    // Serialize changes to the owner's definition set, balances and deletion impact until commit.
    internal Task LockFinancesAsync(Guid userId, CancellationToken cancellationToken) =>
        Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NetWorthTrackerDbContext).Assembly);
    }
}
