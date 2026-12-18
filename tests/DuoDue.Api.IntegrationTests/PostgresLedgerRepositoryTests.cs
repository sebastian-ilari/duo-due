using DuoDue.Application.Interfaces;
using DuoDue.Domain;
using DuoDue.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DuoDue.Api.IntegrationTests.TestHelpers;

namespace DuoDue.Api.IntegrationTests;

[TestFixture]
[NonParallelizable]
public sealed class PostgresLedgerRepositoryTests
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
    public async Task LoadAsync_WhenLedgerWasSaved_RestoresHistoryAndPersistedBalanceSnapshot()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var settlement = new Settlement(User.Seb, User.Effro, 7.25m, recordedAt.AddHours(1));
        var ledger = new Ledger(
        [
            new Expense("Groceries", 20m, User.Effro, recordedAt, settlementId: settlement.Id)
        ],
        [settlement],
        new Balance(User.Seb, User.Effro, 2.75m));

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            await repository.SaveAsync(ledger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(restoredLedger.Expenses.Count, Is.EqualTo(1));
            Assert.That(restoredLedger.Settlements.Count, Is.EqualTo(1));
            Assert.That(restoredLedger.Expenses[0].Id, Is.EqualTo(ledger.Expenses[0].Id));
            Assert.That(restoredLedger.Settlements[0].Id, Is.EqualTo(ledger.Settlements[0].Id));
            AssertBalance(restoredLedger.Balance, User.Seb, User.Effro, 2.75m);

            var expense = restoredLedger.Expenses[0];
            Assert.That(expense.Description, Is.EqualTo("Groceries"));
            Assert.That(expense.PaidBy, Is.EqualTo(User.Effro));
            Assert.That(expense.RecordedAt, Is.EqualTo(recordedAt));
            Assert.That(expense.RecordedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(expense.SettlementId, Is.EqualTo(settlement.Id));

            var restoredSettlement = restoredLedger.Settlements[0];
            Assert.That(restoredSettlement.PaidBy, Is.EqualTo(User.Seb));
            Assert.That(restoredSettlement.PaidTo, Is.EqualTo(User.Effro));
            Assert.That(restoredSettlement.Amount, Is.EqualTo(7.25m));
            Assert.That(restoredSettlement.Date, Is.EqualTo(recordedAt.AddHours(1)));
            Assert.That(restoredSettlement.Date.Kind, Is.EqualTo(DateTimeKind.Utc));

            restoredLedger.RecordExpense("Coffee", 2.75m, User.Seb, recordedAt.AddHours(2));
            await repository.SaveAsync(restoredLedger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(restoredLedger.Expenses.Count, Is.EqualTo(2));
            Assert.That(restoredLedger.Settlements.Count, Is.EqualTo(1));
            AssertBalance(restoredLedger.Balance, User.Seb, User.Effro, 1.37m);
        }
    }

    [Test]
    public async Task SaveAsync_WhenExistingExpensesAreSavedAgain_PreservesIdsAndSettlementLinks()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var settlement = new Settlement(User.Seb, User.Effro, 5m, recordedAt.AddHours(1));
        var expense = new Expense("Groceries", 20m, User.Effro, recordedAt, settlementId: settlement.Id);
        var ledger = new Ledger(
        [expense],
        [settlement],
        new Balance(User.Seb, User.Effro, 5m));
        var settlementId = ledger.Settlements[0].Id;

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            await repository.SaveAsync(ledger);

            var addedEntry = ledger.RecordExpense("Coffee", 4m, User.Seb, recordedAt.AddHours(2));
            await repository.SaveAsync(ledger);

            var restoredLedger = await repository.LoadAsync();
            Assert.That(restoredLedger.Expenses.Select(item => item.Id), Does.Contain(expense.Id));
            Assert.That(restoredLedger.Expenses.Select(item => item.Id), Does.Contain(addedEntry.Id));
            Assert.That(restoredLedger.Expenses.Single(item => item.Id == expense.Id).SettlementId, Is.EqualTo(settlementId));
            Assert.That(restoredLedger.Settlements.Select(item => item.Id), Is.EqualTo(new[] { settlementId }));
        }
    }

    [Test]
    public async Task SaveAsync_WhenLedgerContainsBothRecordTypes_UsesSeparateSchemaAndSettlementForeignKey()
    {
        var date = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        var settlement = new Settlement(User.Seb, User.Effro, 5m, date);
        var expense = new Expense("Groceries", 10m, User.Effro, date, settlementId: settlement.Id);
        var ledger = new Ledger([expense], [settlement], null);

        await using var application = new WebApplicationFactory<Program>();
        await using var scope = application.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
        await repository.SaveAsync(ledger);

        var dbContext = scope.ServiceProvider.GetRequiredService<DuoDueDbContext>();
        var connection = dbContext.Database.GetDbConnection();
        await dbContext.Database.OpenConnectionAsync();

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT to_regclass('public.balance') IS NOT NULL " +
                "AND to_regclass('public.expenses') IS NOT NULL " +
                "AND to_regclass('public.settlements') IS NOT NULL " +
                "AND to_regclass('public.debt_ledger') IS NULL " +
                "AND to_regclass('public.debt_ledger_entry') IS NULL " +
                "AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'expenses' AND column_name = 'SettlementId') " +
                "AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'balance' AND column_name = 'OwedBy') " +
                "AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'balance' AND column_name = 'OwedTo') " +
                "AND NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'expenses' AND column_name IN ('EntryType', 'PaidTo')) " +
                "AND (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'expenses') = 6 " +
                "AND (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'settlements') = 5 " +
                "AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'settlements' AND column_name = 'Date')";

            Assert.That(await command.ExecuteScalarAsync(), Is.EqualTo(true));
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }

    [Test]
    public async Task LoadAsync_WhenTimestampsDiffer_OrdersExpensesAndSettlementsNewestFirst()
    {
        var recordedAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        Expense[] expenses =
        [
            new Expense("First", 1m, User.Effro, recordedAt),
            new Expense("Newest", 1m, User.Effro, recordedAt.AddHours(2)),
            new Expense("Second", 1m, User.Effro, recordedAt.AddHours(1))
        ];
        Settlement[] settlements =
        [
            new Settlement(User.Seb, User.Effro, 1m, recordedAt),
            new Settlement(User.Effro, User.Seb, 1m, recordedAt.AddHours(1))
        ];
        var ledger = new Ledger(expenses, settlements, null);

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            await repository.SaveAsync(ledger);
        }

        await using (var application = new WebApplicationFactory<Program>())
        {
            await using var scope = application.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILedgerRepository>();
            var restoredLedger = await repository.LoadAsync();

            Assert.That(
                restoredLedger.Expenses.Select(expense => expense.Id).ToArray(),
                Is.EqualTo(new[] { expenses[1].Id, expenses[2].Id, expenses[0].Id }));
            Assert.That(
                restoredLedger.Settlements.Select(settlement => settlement.Id).ToArray(),
                Is.EqualTo(new[] { settlements[1].Id, settlements[0].Id }));
        }
    }

    private static void AssertBalance(Balance? actual, User owedBy, User owedTo, decimal amount)
    {
        Assert.That(actual, Is.Not.Null);
        Assert.That(actual!.OwedBy, Is.EqualTo(owedBy));
        Assert.That(actual.OwedTo, Is.EqualTo(owedTo));
        Assert.That(actual.Amount, Is.EqualTo(amount));
    }
}
