using DuoDue.Api;
using DuoDue.Application;

namespace DuoDue.Api.Endpoints;

internal static class SettlementEndpoints
{
    public static void MapSettlementEndpoints(this WebApplication app)
    {
        app.MapPost("/api/settlements", SettleCurrentDebtAsync)
            .WithName("SettleCurrentDebt")
            .WithSummary("Records payment of the full current debt.");
    }

    private static async Task<IResult> SettleCurrentDebtAsync(
        DebtLedgerService service,
        CancellationToken cancellationToken)
    {
        var ledger = await service.SettleCurrentDebtAsync(cancellationToken);

        return ledger is null
            ? Results.Conflict(new { error = "There is no debt to settle." })
            : Results.Ok(LedgerResponses.ToResponse(ledger));
    }
}
