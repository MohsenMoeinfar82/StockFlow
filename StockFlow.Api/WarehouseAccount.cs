using StockFlow.Application;

internal static class WarehouseAccount
{
    public static async Task EnsureConfiguredAccountAsync(IServiceProvider services, IConfiguration configuration)
    {
        string? username = configuration["StockFlow:Warehouse:Username"];
        string? password = configuration["StockFlow:Warehouse:Password"];
        if (username is null && password is null)
            return;

        await using var scope = services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.EnsureWarehouseAccountAsync(username, password, CancellationToken.None);
    }
}
