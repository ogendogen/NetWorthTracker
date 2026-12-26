using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetWorthTracker.Domain.Entries;

namespace NetWorthTracker.Infrastructure.Configurations;

internal sealed class EntryValueConfiguration : IEntityTypeConfiguration<EntryValue>
{
    public void Configure(EntityTypeBuilder<EntryValue> builder)
    {
        builder.ToTable("net_worth_entry_values", table =>
            table.HasCheckConstraint("ck_entry_value_non_negative", "\"Amount\" >= 0"));
        builder.HasKey(value => new { value.EntryId, value.DefinitionId });
        builder.Property(value => value.Amount).HasPrecision(18, 2);
        builder.HasOne(value => value.Definition).WithMany()
            .HasForeignKey(value => new { value.UserId, value.DefinitionId })
            .HasPrincipalKey(definition => new { definition.UserId, definition.Id })
            .OnDelete(DeleteBehavior.NoAction);
    }
}
