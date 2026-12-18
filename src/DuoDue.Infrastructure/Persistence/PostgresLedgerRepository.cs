using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

internal sealed class PostgresLedgerRepository(DuoDueDbContext dbContext) : ILedgerRepository
{
    private static readonly Guid BalanceId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public async Task<Ledger> LoadAsync(CancellationToken cancellationToken = default)
    {
        var storedBalance = await dbContext.Balances
            .AsNoTracking()
            .SingleOrDefaultAsync(balance => balance.Id == BalanceId, cancellationToken);
        var storedExpenses = await dbContext.Expenses
            .AsNoTracking()
            .OrderByDescending(expense => expense.RecordedAt)
            .ThenBy(expense => expense.Id)
            .ToListAsync(cancellationToken);
        var storedSettlements = await dbContext.Settlements
            .AsNoTracking()
            .OrderByDescending(settlement => settlement.Date)
            .ThenBy(settlement => settlement.Id)
            .ToListAsync(cancellationToken);

        if (storedBalance is null)
        {
            if (storedExpenses.Count > 0 || storedSettlements.Count > 0)
            {
                throw new InvalidOperationException("The persisted ledger entries have no balance snapshot.");
            }

            return new Ledger();
        }

        var expenses = storedExpenses.Select(ToDomainExpense).ToArray();
        var settlements = storedSettlements.Select(ToDomainSettlement).ToArray();

        return new Ledger(expenses, settlements, ToDomainBalance(storedBalance));
    }

    public async Task SaveAsync(Ledger ledger, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var storedBalance = await dbContext.Balances
            .SingleOrDefaultAsync(balance => balance.Id == BalanceId, cancellationToken);

        if (storedBalance is null)
        {
            storedBalance = new PersistedBalance { Id = BalanceId };
            dbContext.Balances.Add(storedBalance);
        }

        SetBalance(storedBalance, ledger.Balance);

        var storedExpenses = await dbContext.Expenses.ToDictionaryAsync(expense => expense.Id, cancellationToken);
        var expenseIds = ledger.Expenses.Select(expense => expense.Id).ToHashSet();
        dbContext.Expenses.RemoveRange(storedExpenses.Values.Where(expense => !expenseIds.Contains(expense.Id)));

        var storedSettlements = await dbContext.Settlements.ToDictionaryAsync(settlement => settlement.Id, cancellationToken);
        var settlementIds = ledger.Settlements.Select(settlement => settlement.Id).ToHashSet();
        dbContext.Settlements.RemoveRange(
            storedSettlements.Values.Where(settlement => !settlementIds.Contains(settlement.Id)));

        foreach (var expense in ledger.Expenses)
        {
            if (storedExpenses.TryGetValue(expense.Id, out var storedExpense))
            {
                ToPersistedExpense(expense, storedExpense);
            }
            else
            {
                dbContext.Expenses.Add(ToPersistedExpense(expense));
            }
        }

        foreach (var settlement in ledger.Settlements)
        {
            if (storedSettlements.TryGetValue(settlement.Id, out var storedSettlement))
            {
                ToPersistedSettlement(settlement, storedSettlement);
            }
            else
            {
                dbContext.Settlements.Add(ToPersistedSettlement(settlement));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Balance? ToDomainBalance(PersistedBalance storedBalance)
    {
        if (storedBalance.OwedBy is null &&
            storedBalance.OwedTo is null &&
            storedBalance.Amount is null)
        {
            return null;
        }

        if (storedBalance.OwedBy is not { } owedBy ||
            storedBalance.OwedTo is not { } owedTo ||
            storedBalance.Amount is not { } amount)
        {
            throw new InvalidOperationException("The persisted debt snapshot is incomplete.");
        }

        return new Balance(owedBy, owedTo, amount);
    }

    private static Expense ToDomainExpense(PersistedExpense expense)
    {
        return new Expense(
            expense.Description,
            expense.Amount,
            expense.PaidBy,
            expense.RecordedAt,
            expense.Id,
            expense.SettlementId);
    }

    private static Settlement ToDomainSettlement(PersistedSettlement settlement)
    {
        return new Settlement(
            settlement.PaidBy,
            settlement.PaidTo,
            settlement.Amount,
            settlement.Date,
            settlement.Id);
    }

    private static void SetBalance(PersistedBalance storedBalance, Balance? balance)
    {
        storedBalance.OwedBy = balance?.OwedBy;
        storedBalance.OwedTo = balance?.OwedTo;
        storedBalance.Amount = balance?.Amount;
    }

    private static PersistedExpense ToPersistedExpense(Expense expense, PersistedExpense? persistedExpense = null)
    {
        persistedExpense ??= new PersistedExpense { Id = expense.Id };
        persistedExpense.Description = expense.Description;
        persistedExpense.Amount = expense.Amount;
        persistedExpense.PaidBy = expense.PaidBy;
        persistedExpense.RecordedAt = expense.RecordedAt;
        persistedExpense.SettlementId = expense.SettlementId;

        return persistedExpense;
    }

    private static PersistedSettlement ToPersistedSettlement(
        Settlement settlement,
        PersistedSettlement? persistedSettlement = null)
    {
        persistedSettlement ??= new PersistedSettlement { Id = settlement.Id };
        persistedSettlement.PaidBy = settlement.PaidBy;
        persistedSettlement.PaidTo = settlement.PaidTo;
        persistedSettlement.Amount = settlement.Amount;
        persistedSettlement.Date = settlement.Date;

        return persistedSettlement;
    }
}
