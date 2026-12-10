using DuoDue.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DuoDue.Api.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class PostgresPersistenceTests
{
    private static readonly Guid EffroId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [TestMethod]
    public async Task PersistsExpenseHistoryAndCurrentDebtAcrossContexts()
    {
        var connectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Inconclusive("Set TEST_DATABASE_CONNECTION_STRING to a dedicated PostgreSQL test database.");
        }

        var options = new DbContextOptionsBuilder<DuoDueDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var dbContext = new DuoDueDbContext(options);
        await dbContext.Database.MigrateAsync();

        var currentBalance = await dbContext.DebtBalances.SingleAsync();
        var originalAmount = currentBalance.Amount;
        var originalUpdatedAt = currentBalance.UpdatedAt;
        var expenseId = Guid.NewGuid();

        try
        {
            dbContext.ExpenseEntries.Add(new ExpenseEntry
            {
                Id = expenseId,
                Description = "Persistence test expense",
                Amount = 12.34m,
                PaidById = EffroId,
                OccurredAt = DateTimeOffset.UtcNow,
                Type = ExpenseEntryType.Expense
            });
            currentBalance.Amount = 12.34m;
            currentBalance.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync();

            await using var verificationContext = new DuoDueDbContext(options);
            var savedExpense = await verificationContext.ExpenseEntries
                .AsNoTracking()
                .Include(entry => entry.PaidBy)
                .SingleAsync(entry => entry.Id == expenseId);
            var savedBalance = await verificationContext.DebtBalances
                .AsNoTracking()
                .SingleAsync();

            Assert.AreEqual("Persistence test expense", savedExpense.Description);
            Assert.AreEqual(12.34m, savedExpense.Amount);
            Assert.AreEqual("Effro", savedExpense.PaidBy.DisplayName);
            Assert.AreEqual(12.34m, savedBalance.Amount);
        }
        finally
        {
            await using var cleanupContext = new DuoDueDbContext(options);
            var expense = await cleanupContext.ExpenseEntries.FindAsync(expenseId);
            if (expense is not null)
            {
                cleanupContext.ExpenseEntries.Remove(expense);
            }

            var balance = await cleanupContext.DebtBalances.SingleAsync();
            balance.Amount = originalAmount;
            balance.UpdatedAt = originalUpdatedAt;
            await cleanupContext.SaveChangesAsync();
        }
    }
}
