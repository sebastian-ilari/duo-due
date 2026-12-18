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
    public async Task GetLedger_WhenNoEntriesExist_ReturnsEmptyUserGroupsAndNoDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/api/ledger");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(payload.RootElement.GetProperty("balance").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(payload.RootElement.GetProperty("unSettledExpensesByUser").GetArrayLength(), Is.EqualTo(2));
        Assert.That(payload.RootElement.GetProperty("settledExpensesByUser").GetArrayLength(), Is.EqualTo(2));
        Assert.That(payload.RootElement.GetProperty("settlements").GetArrayLength(), Is.Zero);
    }

    [Test]
    public async Task AddExpense_WhenRequestIsValid_ReturnsCreatedLedgerWithUpdatedDebt()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = 1 });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var balance = payload.RootElement.GetProperty("balance");
        Assert.That(balance.GetProperty("owedBy").GetInt32(), Is.EqualTo(2));
        Assert.That(balance.GetProperty("owedTo").GetInt32(), Is.EqualTo(1));
        Assert.That(balance.GetProperty("amount").GetDecimal(), Is.EqualTo(6.25m));
    }

    [Test]
    public async Task AddExpense_WhenDescriptionAmountOrUserIsInvalid_ReturnsBadRequest()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();

        using var invalidDescription = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = new string('x', 51), amount = 2m, paidBy = 1 });
        using var invalidAmount = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Coffee", amount = 1.001m, paidBy = 1 });
        using var invalidUser = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Coffee", amount = 2m, paidBy = 3 });

        Assert.That(invalidDescription.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(invalidAmount.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(invalidUser.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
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
    public async Task SettleDebt_WhenDebtExists_RecordsFullDebtAndClearsBalance()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var expenseResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = 2 });
        Assert.That(expenseResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);

        Assert.That(settlementResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync());
        Assert.That(payload.RootElement.GetProperty("balance").ValueKind, Is.EqualTo(JsonValueKind.Null));
        var settledExpenses = payload.RootElement.GetProperty("settledExpensesByUser")[1].GetProperty("expenses");
        Assert.That(settledExpenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(settledExpenses[0].GetProperty("paidBy").GetInt32(), Is.EqualTo(2));
        Assert.That(settledExpenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.String));
        var settlements = payload.RootElement.GetProperty("settlements");
        Assert.That(settlements.GetArrayLength(), Is.EqualTo(1));
        Assert.That(settlements[0].GetProperty("paidBy").GetInt32(), Is.EqualTo(1));
        Assert.That(settlements[0].GetProperty("amount").GetDecimal(), Is.EqualTo(15m));
    }

    [Test]
    public async Task EditAndDeleteExpense_WhenIdIsStable_UpdatesAndRemovesExpense()
    {
        using var application = new TestApiFactory();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 10m, paidBy = 1 });
        using var addPayload = JsonDocument.Parse(await addResponse.Content.ReadAsStringAsync());
        var id = addPayload.RootElement
            .GetProperty("unSettledExpensesByUser")[0]
            .GetProperty("expenses")[0]
            .GetProperty("id")
            .GetString();
        Assert.That(id, Is.Not.Null);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/expenses/{id}",
            new { description = "Groceries corrected", amount = 6m, paidBy = 2 });
        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var updatePayload = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync());
        var updatedBalance = updatePayload.RootElement.GetProperty("balance");
        Assert.That(updatedBalance.GetProperty("owedBy").GetInt32(), Is.EqualTo(1));
        Assert.That(updatedBalance.GetProperty("owedTo").GetInt32(), Is.EqualTo(2));
        Assert.That(updatedBalance.GetProperty("amount").GetDecimal(), Is.EqualTo(3m));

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
                services.RemoveAll<ILedgerRepository>();
                services.AddSingleton<ILedgerRepository, InMemoryLedgerRepository>();
            });
        }
    }

    private sealed class InMemoryLedgerRepository : ILedgerRepository
    {
        private Ledger ledger = new();

        public Task<Ledger> LoadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new Ledger(ledger.Expenses, ledger.Settlements, ledger.Balance));
        }

        public Task SaveAsync(Ledger ledger, CancellationToken cancellationToken = default)
        {
            this.ledger = new Ledger(ledger.Expenses, ledger.Settlements, ledger.Balance);
            return Task.CompletedTask;
        }
    }
}
