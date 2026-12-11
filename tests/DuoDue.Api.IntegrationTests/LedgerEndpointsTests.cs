using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class LedgerEndpointsTests
{
    private PostgreSqlContainer? postgres;
    private string? previousConnectionString;
    private string? previousAspNetCoreEnvironment;
    private string? previousDotnetEnvironment;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        previousAspNetCoreEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        previousDotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        var container = new PostgreSqlBuilder("postgres:19.0").Build();
        postgres = container;
        await container.StartAsync();

        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", container.GetConnectionString());
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", previousConnectionString);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNetCoreEnvironment);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnetEnvironment);

        if (postgres is not null)
        {
            await postgres.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task GetLedgerReturnsDebtAndHistoryGroupedByParticipant()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Groceries", amount = 12.50m, paidBy = "Effro" });
        Assert.AreEqual(HttpStatusCode.Created, addResponse.StatusCode);

        using var response = await client.GetAsync("/api/ledger");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var debt = payload.RootElement.GetProperty("currentDebt");
        Assert.AreEqual("Seb", debt.GetProperty("owedBy").GetString());
        Assert.AreEqual("Effro", debt.GetProperty("owedTo").GetString());
        Assert.AreEqual(12.50m, debt.GetProperty("amount").GetDecimal());

        var participantEntries = payload.RootElement.GetProperty("entriesByParticipant");
        Assert.AreEqual(2, participantEntries.GetArrayLength());
        var effroEntries = participantEntries[0].GetProperty("entries");
        Assert.AreEqual(1, effroEntries.GetArrayLength());
        Assert.AreEqual("Groceries", effroEntries[0].GetProperty("description").GetString());
        Assert.AreEqual("Effro", effroEntries[0].GetProperty("paidBy").GetString());
        Assert.IsTrue(Guid.TryParse(effroEntries[0].GetProperty("id").GetString(), out _));
    }

    [TestMethod]
    public async Task AddExpenseRejectsInvalidDescriptionAmountAndParticipant()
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

        Assert.AreEqual(HttpStatusCode.BadRequest, invalidDescription.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidAmount.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidParticipant.StatusCode);
    }

    [TestMethod]
    public async Task SettlementPaysTheFullDebtAndPersistsSettlementHistory()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();
        using var addResponse = await client.PostAsJsonAsync(
            "/api/expenses",
            new { description = "Dinner", amount = 30m, paidBy = "Seb" });
        Assert.AreEqual(HttpStatusCode.Created, addResponse.StatusCode);

        using var settlementResponse = await client.PostAsync("/api/settlements", content: null);
        Assert.AreEqual(HttpStatusCode.OK, settlementResponse.StatusCode);

        using (var payload = JsonDocument.Parse(await settlementResponse.Content.ReadAsStringAsync()))
        {
            Assert.AreEqual(JsonValueKind.Null, payload.RootElement.GetProperty("currentDebt").ValueKind);
            var effroEntries = payload.RootElement.GetProperty("entriesByParticipant")[0].GetProperty("entries");
            Assert.AreEqual(1, effroEntries.GetArrayLength());
            Assert.AreEqual("Settlement", effroEntries[0].GetProperty("type").GetString());
            Assert.AreEqual("Effro paid Seb", effroEntries[0].GetProperty("description").GetString());
            Assert.AreEqual(30m, effroEntries[0].GetProperty("amount").GetDecimal());
        }

        await using var reopenedApplication = new WebApplicationFactory<Program>();
        using var reopenedClient = reopenedApplication.CreateClient();
        using var persistedResponse = await reopenedClient.GetAsync("/api/ledger");
        using var persistedPayload = JsonDocument.Parse(await persistedResponse.Content.ReadAsStringAsync());
        var persistedGroups = persistedPayload.RootElement.GetProperty("entriesByParticipant");
        var persistedEffroEntries = persistedGroups[0].GetProperty("entries");
        var persistedSebEntries = persistedGroups[1].GetProperty("entries");
        Assert.AreEqual(1, persistedEffroEntries.GetArrayLength());
        Assert.AreEqual(1, persistedSebEntries.GetArrayLength());
        Assert.AreEqual(JsonValueKind.Null, persistedPayload.RootElement.GetProperty("currentDebt").ValueKind);
    }

    [TestMethod]
    public async Task SettlementWithoutDebtReturnsConflict()
    {
        await using var application = new WebApplicationFactory<Program>();
        using var client = application.CreateClient();

        using var response = await client.PostAsync("/api/settlements", content: null);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
    }

    [TestMethod]
    public async Task ExpensesCanBeEditedAndDeletedByStableId()
    {
        await using var application = new WebApplicationFactory<Program>();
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

        using var ledgerResponse = await client.GetAsync("/api/ledger");
        using var ledgerPayload = JsonDocument.Parse(await ledgerResponse.Content.ReadAsStringAsync());
        Assert.AreEqual(JsonValueKind.Null, ledgerPayload.RootElement.GetProperty("currentDebt").ValueKind);
    }
}
