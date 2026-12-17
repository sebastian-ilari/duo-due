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
        var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
        await repository.SaveAsync(new DebtLedger());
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
    public async Task GetLedger_WhenExpenseExists_ReturnsDebtAndExpensesGroupedByParticipant()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = "Effro" });
        Assert.That(addResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var response = await client.GetAsync("/api/ledger");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var debt = payload.RootElement.GetProperty("currentDebt");
        Assert.That(debt.GetProperty("owedBy").GetString(), Is.EqualTo("Seb"));
        Assert.That(debt.GetProperty("owedTo").GetString(), Is.EqualTo("Effro"));
        Assert.That(debt.GetProperty("amount").GetDecimal(), Is.EqualTo(6.25m));

        var participantExpenses = payload.RootElement.GetProperty("expensesByParticipant");
        Assert.That(participantExpenses.GetArrayLength(), Is.EqualTo(2));
        var effroExpenses = participantExpenses[0].GetProperty("expenses");
        Assert.That(effroExpenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(effroExpenses[0].GetProperty("description").GetString(), Is.EqualTo("Groceries"));
        Assert.That(effroExpenses[0].GetProperty("paidBy").GetString(), Is.EqualTo("Effro"));
        Assert.That(effroExpenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(Guid.TryParse(effroExpenses[0].GetProperty("id").GetString(), out _), Is.True);
        Assert.That(payload.RootElement.GetProperty("settlements").GetArrayLength(), Is.Zero);
    }

    [Test]
    public async Task AddExpense_WhenDescriptionAmountOrParticipantIsInvalid_ReturnsBadRequest()
    {
        await using var application = new WebApplicationFactory<Program>();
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
    public async Task SettleDebt_WhenDebtExists_PaysFullDebtAndPersistsSettlementHistory()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = "Seb" });
        Assert.That(addResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);
        Assert.That(settlementResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using (var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync()))
        {
            Assert.That(payload.RootElement.GetProperty("currentDebt").ValueKind, Is.EqualTo(JsonValueKind.Null));
            var effroExpenses = payload.RootElement.GetProperty("expensesByParticipant")[0].GetProperty("expenses");
            Assert.That(effroExpenses.GetArrayLength(), Is.EqualTo(0));
            var sebExpenses = payload.RootElement.GetProperty("expensesByParticipant")[1].GetProperty("expenses");
            Assert.That(sebExpenses.GetArrayLength(), Is.EqualTo(1));
            Assert.That(sebExpenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.String));
            var settlements = payload.RootElement.GetProperty("settlements");
            Assert.That(settlements.GetArrayLength(), Is.EqualTo(1));
            Assert.That(settlements[0].GetProperty("description").GetString(), Is.EqualTo("Effro settled debt"));
            Assert.That(settlements[0].GetProperty("paidBy").GetString(), Is.EqualTo("Effro"));
            Assert.That(settlements[0].GetProperty("paidTo").GetString(), Is.EqualTo("Seb"));
            Assert.That(settlements[0].GetProperty("amount").GetDecimal(), Is.EqualTo(15m));
        }

        await using var reopenedApplication = new WebApplicationFactory<Program>();
        using var reopenedClient = reopenedApplication.CreateClient();
        using var persistedResponse = await reopenedClient.GetAsync("/api/ledger");
        using var persistedPayload = JsonDocument.Parse(await persistedResponse.Content.ReadAsStringAsync());
        var persistedGroups = persistedPayload.RootElement.GetProperty("expensesByParticipant");
        var persistedEffroExpenses = persistedGroups[0].GetProperty("expenses");
        var persistedSebExpenses = persistedGroups[1].GetProperty("expenses");
        Assert.That(persistedEffroExpenses.GetArrayLength(), Is.Zero);
        Assert.That(persistedSebExpenses.GetArrayLength(), Is.EqualTo(1));
        Assert.That(persistedSebExpenses[0].GetProperty("settledOn").ValueKind, Is.EqualTo(JsonValueKind.String));
        Assert.That(persistedPayload.RootElement.GetProperty("settlements").GetArrayLength(), Is.EqualTo(1));
        Assert.That(persistedPayload.RootElement.GetProperty("currentDebt").ValueKind, Is.EqualTo(JsonValueKind.Null));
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

        using var ledgerResponse = await client.GetAsync("/api/ledger");
        using var ledgerPayload = JsonDocument.Parse(await ledgerResponse.Content.ReadAsStringAsync());
        Assert.That(ledgerPayload.RootElement.GetProperty("currentDebt").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }
}
