using DuoDue.Domain;

namespace DuoDue.Application.Interfaces;

public interface ILedgerRepository
{
    Task<Ledger> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(Ledger ledger, CancellationToken cancellationToken = default);
}
