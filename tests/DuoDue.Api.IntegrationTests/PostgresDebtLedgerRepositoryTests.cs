using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using DuoDue.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace DuoDue.Api.IntegrationTests;

[TestFixture]
[NonParallelizable]
public sealed class PostgresDebtLedgerRepositoryTests
{
    private PostgreSqlContainer? postgres;
    private WebApplicationFactory<Program>? databaseApplication;
    private string? previousConnectionString;
    private string? previousAspNetCoreEnvironment;
    private string? previousDotnetEnvironment;

    [OneTimeSetUp]
    public async Task InitializeFixtureAsync()
    {
        previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        previousAspNetCoreEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        previousDotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        postgres = new PostgreSqlBuilder("postgres:19.0").Build();
        await postgres.StartAsync();

        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");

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
        Environment.SetEnvironmentVariable("ConnectionStrings__PostgreSql", previousConnectionString);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNetCoreEnvironment);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnetEnvironment);

        try
        {
            if (databaseApplication is not null)
            {
                await databaseApplication.DisposeAsync();
            }
        }
        finally
        {
            if (postgres is not null)
            {
                await postgres.DisposeAsync();
            }
        }
    }

    [Test]
    public async Task LoadAsync_WhenLedgerWasSaved_RestoresHistoryAndPersistedDebtSnapshot()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var ledger = new DebtLedger(
        [
            new Expense("Groceries", 20m, Participant.Effro, recordedAt),
            new Settlement(Participant.Seb, Participant.Effro, 7.25m, recordedAt.AddHours(1))
        ],
        new Debt(Participant.Seb, Participant.Effro, 2.75m));

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            await repository.SaveAsync(ledger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(restoredLedger.Entries.Count, Is.EqualTo(2));
            Assert.That(restoredLedger.Entries[0].Id, Is.EqualTo(ledger.Entries[1].Id));
            Assert.That(restoredLedger.Entries[1].Id, Is.EqualTo(ledger.Entries[0].Id));
            Assert.That(restoredLedger.Entries[0], Is.TypeOf<Settlement>());
            Assert.That(restoredLedger.Entries[1], Is.TypeOf<Expense>());
            AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 2.75m);

            var expense = (Expense)restoredLedger.Entries[1];
            Assert.That(expense.Description, Is.EqualTo("Groceries"));
            Assert.That(expense.PaidBy, Is.EqualTo(Participant.Effro));
            Assert.That(expense.RecordedAt, Is.EqualTo(recordedAt));
            Assert.That(expense.RecordedAt.Kind, Is.EqualTo(DateTimeKind.Utc));

            var settlement = (Settlement)restoredLedger.Entries[0];
            Assert.That(settlement.PaidBy, Is.EqualTo(Participant.Seb));
            Assert.That(settlement.PaidTo, Is.EqualTo(Participant.Effro));
            Assert.That(settlement.Amount, Is.EqualTo(7.25m));
            Assert.That(settlement.RecordedAt, Is.EqualTo(recordedAt.AddHours(1)));
            Assert.That(settlement.RecordedAt.Kind, Is.EqualTo(DateTimeKind.Utc));

            restoredLedger.RecordExpense("Coffee", 2.75m, Participant.Seb, recordedAt.AddHours(2));
            await repository.SaveAsync(restoredLedger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(restoredLedger.Entries.Count, Is.EqualTo(3));
            AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 1.37m);
        }
    }

    [Test]
    public async Task SaveAsync_WhenExistingEntriesAreSavedAgain_PreservesDatabaseIds()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var ledger = new DebtLedger(
        [
            new Expense("Groceries", 20m, Participant.Effro, recordedAt),
            new Settlement(Participant.Seb, Participant.Effro, 5m, recordedAt.AddHours(1))
        ],
        new Debt(Participant.Seb, Participant.Effro, 5m));
        Dictionary<Guid, long> idsBeforeSave;

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            await repository.SaveAsync(ledger);

            var dbContext = scope.ServiceProvider.GetRequiredService<DebtLedgerDbContext>();
            idsBeforeSave = await ReadPersistedIdsAsync(dbContext);

            var addedEntry = ledger.RecordExpense("Coffee", 4m, Participant.Seb, recordedAt.AddHours(2));
            await repository.SaveAsync(ledger);

            var idsAfterSave = await ReadPersistedIdsAsync(dbContext);
            Assert.That(idsAfterSave[ledger.Entries[0].Id], Is.EqualTo(idsBeforeSave[ledger.Entries[0].Id]));
            Assert.That(idsAfterSave[ledger.Entries[1].Id], Is.EqualTo(idsBeforeSave[ledger.Entries[1].Id]));
            Assert.That(idsBeforeSave.ContainsKey(addedEntry.Id), Is.False);
            Assert.That(idsAfterSave.ContainsKey(addedEntry.Id), Is.True);
            Assert.That(idsAfterSave.Count, Is.EqualTo(3));
        }
    }

    [Test]
    public async Task LoadAsync_WhenTimestampsDifferOrMatch_OrdersNewestFirstAndKeepsInsertionOrderForTies()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        LedgerEntry[] entries =
        [
            new Expense("First", 1m, Participant.Effro, recordedAt),
            new Expense("Second", 1m, Participant.Effro, recordedAt.AddHours(1)),
            new Expense("Newest", 1m, Participant.Effro, recordedAt.AddHours(2)),
            new Expense("Second tie", 1m, Participant.Effro, recordedAt.AddHours(1))
        ];
        var ledger = new DebtLedger(entries, null);

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            await repository.SaveAsync(ledger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(
                restoredLedger.Entries.Select(entry => entry.Id).ToArray(),
                Is.EqualTo(new[] { entries[2].Id, entries[1].Id, entries[3].Id, entries[0].Id }));
        }
    }

    private static async Task<Dictionary<Guid, long>> ReadPersistedIdsAsync(DebtLedgerDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();
        await dbContext.Database.OpenConnectionAsync();

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT \"EntryId\", \"Id\" FROM debt_ledger_entry ORDER BY \"Id\"";

            await using var reader = await command.ExecuteReaderAsync();
            var ids = new Dictionary<Guid, long>();
            while (await reader.ReadAsync())
            {
                ids.Add(reader.GetGuid(0), reader.GetInt64(1));
            }

            return ids;
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }

    private static void AssertDebt(Debt? actual, Participant owedBy, Participant owedTo, decimal amount)
    {
        Assert.That(actual, Is.Not.Null);
        Assert.That(actual!.OwedBy, Is.EqualTo(owedBy));
        Assert.That(actual.OwedTo, Is.EqualTo(owedTo));
        Assert.That(actual.Amount, Is.EqualTo(amount));
    }
}
