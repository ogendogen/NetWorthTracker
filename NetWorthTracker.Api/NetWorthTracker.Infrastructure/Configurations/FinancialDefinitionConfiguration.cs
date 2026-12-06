using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetWorthTracker.Domain.FinancialDefinitions.Models;
using NetWorthTracker.Domain.User.Models;

namespace NetWorthTracker.Infrastructure.Configurations;

internal sealed class FinancialDefinitionConfiguration : IEntityTypeConfiguration<FinancialDefinition>
{
    internal const string UniqueNameIndex = "ux_financial_definitions_owner_kind_name";

    public void Configure(EntityTypeBuilder<FinancialDefinition> builder)
    {
        builder.ToTable("financial_definitions");
        builder.HasKey(definition => definition.Id);
        builder.Property(definition => definition.Id).ValueGeneratedNever();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(definition => definition.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(definition => definition.UserId).IsConcurrencyToken();
        builder.Property(definition => definition.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(definition => definition.Name).HasMaxLength(FinancialDefinition.NameMaxLength);
        builder.Property(definition => definition.NameKey).HasMaxLength(FinancialDefinition.NameMaxLength);
        builder.Property(definition => definition.Notes).HasMaxLength(FinancialDefinition.NotesMaxLength);

        builder.HasIndex(definition => new { definition.UserId, definition.Kind, definition.NameKey })
            .IsUnique()
            .HasDatabaseName(UniqueNameIndex);
    }
}
