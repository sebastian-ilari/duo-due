using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class HealthEndpointTests
{
    [TestMethod]
    public async Task GetHealthReturnsHealthyStatus()
    {
        var originalConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        var originalApplyMigrations = Environment.GetEnvironmentVariable("Database__ApplyMigrations");
        var testDatabaseConnectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_CONNECTION_STRING");
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            string.IsNullOrWhiteSpace(testDatabaseConnectionString)
                ? "Host=localhost;Database=duodue_tests;Username=postgres;Password=postgres"
                : testDatabaseConnectionString);
        Environment.SetEnvironmentVariable(
            "Database__ApplyMigrations",
            string.IsNullOrWhiteSpace(testDatabaseConnectionString) ? "false" : "true");

        try
        {
            using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();
            using var response = await client.GetAsync("/health");

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

            using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.AreEqual("Healthy", payload.RootElement.GetProperty("status").GetString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", originalConnectionString);
            Environment.SetEnvironmentVariable("Database__ApplyMigrations", originalApplyMigrations);
        }
    }
}
