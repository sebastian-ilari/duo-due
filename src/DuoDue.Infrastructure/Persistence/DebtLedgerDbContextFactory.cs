using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DuoDue.Infrastructure.Persistence;

public sealed class DebtLedgerDbContextFactory : IDesignTimeDbContextFactory<DebtLedgerDbContext>
{
    public DebtLedgerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__PostgreSql environment variable before running EF Core tooling.");
        }

        var options = new DbContextOptionsBuilder<DebtLedgerDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new DebtLedgerDbContext(options);
    }
}
