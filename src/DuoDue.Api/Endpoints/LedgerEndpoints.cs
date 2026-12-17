using DuoDue.Api;
using DuoDue.Application;

namespace DuoDue.Api.Endpoints;

internal static class LedgerEndpoints
{
    public static void MapLedgerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/ledger", async (DebtLedgerService service, CancellationToken cancellationToken) =>
                Results.Ok(LedgerResponses.ToResponse(await service.GetAsync(cancellationToken))))
            .WithName("GetLedger")
            .WithSummary("Gets the current debt, expenses grouped by participant, and settlements.");
    }
}
