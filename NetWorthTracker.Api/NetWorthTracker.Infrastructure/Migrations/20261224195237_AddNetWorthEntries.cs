using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NetWorthTracker.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddNetWorthEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "financial_definitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_financial_definitions_UserId_Id",
                table: "financial_definitions",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.CreateTable(
                name: "net_worth_entries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_net_worth_entries", x => x.Id);
                    table.UniqueConstraint("AK_net_worth_entries_UserId_Id", x => new { x.UserId, x.Id });
                    table.ForeignKey(
                        name: "FK_net_worth_entries_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "net_worth_entry_values",
                columns: table => new
                {
                    EntryId = table.Column<long>(type: "bigint", nullable: false),
                    DefinitionId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_net_worth_entry_values", x => new { x.EntryId, x.DefinitionId });
                    table.CheckConstraint("ck_entry_value_non_negative", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_net_worth_entry_values_financial_definitions_UserId_Definit~",
                        columns: x => new { x.UserId, x.DefinitionId },
                        principalTable: "financial_definitions",
                        principalColumns: new[] { "UserId", "Id" });
                    table.ForeignKey(
                        name: "FK_net_worth_entry_values_net_worth_entries_UserId_EntryId",
                        columns: x => new { x.UserId, x.EntryId },
                        principalTable: "net_worth_entries",
                        principalColumns: new[] { "UserId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_net_worth_entries_UserId_EntryDate",
                table: "net_worth_entries",
                columns: new[] { "UserId", "EntryDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_net_worth_entry_values_UserId_DefinitionId",
                table: "net_worth_entry_values",
                columns: new[] { "UserId", "DefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_net_worth_entry_values_UserId_EntryId",
                table: "net_worth_entry_values",
                columns: new[] { "UserId", "EntryId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "net_worth_entry_values");

            migrationBuilder.DropTable(
                name: "net_worth_entries");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_financial_definitions_UserId_Id",
                table: "financial_definitions");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "financial_definitions");
        }
    }
}
