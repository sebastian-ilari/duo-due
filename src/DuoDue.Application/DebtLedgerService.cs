using DuoDue.Application.Interfaces;
using DuoDue.Domain;

namespace DuoDue.Application;

public sealed class DebtLedgerService(IDebtLedgerRepository repository)
{
    public Task<DebtLedger> GetAsync(CancellationToken cancellationToken = default)
    {
        return repository.LoadAsync(cancellationToken);
    }

    public async Task<DebtLedger> AddExpenseAsync(
        string description,
        decimal amount,
        Participant paidBy,
        CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        ledger.RecordExpense(description, amount, paidBy, DateTime.UtcNow);
        await repository.SaveAsync(ledger, cancellationToken);

        return await repository.LoadAsync(cancellationToken);
    }

    public async Task<DebtLedger?> UpdateExpenseAsync(
        Guid id,
        string description,
        decimal amount,
        Participant paidBy,
        CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        if (ledger.UpdateExpense(id, description, amount, paidBy) is null)
        {
            return null;
        }

        await repository.SaveAsync(ledger, cancellationToken);

        return await repository.LoadAsync(cancellationToken);
    }

    public async Task<bool> RemoveExpenseAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        if (!ledger.RemoveExpense(id))
        {
            return false;
        }

        await repository.SaveAsync(ledger, cancellationToken);

        return true;
    }

    public async Task<DebtLedger?> SettleCurrentDebtAsync(CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        var debt = ledger.CurrentDebt;
        if (debt is null)
        {
            return null;
        }

        ledger.RecordSettlement(debt.OwedBy, debt.OwedTo, debt.Amount, DateTime.UtcNow);
        await repository.SaveAsync(ledger, cancellationToken);

        return await repository.LoadAsync(cancellationToken);
    }
}
