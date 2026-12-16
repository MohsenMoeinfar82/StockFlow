using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StockFlow.Application;

namespace StockFlow.Infrastructure;

public static class ServiceRegistration
{
    public static void AddStockFlowInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<StockFlowDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            string path = configuration["StockFlow:DatabasePath"] ?? "stockflow.db";
            var connection = new SqliteConnectionStringBuilder
            {
                DataSource = Path.GetFullPath(path, environment.ContentRootPath),
                ForeignKeys = true
            };
            options.UseSqlite(connection.ConnectionString);
        });
        services.AddScoped<IStockFlowStore, SqliteStockFlowStore>();
        services.AddScoped<IAccountPasswordHasher, IdentityPasswordHasher>();
        services.AddHostedService<OrderExpiryWorker>();
    }

    private sealed class IdentityPasswordHasher : IAccountPasswordHasher
    {
        private readonly PasswordHasher<StockFlowUser> _hasher = new();

        public string Hash(StockFlowUser user, string password) => _hasher.HashPassword(user, password);

        public PasswordCheck Verify(StockFlowUser user, string password) =>
            _hasher.VerifyHashedPassword(user, user.PasswordHash, password) switch
            {
                PasswordVerificationResult.Success => PasswordCheck.Valid,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.RehashNeeded,
                _ => PasswordCheck.Invalid
            };
    }
}
