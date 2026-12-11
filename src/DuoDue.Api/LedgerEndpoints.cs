using DuoDue.Application;
using DuoDue.Domain;

namespace DuoDue.Api;

internal static class LedgerEndpoints
{
    public static void MapLedgerEndpoints(this WebApplication app)
    {
        var ledger = app.MapGroup("/api");

        ledger.MapGet("/ledger", async (DebtLedgerService service, CancellationToken cancellationToken) =>
                Results.Ok(ToResponse(await service.GetAsync(cancellationToken))))
            .WithName("GetLedger")
            .WithSummary("Gets the current debt and ledger history grouped by participant.");

        ledger.MapPost("/expenses", AddExpenseAsync)
            .WithName("AddExpense")
            .WithSummary("Adds an expense to the ledger.");

        ledger.MapPut("/expenses/{id:guid}", UpdateExpenseAsync)
            .WithName("UpdateExpense")
            .WithSummary("Updates an expense in the ledger.");

        ledger.MapDelete("/expenses/{id:guid}", RemoveExpenseAsync)
            .WithName("RemoveExpense")
            .WithSummary("Removes an expense from the ledger.");

        ledger.MapPost("/settlements", SettleCurrentDebtAsync)
            .WithName("SettleCurrentDebt")
            .WithSummary("Records payment of the full current debt.");
    }

    private static async Task<IResult> AddExpenseAsync(
        ExpenseRequest? request,
        DebtLedgerService service,
        CancellationToken cancellationToken)
    {
        if (request is null || !TryParseParticipant(request.PaidBy, out var paidBy))
        {
            return InvalidRequest("A valid paidBy participant is required.");
        }

        try
        {
            var result = await service.AddExpenseAsync(
                request.Description ?? string.Empty,
                request.Amount,
                paidBy,
                cancellationToken);

            return Results.Created("/api/ledger", ToResponse(result));
        }
        catch (ArgumentException exception)
        {
            return InvalidRequest(exception.Message);
        }
    }

    private static async Task<IResult> UpdateExpenseAsync(
        Guid id,
        ExpenseRequest? request,
        DebtLedgerService service,
        CancellationToken cancellationToken)
    {
        if (request is null || !TryParseParticipant(request.PaidBy, out var paidBy))
        {
            return InvalidRequest("A valid paidBy participant is required.");
        }

        try
        {
            var result = await service.UpdateExpenseAsync(
                id,
                request.Description ?? string.Empty,
                request.Amount,
                paidBy,
                cancellationToken);

            return result is null
                ? Results.NotFound()
                : Results.Ok(ToResponse(result));
        }
        catch (ArgumentException exception)
        {
            return InvalidRequest(exception.Message);
        }
    }

    private static async Task<IResult> RemoveExpenseAsync(
        Guid id,
        DebtLedgerService service,
        CancellationToken cancellationToken)
    {
        var removed = await service.RemoveExpenseAsync(id, cancellationToken);

        return removed ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> SettleCurrentDebtAsync(
        DebtLedgerService service,
        CancellationToken cancellationToken)
    {
        var ledger = await service.SettleCurrentDebtAsync(cancellationToken);

        return ledger is null
            ? Results.Conflict(new { error = "There is no debt to settle." })
            : Results.Ok(ToResponse(ledger));
    }

    private static LedgerResponse ToResponse(DebtLedger ledger)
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

    private static IResult InvalidRequest(string detail)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Invalid request",
            detail: detail);
    }

    private static bool TryParseParticipant(string? value, out Participant participant)
    {
        if (string.Equals(value, nameof(Participant.Effro), StringComparison.OrdinalIgnoreCase))
        {
            participant = Participant.Effro;
            return true;
        }

        if (string.Equals(value, nameof(Participant.Seb), StringComparison.OrdinalIgnoreCase))
        {
            participant = Participant.Seb;
            return true;
        }

        participant = default;
        return false;
    }

    private sealed record ExpenseRequest(string? Description, decimal Amount, string? PaidBy);

    private sealed record DebtResponse(string OwedBy, string OwedTo, decimal Amount);

    private sealed record LedgerEntryResponse(
        Guid Id,
        string Type,
        DateTime RecordedAt,
        string Description,
        decimal Amount,
        string PaidBy,
        string? PaidTo);

    private sealed record ParticipantLedgerResponse(
        string Participant,
        IReadOnlyList<LedgerEntryResponse> Entries);

    private sealed record LedgerResponse(
        DebtResponse? CurrentDebt,
        IReadOnlyList<ParticipantLedgerResponse> EntriesByParticipant);
}
