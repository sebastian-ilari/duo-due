using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DuoDue.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211093400_AddStableLedgerEntryIds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "EntryId",
            table: "debt_ledger_entry",
            type: "uuid",
            nullable: true);

        migrationBuilder.Sql(
            "UPDATE debt_ledger_entry SET \"EntryId\" = gen_random_uuid() WHERE \"EntryId\" IS NULL");

        migrationBuilder.AlterColumn<Guid>(
            name: "EntryId",
            table: "debt_ledger_entry",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_debt_ledger_entry_EntryId",
            table: "debt_ledger_entry",
            column: "EntryId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_debt_ledger_entry_EntryId",
            table: "debt_ledger_entry");

        migrationBuilder.DropColumn(
            name: "EntryId",
            table: "debt_ledger_entry");
    }
}
