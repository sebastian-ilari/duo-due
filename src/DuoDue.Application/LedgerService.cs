using DuoDue.Application.Interfaces;
using DuoDue.Domain;

namespace DuoDue.Application;

public sealed class LedgerService(ILedgerRepository repository)
{
    public Task<Ledger> GetAsync(CancellationToken cancellationToken = default)
    {
        return repository.LoadAsync(cancellationToken);
    }

    public async Task<Ledger> AddExpenseAsync(
        string description,
        decimal amount,
        User paidBy,
        CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        ledger.RecordExpense(description, amount, paidBy, DateTime.UtcNow);
        await repository.SaveAsync(ledger, cancellationToken);

        return await repository.LoadAsync(cancellationToken);
    }

    public async Task<Ledger?> UpdateExpenseAsync(
        Guid id,
        string description,
        decimal amount,
        User paidBy,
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

    public async Task<Ledger?> SettleBalanceAsync(CancellationToken cancellationToken = default)
    {
        var ledger = await repository.LoadAsync(cancellationToken);
        var balance = ledger.Balance;
        if (balance is null)
        {
            return null;
        }

        ledger.RecordSettlement(balance.OwedBy, balance.OwedTo, balance.Amount, DateTime.UtcNow);
        await repository.SaveAsync(ledger, cancellationToken);

        return await repository.LoadAsync(cancellationToken);
    }
}
