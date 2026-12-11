using DuoDue.Api.Endpoints;
using DuoDue.Application;
using DuoDue.Infrastructure;
using DuoDue.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddScoped<DebtLedgerService>();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<DebtLedgerDbContext>();
    await dbContext.Database.MigrateAsync();
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapLedgerEndpoints();
app.MapExpenseEndpoints();
app.MapSettlementEndpoints();

app.Run();

public partial class Program
{
}
