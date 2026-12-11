using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class LedgerApiContractTests
{
    private string? previousConnectionString;

    [TestInitialize]
    public void Initialize()
    {
        previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__PostgreSql",
            "Host=localhost;Database=duo_due;Username=postgres");
    }

    [TestCleanup]
    public void Cleanup()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", previousConnectionString);
    }

    [TestMethod]
    public async Task GetLedgerReturnsEmptyParticipantGroupsWhenNoEntriesExist()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/api/ledger");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.AreEqual(JsonValueKind.Null, payload.RootElement.GetProperty("currentDebt").ValueKind);
        Assert.AreEqual(2, payload.RootElement.GetProperty("entriesByParticipant").GetArrayLength());
    }

    [TestMethod]
    public async Task AddExpenseReturnsCreatedLedgerWithUpdatedDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = "Effro" });

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var debt = payload.RootElement.GetProperty("currentDebt");
        Assert.AreEqual("Seb", debt.GetProperty("owedBy").GetString());
        Assert.AreEqual("Effro", debt.GetProperty("owedTo").GetString());
        Assert.AreEqual(12.50m, debt.GetProperty("amount").GetDecimal());
    }

    [TestMethod]
    public async Task AddExpenseRejectsInvalidDescriptionAmountAndParticipant()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var invalidDescription = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = new string('x', 51), amount = 2m, paidBy = "Effro" });
        using var invalidAmount = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Coffee", amount = 1.001m, paidBy = "Effro" });
        using var invalidParticipant = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Coffee", amount = 2m, paidBy = "Other" });

        Assert.AreEqual(HttpStatusCode.BadRequest, invalidDescription.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidAmount.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidParticipant.StatusCode);
    }

    [TestMethod]
    public async Task SettlementWithoutDebtReturnsConflict()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.PostAsync("/api/settlements", content: null);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
    }

    [TestMethod]
    public async Task SettlementRecordsTheFullDebtAndUpdatesCurrentDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var expenseResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = "Seb" });
        Assert.AreEqual(HttpStatusCode.Created, expenseResponse.StatusCode);

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);

        Assert.AreEqual(HttpStatusCode.OK, settlementResponse.StatusCode);
        using var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync());
        Assert.AreEqual(JsonValueKind.Null, payload.RootElement.GetProperty("currentDebt").ValueKind);
        var entries = payload.RootElement.GetProperty("entriesByParticipant")[0].GetProperty("entries");
        Assert.AreEqual(1, entries.GetArrayLength());
        Assert.AreEqual("Settlement", entries[0].GetProperty("type").GetString());
        Assert.AreEqual("Effro paid Seb", entries[0].GetProperty("description").GetString());
        Assert.AreEqual(30m, entries[0].GetProperty("amount").GetDecimal());
    }

    [TestMethod]
    public async Task ExpensesCanBeEditedAndDeletedByStableId()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 10m, paidBy = "Effro" });
        using var addPayload = JsonDocument.Parse(await addResponse.Content.ReadAsStringAsync());
        var id = addPayload.RootElement
            .GetProperty("entriesByParticipant")[0]
            .GetProperty("entries")[0]
            .GetProperty("id")
            .GetString();
        Assert.IsNotNull(id);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/expenses/{id}",
            new { description = "Groceries corrected", amount = 6m, paidBy = "Seb" });
        Assert.AreEqual(HttpStatusCode.OK, updateResponse.StatusCode);

        using var updatePayload = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync());
        var updatedDebt = updatePayload.RootElement.GetProperty("currentDebt");
        Assert.AreEqual("Effro", updatedDebt.GetProperty("owedBy").GetString());
        Assert.AreEqual("Seb", updatedDebt.GetProperty("owedTo").GetString());
        Assert.AreEqual(6m, updatedDebt.GetProperty("amount").GetDecimal());

        using var deleteResponse = await client.DeleteAsync($"/api/expenses/{id}");

        Assert.AreEqual(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDebtLedgerRepository>();
                services.AddSingleton<IDebtLedgerRepository, InMemoryDebtLedgerRepository>();
            });
        }
    }

    private sealed class InMemoryDebtLedgerRepository : IDebtLedgerRepository
    {
        private DebtLedger ledger = new();

        public Task<DebtLedger> LoadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new DebtLedger(ledger.Entries, ledger.CurrentDebt));
        }

        public Task SaveAsync(DebtLedger ledger, CancellationToken cancellationToken = default)
        {
            this.ledger = new DebtLedger(ledger.Entries, ledger.CurrentDebt);
            return Task.CompletedTask;
        }
    }
}
