using Microsoft.EntityFrameworkCore;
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NetWorthTrackerDbContext).Assembly);
    }
}
