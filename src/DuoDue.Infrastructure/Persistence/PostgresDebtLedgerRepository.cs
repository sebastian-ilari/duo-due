using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Infrastructure.Persistence;

internal sealed class PostgresDebtLedgerRepository(DebtLedgerDbContext dbContext) : IDebtLedgerRepository
{
    private const int BalanceId = 1;

    public async Task<DebtLedger> LoadAsync(CancellationToken cancellationToken = default)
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

            return new DebtLedger();
        }

        var expenses = storedExpenses.Select(ToDomainExpense).ToArray();
        var settlements = storedSettlements.Select(ToDomainSettlement).ToArray();

        return new DebtLedger(expenses, settlements, ToDomainDebt(storedBalance));
    }

    public async Task SaveAsync(DebtLedger ledger, CancellationToken cancellationToken = default)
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

        SetCurrentDebt(storedBalance, ledger.CurrentDebt);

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

    private static Debt? ToDomainDebt(PersistedBalance storedBalance)
    {
        if (storedBalance.CurrentDebtOwedBy is null &&
            storedBalance.CurrentDebtOwedTo is null &&
            storedBalance.CurrentDebtAmount is null)
        {
            return null;
        }

        if (storedBalance.CurrentDebtOwedBy is not { } owedBy ||
            storedBalance.CurrentDebtOwedTo is not { } owedTo ||
            storedBalance.CurrentDebtAmount is not { } amount)
        {
            throw new InvalidOperationException("The persisted debt snapshot is incomplete.");
        }

        return new Debt(owedBy, owedTo, amount);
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

    private static void SetCurrentDebt(PersistedBalance storedBalance, Debt? debt)
    {
        storedBalance.CurrentDebtOwedBy = debt?.OwedBy;
        storedBalance.CurrentDebtOwedTo = debt?.OwedTo;
        storedBalance.CurrentDebtAmount = debt?.Amount;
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
