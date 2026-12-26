using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.User.Models;

namespace NetWorthTracker.Infrastructure.Configurations;

internal sealed class NetWorthEntryConfiguration : IEntityTypeConfiguration<NetWorthEntry>
{
    public void Configure(EntityTypeBuilder<NetWorthEntry> builder)
    {
        builder.ToTable("net_worth_entries");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedOnAdd();
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.UserId);
        builder.HasIndex(entry => new { entry.UserId, entry.EntryDate }).IsUnique();
        builder.Property(entry => entry.Version).IsConcurrencyToken();
        builder.HasMany(entry => entry.Values).WithOne()
            .HasForeignKey(value => new { value.UserId, value.EntryId })
            .HasPrincipalKey(entry => new { entry.UserId, entry.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
