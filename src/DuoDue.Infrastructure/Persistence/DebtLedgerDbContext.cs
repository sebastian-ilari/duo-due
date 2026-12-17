using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

public sealed class DebtLedgerDbContext(DbContextOptions<DebtLedgerDbContext> options) : DbContext(options)
{
    internal DbSet<PersistedBalance> Balances => Set<PersistedBalance>();

    internal DbSet<PersistedExpense> Expenses => Set<PersistedExpense>();

    internal DbSet<PersistedSettlement> Settlements => Set<PersistedSettlement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PersistedBalance>(entity =>
        {
            entity.ToTable("balance", table =>
            {
                table.HasCheckConstraint("ck_balance_singleton", "\"Id\" = 1");
                table.HasCheckConstraint(
                    "ck_balance_current_debt",
                    "(\"CurrentDebtOwedBy\" IS NULL AND \"CurrentDebtOwedTo\" IS NULL AND \"CurrentDebtAmount\" IS NULL) OR " +
                    "(\"CurrentDebtOwedBy\" IS NOT NULL AND \"CurrentDebtOwedTo\" IS NOT NULL AND \"CurrentDebtAmount\" > 0 AND \"CurrentDebtOwedBy\" <> \"CurrentDebtOwedTo\")");
            });
            entity.HasKey(balance => balance.Id);
            entity.Property(balance => balance.CurrentDebtOwedBy).HasConversion<short>().HasColumnType("smallint");
            entity.Property(balance => balance.CurrentDebtOwedTo).HasConversion<short>().HasColumnType("smallint");
            entity.Property(balance => balance.CurrentDebtAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<PersistedExpense>(entity =>
        {
            entity.ToTable("expenses", table =>
            {
                table.HasCheckConstraint("ck_expenses_amount", "\"Amount\" > 0");
                table.HasCheckConstraint("ck_expenses_paid_by", "\"PaidBy\" IN (0, 1)");
            });
            entity.HasKey(expense => expense.Id);
            entity.Property(expense => expense.Description).HasMaxLength(50).IsRequired();
            entity.Property(expense => expense.Amount).HasPrecision(18, 2);
            entity.Property(expense => expense.PaidBy).HasConversion<short>().HasColumnType("smallint");
            entity.HasIndex(expense => expense.SettlementId);
            entity.HasOne<PersistedSettlement>()
                .WithMany()
                .HasForeignKey(expense => expense.SettlementId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PersistedSettlement>(entity =>
        {
            entity.ToTable("settlements", table =>
            {
                table.HasCheckConstraint("ck_settlements_amount", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "ck_settlements_participants",
                    "\"PaidBy\" IN (0, 1) AND \"PaidTo\" IN (0, 1) AND \"PaidBy\" <> \"PaidTo\"");
            });
            entity.HasKey(settlement => settlement.Id);
            entity.Property(settlement => settlement.Amount).HasPrecision(18, 2);
            entity.Property(settlement => settlement.PaidBy).HasConversion<short>().HasColumnType("smallint");
            entity.Property(settlement => settlement.PaidTo).HasConversion<short>().HasColumnType("smallint");
        });
    }
}

internal sealed class PersistedBalance
{
    public int Id { get; set; }

    public Participant? CurrentDebtOwedBy { get; set; }

    public Participant? CurrentDebtOwedTo { get; set; }

    public decimal? CurrentDebtAmount { get; set; }
}

internal sealed class PersistedExpense
{
    public Guid Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public Participant PaidBy { get; set; }

    public DateTime RecordedAt { get; set; }

    public Guid? SettlementId { get; set; }
}

internal sealed class PersistedSettlement
{
    public Guid Id { get; set; }

    public Participant PaidBy { get; set; }

    public Participant PaidTo { get; set; }

    public decimal Amount { get; set; }

    public DateTime Date { get; set; }
}
