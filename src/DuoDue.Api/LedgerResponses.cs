using DuoDue.Domain;

namespace DuoDue.Api;

internal static class LedgerResponses
{
    public static LedgerResponse ToResponse(Ledger ledger)
    {
        var settlementsById = ledger.Settlements.ToDictionary(settlement => settlement.Id);
        var unsettledExpensesByUser = Enum.GetValues<User>()
            .Select(user => new UserUnSettledExpensesResponse(
                (int)user,
                ledger.Expenses
                    .Where(expense => expense.PaidBy == user && expense.SettlementId is null)
                    .OrderByDescending(expense => expense.RecordedAt)
                    .Select(expense => new UnSettledExpenseResponse(
                        expense.Id,
                        expense.Description,
                        expense.Amount,
                        expense.RecordedAt))
                    .ToArray()))
            .ToArray();
        var settledExpensesByUser = Enum.GetValues<User>()
            .Select(user => new UserSettledExpensesResponse(
                (int)user,
                ledger.Expenses
                    .Where(expense => expense.PaidBy == user && expense.SettlementId is not null)
                    .OrderByDescending(expense => expense.RecordedAt)
                    .Select(expense => new SettledExpenseResponse(
                        expense.Id,
                        (int)expense.PaidBy,
                        expense.Amount,
                        settlementsById[expense.SettlementId!.Value].Date))
                    .ToArray()))
            .ToArray();

        var settlements = ledger.Settlements
            .OrderByDescending(settlement => settlement.Date)
            .Select(settlement => new SettlementResponse(
                settlement.Id,
                (int)settlement.PaidBy,
                settlement.Amount,
                settlement.Date))
            .ToArray();

        var balance = ledger.Balance is { } currentBalance
            ? new BalanceResponse(
                (int)currentBalance.OwedBy,
                (int)currentBalance.OwedTo,
                currentBalance.Amount)
            : null;

        return new LedgerResponse(balance, unsettledExpensesByUser, settledExpensesByUser, settlements);
    }
}

internal sealed record ExpenseRequest(string? Description, decimal Amount, int? PaidBy);

internal sealed record BalanceResponse(int OwedBy, int OwedTo, decimal Amount);

internal sealed record UnSettledExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    DateTime Date);

internal sealed record SettledExpenseResponse(
    Guid Id,
    int PaidBy,
    decimal Amount,
    DateTime SettledOn);

internal sealed record UserUnSettledExpensesResponse(
    int User,
    IReadOnlyList<UnSettledExpenseResponse> Expenses);

internal sealed record UserSettledExpensesResponse(
    int User,
    IReadOnlyList<SettledExpenseResponse> Expenses);

internal sealed record SettlementResponse(
    Guid Id,
    int PaidBy,
    decimal Amount,
    DateTime Date);

internal sealed record LedgerResponse(
    BalanceResponse? Balance,
    IReadOnlyList<UserUnSettledExpensesResponse> UnSettledExpensesByUser,
    IReadOnlyList<UserSettledExpensesResponse> SettledExpensesByUser,
    IReadOnlyList<SettlementResponse> Settlements);
