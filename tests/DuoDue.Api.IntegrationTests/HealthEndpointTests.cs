using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class HealthEndpointTests
{
    [TestMethod]
    [DataRow("/health")]
    [DataRow("/weatherforecast")]
    [DataRow("/weatherforecast/")]
    public async Task LegacyEndpointsReturnNotFound(string path)
    {
        var previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        var previousAspNetCoreEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var previousDotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        Environment.SetEnvironmentVariable(
            "ConnectionStrings__PostgreSql",
            "Host=localhost;Database=duo_due;Username=postgres");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Testing");

        try
        {
            using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();
            using var response = await client.GetAsync(path);

            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", previousConnectionString);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNetCoreEnvironment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnetEnvironment);
        }
    }
}
