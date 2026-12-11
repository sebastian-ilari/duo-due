using DuoDue.Api;
using DuoDue.Application;
using DuoDue.Domain;

namespace DuoDue.Api.Endpoints;

internal static class ExpenseEndpoints
{
    public static void MapExpenseEndpoints(this WebApplication app)
    {
        var expenses = app.MapGroup("/api/expenses");

        expenses.MapPost("", AddExpenseAsync)
            .WithName("AddExpense")
            .WithSummary("Adds an expense to the ledger.");

        expenses.MapPut("/{id:guid}", UpdateExpenseAsync)
            .WithName("UpdateExpense")
            .WithSummary("Updates an expense in the ledger.");

        expenses.MapDelete("/{id:guid}", RemoveExpenseAsync)
            .WithName("RemoveExpense")
            .WithSummary("Removes an expense from the ledger.");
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

            return Results.Created("/api/ledger", LedgerResponses.ToResponse(result));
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
                : Results.Ok(LedgerResponses.ToResponse(result));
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
}
