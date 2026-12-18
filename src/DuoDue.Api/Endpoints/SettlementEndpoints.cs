using DuoDue.Api;
using DuoDue.Application;

namespace DuoDue.Api.Endpoints;

internal static class SettlementEndpoints
{
    public static void MapSettlementEndpoints(this WebApplication app)
    {
        app.MapPost("/api/settlements", SettleBalanceAsync)
            .WithName("SettleBalance")
            .WithSummary("Records payment of the full current balance.");
    }

    private static async Task<IResult> SettleBalanceAsync(
        LedgerService service,
        CancellationToken cancellationToken)
    {
        var ledger = await service.SettleBalanceAsync(cancellationToken);

        return ledger is null
            ? Results.Conflict(new { error = "There is no debt to settle." })
            : Results.Ok(LedgerResponses.ToResponse(ledger));
    }
}
