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
            .OrderByDescending(entry => entry.RecordedAt)
            .ThenBy(entry => entry.Id)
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

        SetCurrentDebt(storedLedger, ledger.CurrentDebt);

        var storedEntries = await dbContext.Entries
            .Where(entry => entry.LedgerId == LedgerId)
            .ToDictionaryAsync(entry => entry.EntryId, cancellationToken);
        var ledgerEntryIds = ledger.Entries.Select(entry => entry.Id).ToHashSet();

        dbContext.Entries.RemoveRange(storedEntries.Values.Where(entry => !ledgerEntryIds.Contains(entry.EntryId)));

        foreach (var entry in ledger.Entries)
        {
            if (storedEntries.TryGetValue(entry.Id, out var storedEntry))
            {
                ToPersistedEntry(entry, storedEntry);
            }
            else
            {
                dbContext.Entries.Add(ToPersistedEntry(entry));
            }
        }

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
        return entry.EntryType switch
        {
            "Expense" when entry.Description is not null && entry.PaidTo is null =>
                new Expense(entry.Description, entry.Amount, entry.PaidBy, entry.RecordedAt, entry.EntryId),
            "Settlement" when entry.Description is null && entry.PaidTo is { } paidTo =>
                new Settlement(entry.PaidBy, paidTo, entry.Amount, entry.RecordedAt, entry.EntryId),
            _ => throw new InvalidOperationException($"The persisted ledger entry '{entry.Id}' has an invalid shape.")
        };
    }

    private static void SetCurrentDebt(PersistedDebtLedger storedLedger, Debt? debt)
    {
        storedLedger.CurrentDebtOwedBy = debt?.OwedBy;
        storedLedger.CurrentDebtOwedTo = debt?.OwedTo;
        storedLedger.CurrentDebtAmount = debt?.Amount;
    }

    private static PersistedLedgerEntry ToPersistedEntry(LedgerEntry entry, PersistedLedgerEntry? persistedEntry = null)
    {
        persistedEntry ??= new PersistedLedgerEntry
        {
            LedgerId = LedgerId,
            EntryId = entry.Id
        };
        persistedEntry.RecordedAt = entry.RecordedAt;

        switch (entry)
        {
            case Expense expense:
                persistedEntry.EntryType = "Expense";
                persistedEntry.Description = expense.Description;
                persistedEntry.Amount = expense.Amount;
                persistedEntry.PaidBy = expense.PaidBy;
                persistedEntry.PaidTo = null;
                break;

            case Settlement settlement:
                persistedEntry.EntryType = "Settlement";
                persistedEntry.Description = null;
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
