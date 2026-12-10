using DuoDue.Application.Interfaces;
using DuoDue.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DuoDue.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("PostgreSql");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The PostgreSql connection string is not configured.");
        }

        services.AddDbContext<DebtLedgerDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IDebtLedgerRepository, PostgresDebtLedgerRepository>();

        return services;
    }
}
