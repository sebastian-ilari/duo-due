using DuoDue.Domain;

namespace DuoDue.Application;

public interface IDebtLedgerRepository
{
    Task<DebtLedger> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(DebtLedger ledger, CancellationToken cancellationToken = default);
}
