using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace DuoDue.Api.IntegrationTests.TestHelpers;

public sealed class PostgreSqlTestEnvironment : IAsyncDisposable
{
    private const string ConnectionStringEnvironmentVariableSetting =
        "IntegrationTests:PostgreSqlConnectionStringEnvironmentVariable";
    private const string PostgreSqlImageSetting = "IntegrationTests:PostgreSqlImage";
    private const string AspNetCoreEnvironmentVariable = "ASPNETCORE_ENVIRONMENT";
    private const string DotnetEnvironmentVariable = "DOTNET_ENVIRONMENT";

    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .Build();

    public static string ConnectionStringEnvironmentVariable { get; } =
        GetRequiredSetting(ConnectionStringEnvironmentVariableSetting);

    private readonly string? previousConnectionString;
    private readonly string? previousAspNetCoreEnvironment;
    private readonly string? previousDotnetEnvironment;
    private PostgreSqlContainer? postgres;

    public PostgreSqlTestEnvironment()
    {
        previousConnectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        previousAspNetCoreEnvironment = Environment.GetEnvironmentVariable(AspNetCoreEnvironmentVariable);
        previousDotnetEnvironment = Environment.GetEnvironmentVariable(DotnetEnvironmentVariable);
    }

    public async Task InitializeAsync()
    {
        var image = GetRequiredSetting(PostgreSqlImageSetting);
        postgres = new PostgreSqlBuilder(image).Build();

        try
        {
            await postgres.StartAsync();
            Environment.SetEnvironmentVariable(ConnectionStringEnvironmentVariable, postgres.GetConnectionString());
            Environment.SetEnvironmentVariable(AspNetCoreEnvironmentVariable, "Development");
            Environment.SetEnvironmentVariable(DotnetEnvironmentVariable, "Development");
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable(ConnectionStringEnvironmentVariable, previousConnectionString);
        Environment.SetEnvironmentVariable(AspNetCoreEnvironmentVariable, previousAspNetCoreEnvironment);
        Environment.SetEnvironmentVariable(DotnetEnvironmentVariable, previousDotnetEnvironment);

        if (postgres is not null)
        {
            await postgres.DisposeAsync();
            postgres = null;
        }
    }

    private static string GetRequiredSetting(string key)
    {
        var value = Configuration[key];
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"The integration test setting '{key}' is not configured.");
    }
}
