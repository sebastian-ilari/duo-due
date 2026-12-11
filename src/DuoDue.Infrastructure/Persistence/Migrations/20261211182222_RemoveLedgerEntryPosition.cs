using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoDue.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211182222_RemoveLedgerEntryPosition : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_debt_ledger_entry_LedgerId_Position",
            table: "debt_ledger_entry");

        migrationBuilder.DropColumn(
            name: "Position",
            table: "debt_ledger_entry");

        migrationBuilder.CreateIndex(
            name: "IX_debt_ledger_entry_LedgerId",
            table: "debt_ledger_entry",
            column: "LedgerId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_debt_ledger_entry_LedgerId",
            table: "debt_ledger_entry");

        migrationBuilder.AddColumn<int>(
            name: "Position",
            table: "debt_ledger_entry",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(
            "WITH ranked AS (" +
            "SELECT \"Id\", (ROW_NUMBER() OVER (PARTITION BY \"LedgerId\" ORDER BY \"RecordedAt\" DESC, \"Id\") - 1)::integer AS position " +
            "FROM debt_ledger_entry) " +
            "UPDATE debt_ledger_entry AS entry SET \"Position\" = ranked.position " +
            "FROM ranked WHERE entry.\"Id\" = ranked.\"Id\"");

        migrationBuilder.AlterColumn<int>(
            name: "Position",
            table: "debt_ledger_entry",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_debt_ledger_entry_LedgerId_Position",
            table: "debt_ledger_entry",
            columns: new[] { "LedgerId", "Position" },
            unique: true);
    }
}
