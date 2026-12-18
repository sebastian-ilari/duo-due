using DuoDue.Api;
using DuoDue.Application;

namespace DuoDue.Api.Endpoints;

internal static class LedgerEndpoints
{
    public static void MapLedgerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/ledger", async (LedgerService service, CancellationToken cancellationToken) =>
                Results.Ok(LedgerResponses.ToResponse(await service.GetAsync(cancellationToken))))
            .WithName("GetLedger")
            .WithSummary("Gets the current balance, expenses grouped by user, and settlements.");
    }
}
