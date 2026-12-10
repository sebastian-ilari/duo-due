using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

public sealed class DebtLedgerDbContext(DbContextOptions<DebtLedgerDbContext> options) : DbContext(options)
{
    internal DbSet<PersistedDebtLedger> Ledgers => Set<PersistedDebtLedger>();

    internal DbSet<PersistedLedgerEntry> Entries => Set<PersistedLedgerEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PersistedDebtLedger>(entity =>
        {
            entity.ToTable("debt_ledger", table =>
            {
                table.HasCheckConstraint("ck_debt_ledger_singleton", "\"Id\" = 1");
                table.HasCheckConstraint(
                    "ck_debt_ledger_current_debt",
                    "(\"CurrentDebtOwedBy\" IS NULL AND \"CurrentDebtOwedTo\" IS NULL AND \"CurrentDebtAmount\" IS NULL) OR " +
                    "(\"CurrentDebtOwedBy\" IS NOT NULL AND \"CurrentDebtOwedTo\" IS NOT NULL AND \"CurrentDebtAmount\" > 0 AND \"CurrentDebtOwedBy\" <> \"CurrentDebtOwedTo\")");
            });
            entity.HasKey(ledger => ledger.Id);
            entity.Property(ledger => ledger.CurrentDebtOwedBy).HasConversion<short>().HasColumnType("smallint");
            entity.Property(ledger => ledger.CurrentDebtOwedTo).HasConversion<short>().HasColumnType("smallint");
            entity.Property(ledger => ledger.CurrentDebtAmount).HasPrecision(18, 2);
            entity.HasMany(ledger => ledger.Entries)
                .WithOne()
                .HasForeignKey(entry => entry.LedgerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PersistedLedgerEntry>(entity =>
        {
            entity.ToTable("debt_ledger_entry", table =>
            {
                table.HasCheckConstraint("ck_debt_ledger_entry_type", "\"EntryType\" IN ('Expense', 'Settlement')");
                table.HasCheckConstraint("ck_debt_ledger_entry_amount", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "ck_debt_ledger_entry_participants",
                    "(\"PaidBy\" IN (0, 1)) AND (\"PaidTo\" IS NULL OR (\"PaidTo\" IN (0, 1) AND \"PaidTo\" <> \"PaidBy\"))");
                table.HasCheckConstraint("ck_debt_ledger_entry_recorded_offset", "\"RecordedAtOffsetMinutes\" BETWEEN -840 AND 840");
                table.HasCheckConstraint(
                    "ck_debt_ledger_entry_shape",
                    "(\"EntryType\" = 'Expense' AND \"Description\" IS NOT NULL AND \"PaidTo\" IS NULL) OR " +
                    "(\"EntryType\" = 'Settlement' AND \"Description\" IS NULL AND \"PaidTo\" IS NOT NULL)");
            });
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Amount).HasPrecision(18, 2);
            entity.Property(entry => entry.Description).HasMaxLength(50);
            entity.Property(entry => entry.EntryType).HasMaxLength(16);
            entity.Property(entry => entry.PaidBy).HasConversion<short>().HasColumnType("smallint");
            entity.Property(entry => entry.PaidTo).HasConversion<short>().HasColumnType("smallint");
            entity.HasIndex(entry => new { entry.LedgerId, entry.Position }).IsUnique();
        });
    }
}

internal sealed class PersistedDebtLedger
{
    public int Id { get; set; }

    public Participant? CurrentDebtOwedBy { get; set; }

    public Participant? CurrentDebtOwedTo { get; set; }

    public decimal? CurrentDebtAmount { get; set; }

    public List<PersistedLedgerEntry> Entries { get; } = [];
}

internal sealed class PersistedLedgerEntry
{
    public long Id { get; set; }

    public int LedgerId { get; set; }

    public int Position { get; set; }

    public string EntryType { get; set; } = string.Empty;

    public DateTime RecordedAtUtc { get; set; }

    public short RecordedAtOffsetMinutes { get; set; }

    public string? Description { get; set; }

    public decimal Amount { get; set; }

    public Participant PaidBy { get; set; }

    public Participant? PaidTo { get; set; }
}
