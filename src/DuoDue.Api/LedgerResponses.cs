using DuoDue.Domain;

namespace DuoDue.Api;

internal static class LedgerResponses
{
    public static LedgerResponse ToResponse(DebtLedger ledger)
    {
        var entries = ledger.Entries
            .Select(ToEntryResponse)
            .ToArray();

        var entriesByParticipant = Enum.GetValues<Participant>()
            .Select(participant => new ParticipantLedgerResponse(
                participant.ToString(),
                entries
                    .Where(entry => entry.PaidBy == participant.ToString())
                    .OrderByDescending(entry => entry.RecordedAt)
                    .ToArray()))
            .ToArray();

        var debt = ledger.CurrentDebt is { } currentDebt
            ? new DebtResponse(
                currentDebt.OwedBy.ToString(),
                currentDebt.OwedTo.ToString(),
                currentDebt.Amount)
            : null;

        return new LedgerResponse(debt, entriesByParticipant);
    }

    private static LedgerEntryResponse ToEntryResponse(LedgerEntry entry)
    {
        return entry switch
        {
            Expense expense => new LedgerEntryResponse(
                expense.Id,
                "Expense",
                expense.RecordedAt,
                expense.Description,
                expense.Amount,
                expense.PaidBy.ToString(),
                null),
            Settlement settlement => new LedgerEntryResponse(
                settlement.Id,
                "Settlement",
                settlement.RecordedAt,
                $"{settlement.PaidBy} paid {settlement.PaidTo}",
                settlement.Amount,
                settlement.PaidBy.ToString(),
                settlement.PaidTo.ToString()),
            _ => throw new NotSupportedException($"Ledger entry type '{entry.GetType().Name}' is not supported.")
        };
    }
}

internal sealed record ExpenseRequest(string? Description, decimal Amount, string? PaidBy);

internal sealed record DebtResponse(string OwedBy, string OwedTo, decimal Amount);

internal sealed record LedgerEntryResponse(
    Guid Id,
    string Type,
    DateTime RecordedAt,
    string Description,
    decimal Amount,
    string PaidBy,
    string? PaidTo);

internal sealed record ParticipantLedgerResponse(
    string Participant,
    IReadOnlyList<LedgerEntryResponse> Entries);

internal sealed record LedgerResponse(
    DebtResponse? CurrentDebt,
    IReadOnlyList<ParticipantLedgerResponse> EntriesByParticipant);
