using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DuoDue.Api.IntegrationTests.TestHelpers;
using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DuoDue.Api.IntegrationTests;

[TestFixture]
[NonParallelizable]
public sealed class LedgerApiContractTests
{
    private string? previousConnectionString;

    [SetUp]
    public void Initialize()
    {
        previousConnectionString = Environment.GetEnvironmentVariable(
            PostgreSqlTestEnvironment.ConnectionStringEnvironmentVariable);
        Environment.SetEnvironmentVariable(
            PostgreSqlTestEnvironment.ConnectionStringEnvironmentVariable,
            "Host=localhost;Database=duo_due;Username=postgres");
    }

    [TearDown]
    public void Cleanup()
    {
        Environment.SetEnvironmentVariable(
            PostgreSqlTestEnvironment.ConnectionStringEnvironmentVariable,
            previousConnectionString);
    }

    [Test]
    public async Task GetLedger_WhenNoEntriesExist_ReturnsEmptyParticipantGroupsAndNoDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/api/ledger");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(payload.RootElement.GetProperty("currentDebt").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(payload.RootElement.GetProperty("expensesByParticipant").GetArrayLength(), Is.EqualTo(2));
        Assert.That(payload.RootElement.GetProperty("settlements").GetArrayLength(), Is.Zero);
    }

    [Test]
    public async Task AddExpense_WhenRequestIsValid_ReturnsCreatedLedgerWithUpdatedDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = "Effro" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var debt = payload.RootElement.GetProperty("currentDebt");
        Assert.That(debt.GetProperty("owedBy").GetString(), Is.EqualTo("Seb"));
        Assert.That(debt.GetProperty("owedTo").GetString(), Is.EqualTo("Effro"));
        Assert.That(debt.GetProperty("amount").GetDecimal(), Is.EqualTo(6.25m));
    }

    [Test]
    public async Task AddExpense_WhenDescriptionAmountOrParticipantIsInvalid_ReturnsBadRequest()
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

        Assert.That(invalidDescription.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(invalidAmount.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(invalidParticipant.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task SettleDebt_WhenNoDebtExists_ReturnsConflict()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.PostAsync("/api/settlements", content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task SettleDebt_WhenDebtExists_RecordsFullDebtAndClearsCurrentDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var expenseResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = "Seb" });
        Assert.That(expenseResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);

        Assert.That(settlementResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync());
        Assert.That(payload.RootElement.GetProperty("currentDebt").ValueKind, Is.EqualTo(JsonValueKind.Null));
        var expenses = payload.RootElement.GetProperty("expensesByParticipant")[1].GetProperty("expenses");
        Assert.That(expenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(expenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.String));
        var settlements = payload.RootElement.GetProperty("settlements");
        Assert.That(settlements.GetArrayLength(), Is.EqualTo(1));
        Assert.That(settlements[0].GetProperty("description").GetString(), Is.EqualTo("Effro settled debt"));
        Assert.That(settlements[0].GetProperty("paidBy").GetString(), Is.EqualTo("Effro"));
        Assert.That(settlements[0].GetProperty("paidTo").GetString(), Is.EqualTo("Seb"));
        Assert.That(settlements[0].GetProperty("amount").GetDecimal(), Is.EqualTo(15m));
    }

    [Test]
    public async Task EditAndDeleteExpense_WhenIdIsStable_UpdatesAndRemovesExpense()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 10m, paidBy = "Effro" });
        using var addPayload = JsonDocument.Parse(await addResponse.Content.ReadAsStringAsync());
        var id = addPayload.RootElement
            .GetProperty("expensesByParticipant")[0]
            .GetProperty("expenses")[0]
            .GetProperty("id")
            .GetString();
        Assert.That(id, Is.Not.Null);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/expenses/{id}",
            new { description = "Groceries corrected", amount = 6m, paidBy = "Seb" });
        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var updatePayload = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync());
        var updatedDebt = updatePayload.RootElement.GetProperty("currentDebt");
        Assert.That(updatedDebt.GetProperty("owedBy").GetString(), Is.EqualTo("Effro"));
        Assert.That(updatedDebt.GetProperty("owedTo").GetString(), Is.EqualTo("Seb"));
        Assert.That(updatedDebt.GetProperty("amount").GetDecimal(), Is.EqualTo(3m));

        using var deleteResponse = await client.DeleteAsync($"/api/expenses/{id}");

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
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
            return Task.FromResult(new DebtLedger(ledger.Expenses, ledger.Settlements, ledger.CurrentDebt));
        }

        public Task SaveAsync(DebtLedger ledger, CancellationToken cancellationToken = default)
        {
            this.ledger = new DebtLedger(ledger.Expenses, ledger.Settlements, ledger.CurrentDebt);
            return Task.CompletedTask;
        }
    }
}
