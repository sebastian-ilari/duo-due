using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using DuoDue.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class PostgresDebtLedgerRepositoryTests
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
    public async Task SaveAndLoadRestoresHistoryAndUsesThePersistedDebtSnapshot()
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

            Assert.AreEqual(2, restoredLedger.Entries.Count);
            Assert.AreEqual(ledger.Entries[1].Id, restoredLedger.Entries[0].Id);
            Assert.AreEqual(ledger.Entries[0].Id, restoredLedger.Entries[1].Id);
            Assert.IsTrue(restoredLedger.Entries[0] is Settlement);
            Assert.IsTrue(restoredLedger.Entries[1] is Expense);
            AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 2.75m);

            var expense = (Expense)restoredLedger.Entries[1];
            Assert.AreEqual("Groceries", expense.Description);
            Assert.AreEqual(Participant.Effro, expense.PaidBy);
            Assert.AreEqual(recordedAt, expense.RecordedAt);
            Assert.AreEqual(DateTimeKind.Utc, expense.RecordedAt.Kind);

            var settlement = (Settlement)restoredLedger.Entries[0];
            Assert.AreEqual(Participant.Seb, settlement.PaidBy);
            Assert.AreEqual(Participant.Effro, settlement.PaidTo);
            Assert.AreEqual(7.25m, settlement.Amount);
            Assert.AreEqual(recordedAt.AddHours(1), settlement.RecordedAt);
            Assert.AreEqual(DateTimeKind.Utc, settlement.RecordedAt.Kind);

            restoredLedger.RecordExpense("Coffee", 2.75m, Participant.Seb, recordedAt.AddHours(2));
            await repository.SaveAsync(restoredLedger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IDebtLedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.AreEqual(3, restoredLedger.Entries.Count);
            AssertDebt(restoredLedger.CurrentDebt, Participant.Seb, Participant.Effro, 1.37m);
        }
    }

    [TestMethod]
    public async Task SaveAsync_PreservesDatabaseIdsForExistingEntries()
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
            Assert.AreEqual(idsBeforeSave[ledger.Entries[0].Id], idsAfterSave[ledger.Entries[0].Id]);
            Assert.AreEqual(idsBeforeSave[ledger.Entries[1].Id], idsAfterSave[ledger.Entries[1].Id]);
            Assert.IsFalse(idsBeforeSave.ContainsKey(addedEntry.Id));
            Assert.IsTrue(idsAfterSave.ContainsKey(addedEntry.Id));
            Assert.AreEqual(3, idsAfterSave.Count);
        }
    }

    [TestMethod]
    public async Task LoadAsync_OrdersEntriesByRecordedAtDescendingAndKeepsEqualTimestampsInInsertionOrder()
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

            CollectionAssert.AreEqual(
                new[] { entries[2].Id, entries[1].Id, entries[3].Id, entries[0].Id },
                restoredLedger.Entries.Select(entry => entry.Id).ToArray());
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
        Assert.IsNotNull(actual);
        Assert.AreEqual(owedBy, actual.OwedBy);
        Assert.AreEqual(owedTo, actual.OwedTo);
        Assert.AreEqual(amount, actual.Amount);
    }
}
