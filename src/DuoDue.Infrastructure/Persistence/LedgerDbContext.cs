using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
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
                    "(\"OwedBy\" IS NULL AND \"OwedTo\" IS NULL AND \"CurrentDebtAmount\" IS NULL) OR " +
                    "(\"OwedBy\" IS NOT NULL AND \"OwedTo\" IS NOT NULL AND \"CurrentDebtAmount\" > 0 AND \"OwedBy\" <> \"OwedTo\")");
            });
            entity.HasKey(balance => balance.Id);
            entity.Property(balance => balance.OwedBy).HasConversion<short>().HasColumnType("smallint");
            entity.Property(balance => balance.OwedTo).HasConversion<short>().HasColumnType("smallint");
            entity.Property(balance => balance.CurrentDebtAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<PersistedExpense>(entity =>
        {
            entity.ToTable("expenses", table =>
            {
                table.HasCheckConstraint("ck_expenses_amount", "\"Amount\" > 0");
                table.HasCheckConstraint("ck_expenses_paid_by", "\"PaidBy\" IN (1, 2)");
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
                    "\"PaidBy\" IN (1, 2) AND \"PaidTo\" IN (1, 2) AND \"PaidBy\" <> \"PaidTo\"");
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

    public User? OwedBy { get; set; }

    public User? OwedTo { get; set; }

    public decimal? CurrentDebtAmount { get; set; }
}

internal sealed class PersistedExpense
{
    public Guid Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public User PaidBy { get; set; }

    public DateTime RecordedAt { get; set; }

    public Guid? SettlementId { get; set; }
}

internal sealed class PersistedSettlement
{
    public Guid Id { get; set; }

    public User PaidBy { get; set; }

    public User PaidTo { get; set; }

    public decimal Amount { get; set; }

    public DateTime Date { get; set; }
}
