using DuoDue.Domain;

namespace DuoDue.Api;

internal static class LedgerResponses
{
    public static LedgerResponse ToResponse(DebtLedger ledger)
    {
        var settlementsById = ledger.Settlements.ToDictionary(settlement => settlement.Id);
        var expensesByParticipant = Enum.GetValues<Participant>()
            .Select(participant => new ParticipantExpensesResponse(
                participant.ToString(),
                ledger.Expenses
                    .Where(expense => expense.PaidBy == participant)
                    .OrderByDescending(expense => expense.RecordedAt)
                    .Select(expense => new ExpenseResponse(
                        expense.Id,
                        expense.Description,
                        expense.Amount,
                        expense.PaidBy.ToString(),
                        expense.RecordedAt,
                        expense.SettlementId is { } settlementId ? settlementsById[settlementId].Date : null))
                    .ToArray()))
            .ToArray();

        var settlements = ledger.Settlements
            .OrderByDescending(settlement => settlement.Date)
            .Select(settlement => new SettlementResponse(
                settlement.Id,
                $"{settlement.PaidBy} settled debt",
                settlement.PaidBy.ToString(),
                settlement.PaidTo.ToString(),
                settlement.Amount,
                settlement.Date))
            .ToArray();

        var debt = ledger.CurrentDebt is { } currentDebt
            ? new DebtResponse(
                currentDebt.OwedBy.ToString(),
                currentDebt.OwedTo.ToString(),
                currentDebt.Amount)
            : null;

        return new LedgerResponse(debt, expensesByParticipant, settlements);
    }
}

internal sealed record ExpenseRequest(string? Description, decimal Amount, string? PaidBy);

internal sealed record DebtResponse(string OwedBy, string OwedTo, decimal Amount);

internal sealed record ExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    string PaidBy,
    DateTime RecordedAt,
    DateTime? SettledOn);

internal sealed record ParticipantExpensesResponse(string Participant, IReadOnlyList<ExpenseResponse> Expenses);

internal sealed record SettlementResponse(
    Guid Id,
    string Description,
    string PaidBy,
    string PaidTo,
    decimal Amount,
    DateTime Date);

internal sealed record LedgerResponse(
    DebtResponse? CurrentDebt,
    IReadOnlyList<ParticipantExpensesResponse> ExpensesByParticipant,
    IReadOnlyList<SettlementResponse> Settlements);
