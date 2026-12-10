using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DuoDue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgresPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "debt_ledger",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CurrentDebtOwedBy = table.Column<short>(type: "smallint", nullable: true),
                    CurrentDebtOwedTo = table.Column<short>(type: "smallint", nullable: true),
                    CurrentDebtAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_ledger", x => x.Id);
                    table.CheckConstraint("ck_debt_ledger_current_debt", "(\"CurrentDebtOwedBy\" IS NULL AND \"CurrentDebtOwedTo\" IS NULL AND \"CurrentDebtAmount\" IS NULL) OR (\"CurrentDebtOwedBy\" IS NOT NULL AND \"CurrentDebtOwedTo\" IS NOT NULL AND \"CurrentDebtAmount\" > 0 AND \"CurrentDebtOwedBy\" <> \"CurrentDebtOwedTo\")");
                    table.CheckConstraint("ck_debt_ledger_singleton", "\"Id\" = 1");
                });

            migrationBuilder.CreateTable(
                name: "debt_ledger_entry",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LedgerId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    EntryType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedAtOffsetMinutes = table.Column<short>(type: "smallint", nullable: false),
                    Description = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidBy = table.Column<short>(type: "smallint", nullable: false),
                    PaidTo = table.Column<short>(type: "smallint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_ledger_entry", x => x.Id);
                    table.CheckConstraint("ck_debt_ledger_entry_amount", "\"Amount\" > 0");
                    table.CheckConstraint("ck_debt_ledger_entry_participants", "(\"PaidBy\" IN (0, 1)) AND (\"PaidTo\" IS NULL OR (\"PaidTo\" IN (0, 1) AND \"PaidTo\" <> \"PaidBy\"))");
                    table.CheckConstraint("ck_debt_ledger_entry_recorded_offset", "\"RecordedAtOffsetMinutes\" BETWEEN -840 AND 840");
                    table.CheckConstraint("ck_debt_ledger_entry_shape", "(\"EntryType\" = 'Expense' AND \"Description\" IS NOT NULL AND \"PaidTo\" IS NULL) OR (\"EntryType\" = 'Settlement' AND \"Description\" IS NULL AND \"PaidTo\" IS NOT NULL)");
                    table.CheckConstraint("ck_debt_ledger_entry_type", "\"EntryType\" IN ('Expense', 'Settlement')");
                    table.ForeignKey(
                        name: "FK_debt_ledger_entry_debt_ledger_LedgerId",
                        column: x => x.LedgerId,
                        principalTable: "debt_ledger",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_debt_ledger_entry_LedgerId_Position",
                table: "debt_ledger_entry",
                columns: new[] { "LedgerId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "debt_ledger_entry");

            migrationBuilder.DropTable(
                name: "debt_ledger");
        }
    }
}
