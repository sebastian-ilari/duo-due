using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DuoDue.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217174815_InitialPostgresPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "balance",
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
                table.PrimaryKey("PK_balance", x => x.Id);
                table.CheckConstraint("ck_balance_current_debt", "(\"CurrentDebtOwedBy\" IS NULL AND \"CurrentDebtOwedTo\" IS NULL AND \"CurrentDebtAmount\" IS NULL) OR (\"CurrentDebtOwedBy\" IS NOT NULL AND \"CurrentDebtOwedTo\" IS NOT NULL AND \"CurrentDebtAmount\" > 0 AND \"CurrentDebtOwedBy\" <> \"CurrentDebtOwedTo\")");
                table.CheckConstraint("ck_balance_singleton", "\"Id\" = 1");
            });

        migrationBuilder.CreateTable(
            name: "settlements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PaidBy = table.Column<short>(type: "smallint", nullable: false),
                PaidTo = table.Column<short>(type: "smallint", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_settlements", x => x.Id);
                table.CheckConstraint("ck_settlements_amount", "\"Amount\" > 0");
                table.CheckConstraint("ck_settlements_participants", "\"PaidBy\" IN (0, 1) AND \"PaidTo\" IN (0, 1) AND \"PaidBy\" <> \"PaidTo\"");
            });

        migrationBuilder.CreateTable(
            name: "expenses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Description = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PaidBy = table.Column<short>(type: "smallint", nullable: false),
                RecordedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                SettlementId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_expenses", x => x.Id);
                table.CheckConstraint("ck_expenses_amount", "\"Amount\" > 0");
                table.CheckConstraint("ck_expenses_paid_by", "\"PaidBy\" IN (0, 1)");
                table.ForeignKey(
                    name: "FK_expenses_settlements_SettlementId",
                    column: x => x.SettlementId,
                    principalTable: "settlements",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_expenses_SettlementId",
            table: "expenses",
            column: "SettlementId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "balance");

        migrationBuilder.DropTable(
            name: "expenses");

        migrationBuilder.DropTable(
            name: "settlements");
    }
}
