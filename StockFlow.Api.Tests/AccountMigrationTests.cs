using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StockFlow.Domain;
using Xunit;

public sealed class AccountMigrationTests
{
    [Fact]
    public async Task UpgradePreservesExistingOrdersAndTheirReservations()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlite(connection).Options;
        await using var db = new StockFlowDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20261213124244_AddOrdersAndReservations");

        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Orders" ("Id", "Status") VALUES (7, 'Pending');
            INSERT INTO "OrderItems" ("OrderId", "ProductId", "Quantity", "UnitPrice") VALUES (7, 1, 2, '45.50');
            UPDATE "Products" SET "ReservedStockCount" = 2 WHERE "Id" = 1;
            """);

        await db.Database.MigrateAsync();

        Order order = await db.Orders.Include(order => order.Items).SingleAsync();
        Assert.Equal(7, order.Id);
        Assert.Null(order.CustomerId);
        Assert.Null(order.ExpiresAtUtc);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(2, Assert.Single(order.Items).Quantity);
        Assert.Equal(91m, order.Total);
        Assert.Equal(2, (await db.Products.SingleAsync()).ReservedStockCount);

        await using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check;";
        Assert.Null(await check.ExecuteScalarAsync());
    }
}
