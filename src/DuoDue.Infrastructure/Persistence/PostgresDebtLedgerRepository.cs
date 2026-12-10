using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

internal sealed class PostgresDebtLedgerRepository(DebtLedgerDbContext dbContext) : IDebtLedgerRepository
{
    private const int LedgerId = 1;

    public async Task<DebtLedger> LoadAsync(CancellationToken cancellationToken = default)
    {
        var storedLedger = await dbContext.Ledgers
            .AsNoTracking()
            .Include(ledger => ledger.Entries)
            .SingleOrDefaultAsync(ledger => ledger.Id == LedgerId, cancellationToken);

        if (storedLedger is null)
        {
            return new DebtLedger();
        }

        var entries = storedLedger.Entries
            .OrderBy(entry => entry.Position)
            .Select(ToDomainEntry)
            .ToList();

        return new DebtLedger(entries, ToDomainDebt(storedLedger));
    }

    public async Task SaveAsync(DebtLedger ledger, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var storedLedger = await dbContext.Ledgers
            .SingleOrDefaultAsync(existing => existing.Id == LedgerId, cancellationToken);

        if (storedLedger is null)
        {
            storedLedger = new PersistedDebtLedger { Id = LedgerId };
            dbContext.Ledgers.Add(storedLedger);
        }
        else
        {
            var oldEntries = await dbContext.Entries
                .Where(entry => entry.LedgerId == LedgerId)
                .ToListAsync(cancellationToken);
            dbContext.Entries.RemoveRange(oldEntries);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        SetCurrentDebt(storedLedger, ledger.CurrentDebt);
        dbContext.Entries.AddRange(ledger.Entries.Select((entry, position) => ToPersistedEntry(entry, position)));

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Debt? ToDomainDebt(PersistedDebtLedger storedLedger)
    {
        if (storedLedger.CurrentDebtOwedBy is null &&
            storedLedger.CurrentDebtOwedTo is null &&
            storedLedger.CurrentDebtAmount is null)
        {
            return null;
        }

        if (storedLedger.CurrentDebtOwedBy is not { } owedBy ||
            storedLedger.CurrentDebtOwedTo is not { } owedTo ||
            storedLedger.CurrentDebtAmount is not { } amount)
        {
            throw new InvalidOperationException("The persisted debt snapshot is incomplete.");
        }

        return new Debt(owedBy, owedTo, amount);
    }

    private static LedgerEntry ToDomainEntry(PersistedLedgerEntry entry)
    {
        var recordedAt = new DateTimeOffset(
            DateTime.SpecifyKind(entry.RecordedAtUtc, DateTimeKind.Utc))
            .ToOffset(TimeSpan.FromMinutes(entry.RecordedAtOffsetMinutes));

        return entry.EntryType switch
        {
            "Expense" when entry.Description is not null && entry.PaidTo is null =>
                new Expense(entry.Description, entry.Amount, entry.PaidBy, recordedAt),
            "Settlement" when entry.Description is null && entry.PaidTo is { } paidTo =>
                new Settlement(entry.PaidBy, paidTo, entry.Amount, recordedAt),
            _ => throw new InvalidOperationException($"The persisted ledger entry '{entry.Id}' has an invalid shape.")
        };
    }

    private static void SetCurrentDebt(PersistedDebtLedger storedLedger, Debt? debt)
    {
        storedLedger.CurrentDebtOwedBy = debt?.OwedBy;
        storedLedger.CurrentDebtOwedTo = debt?.OwedTo;
        storedLedger.CurrentDebtAmount = debt?.Amount;
    }

    private static PersistedLedgerEntry ToPersistedEntry(LedgerEntry entry, int position)
    {
        var persistedEntry = new PersistedLedgerEntry
        {
            LedgerId = LedgerId,
            Position = position,
            RecordedAtUtc = entry.RecordedAt.UtcDateTime,
            RecordedAtOffsetMinutes = checked((short)entry.RecordedAt.Offset.TotalMinutes)
        };

        switch (entry)
        {
            case Expense expense:
                persistedEntry.EntryType = "Expense";
                persistedEntry.Description = expense.Description;
                persistedEntry.Amount = expense.Amount;
                persistedEntry.PaidBy = expense.PaidBy;
                break;

            case Settlement settlement:
                persistedEntry.EntryType = "Settlement";
                persistedEntry.Amount = settlement.Amount;
                persistedEntry.PaidBy = settlement.PaidBy;
                persistedEntry.PaidTo = settlement.PaidTo;
                break;

            default:
                throw new NotSupportedException($"Ledger entry type '{entry.GetType().Name}' is not supported.");
        }

        return persistedEntry;
    }
}
