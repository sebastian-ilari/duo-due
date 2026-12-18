using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DuoDue.Api.IntegrationTests.TestHelpers;
using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DuoDue.Api.IntegrationTests;

[TestFixture]
[NonParallelizable]
public sealed class LedgerEndpointsTests
{
    private PostgreSqlTestEnvironment? postgresEnvironment;
    private WebApplicationFactory<Program>? databaseApplication;

    [OneTimeSetUp]
    public async Task InitializeFixtureAsync()
    {
        postgresEnvironment = new PostgreSqlTestEnvironment();
        await postgresEnvironment.InitializeAsync();

        databaseApplication = new WebApplicationFactory<Program>();
    }

    [SetUp]
    public async Task ResetDatabaseAsync()
    {
        await using var scope = databaseApplication!.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
        await repository.SaveAsync(new Ledger());
    }

    [OneTimeTearDown]
    public async Task CleanupFixtureAsync()
    {
        try
        {
            if (databaseApplication is not null)
            {
                await databaseApplication.DisposeAsync();
            }
        }
        finally
        {
            if (postgresEnvironment is not null)
            {
                await postgresEnvironment.DisposeAsync();
            }
        }
    }

    [Test]
    public async Task GetLedger_WhenExpenseExists_ReturnsDebtAndExpensesGroupedByUser()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = 1 });
        Assert.That(addResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var response = await client.GetAsync("/api/ledger");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var balance = payload.RootElement.GetProperty("balance");
        Assert.That(balance.GetProperty("owedBy").GetInt32(), Is.EqualTo(2));
        Assert.That(balance.GetProperty("owedTo").GetInt32(), Is.EqualTo(1));
        Assert.That(balance.GetProperty("amount").GetDecimal(), Is.EqualTo(6.25m));

        var unsettledExpenses = payload.RootElement.GetProperty("unSettledExpensesByUser");
        Assert.That(unsettledExpenses.GetArrayLength(), Is.EqualTo(2));
        var effroExpenses = unsettledExpenses[0].GetProperty("expenses");
        Assert.That(effroExpenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(effroExpenses[0].GetProperty("description").GetString(), Is.EqualTo("Groceries"));
        Assert.That(effroExpenses[0].GetProperty("date").ValueKind, Is.EqualTo(JsonValueKind.String));
        Assert.That(Guid.TryParse(effroExpenses[0].GetProperty("id").GetString(), out _), Is.True);
        Assert.That(payload.RootElement.GetProperty("settlements").GetArrayLength(), Is.Zero);
    }

    [Test]
    public async Task AddExpense_WhenDescriptionAmountOrUserIsInvalid_ReturnsBadRequest()
    {
        await using var application = new WebApplicationFactory<Program>();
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
    public async Task SettleDebt_WhenDebtExists_PaysFullDebtAndPersistsSettlementHistory()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = 2 });
        Assert.That(addResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);
        Assert.That(settlementResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using (var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync()))
        {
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

        await using var reopenedApplication = new WebApplicationFactory<Program>();
        using var reopenedClient = reopenedApplication.CreateClient();
        using var persistedResponse = await reopenedClient.GetAsync("/api/ledger");
        using var persistedPayload = JsonDocument.Parse(await persistedResponse.Content.ReadAsStringAsync());
        var persistedGroups = persistedPayload.RootElement.GetProperty("settledExpensesByUser");
        var persistedEffroExpenses = persistedGroups[0].GetProperty("expenses");
        var persistedSebExpenses = persistedGroups[1].GetProperty("expenses");
        Assert.That(persistedEffroExpenses.GetArrayLength(), Is.Zero);
        Assert.That(persistedSebExpenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(persistedSebExpenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.String));
        Assert.That(persistedPayload.RootElement.GetProperty("settlements").GetArrayLength(), Is.EqualTo(1));
        Assert.That(persistedPayload.RootElement.GetProperty("balance").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task SettleDebt_WhenNoDebtExists_ReturnsConflict()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var response = await client.PostAsync("/api/settlements", content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task EditAndDeleteExpense_WhenIdIsStable_UpdatesAndRemovesExpense()
    {
        await using var application = new WebApplicationFactory<Program>();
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

        using var ledgerResponse = await client.GetAsync("/api/ledger");
        using var ledgerPayload = JsonDocument.Parse(await ledgerResponse.Content.ReadAsStringAsync());
        Assert.That(ledgerPayload.RootElement.GetProperty("balance").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }
}
