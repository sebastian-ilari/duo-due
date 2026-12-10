using System.Net;
using DuoDue.Application;
using DuoDue.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class PostgresDebtLedgerRepositoryTests
{
    [TestMethod]
    public async Task SaveAndLoadRestoresHistoryAndUsesThePersistedDebtSnapshot()
    {
        await using var postgres = new PostgreSqlBuilder().Build();
        await postgres.StartAsync();

        var previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        var previousAspNetCoreEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var previousDotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");

        try
        {
            var recordedAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(2));
            var ledger = new DebtLedger(
            [
                new Expense("Groceries", 20m, Participant.Effro, recordedAt),
                new Settlement(Participant.Seb, Participant.Effro, 7.25m, recordedAt.AddHours(1))
            ],
            new Debt(Participant.Seb, Participant.Effro, 12.75m));

            await using (var application = new WebApplicationFactory<Program>())
            {
                using var client = application.CreateClient();
                using var response = await client.GetAsync("/health");
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

                await using var scope = application.Services.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
                await repository.SaveAsync(ledger);
            }

            await using (var application = new WebApplicationFactory<Program>())
            {
                await using var scope = application.Services.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
                var restoredLedger = await repository.LoadAsync();

                Assert.AreEqual(2, restoredLedger.Entries.Count);
                Assert.IsTrue(restoredLedger.Entries[0] is Expense);
                Assert.IsTrue(restoredLedger.Entries[1] is Settlement);
                AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 12.75m);

                var expense = (Expense)restoredLedger.Entries[0];
                Assert.AreEqual("Groceries", expense.Description);
                Assert.AreEqual(Participant.Effro, expense.PaidBy);
                Assert.AreEqual(recordedAt, expense.RecordedAt);
                Assert.AreEqual(recordedAt.Offset, expense.RecordedAt.Offset);

                var settlement = (Settlement)restoredLedger.Entries[1];
                Assert.AreEqual(Participant.Seb, settlement.PaidBy);
                Assert.AreEqual(Participant.Effro, settlement.PaidTo);
                Assert.AreEqual(7.25m, settlement.Amount);
                Assert.AreEqual(recordedAt.AddHours(1), settlement.RecordedAt);

                restoredLedger.RecordExpense("Coffee", 2.75m, Participant.Seb, recordedAt.AddHours(2));
                await repository.SaveAsync(restoredLedger);
            }

            await using (var application = new WebApplicationFactory<Program>())
            {
                await using var scope = application.Services.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
                var restoredLedger = await repository.LoadAsync();

                Assert.AreEqual(3, restoredLedger.Entries.Count);
                AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 10m);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", previousConnectionString);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNetCoreEnvironment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnetEnvironment);
        }
    }

    private static void AssertDebt(Debt? actual, Participant owedBy, Participant owedTo, decimal amount)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(owedBy, actual.OwedBy);
        Assert.AreEqual(owedTo, actual.OwedTo);
        Assert.AreEqual(amount, actual.Amount);
    }
}
