using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StockFlow.Application;
using StockFlow.Domain;

namespace StockFlow.Infrastructure;

internal sealed class SqliteStockFlowStore(StockFlowDbContext db) : IStockFlowStore
{
    public async Task<IWriteTransaction> BeginWriteAsync(CancellationToken cancellationToken) =>
        new WriteTransaction(await db.Database.BeginTransactionAsync(cancellationToken));

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public Task<List<Product>> ListProductsAsync(CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().ToListAsync(cancellationToken);

    public Task<Product?> FindProductAsync(int id, bool forUpdate, CancellationToken cancellationToken) =>
        (forUpdate ? db.Products : db.Products.AsNoTracking()).FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public Task<Dictionary<int, Product>> LoadProductsForUpdateAsync(int[] ids, CancellationToken cancellationToken) =>
        db.Products.Where(product => ids.Contains(product.Id)).ToDictionaryAsync(product => product.Id, cancellationToken);

    public void AddProduct(Product product) => db.Products.Add(product);

    public Task<List<Order>> ListOrdersAsync(int? customerId, CancellationToken cancellationToken) =>
        OrdersFor(customerId).AsNoTracking().Include(order => order.Items)
            .OrderByDescending(order => order.Id).ToListAsync(cancellationToken);

    public Task<Order?> FindOrderAsync(int id, int? customerId, bool forUpdate, CancellationToken cancellationToken)
    {
        IQueryable<Order> query = OrdersFor(customerId);
        if (!forUpdate)
            query = query.AsNoTracking();
        return query.Include(order => order.Items).FirstOrDefaultAsync(order => order.Id == id, cancellationToken);
    }

    public Task<List<Order>> LoadDueOrdersForUpdateAsync(DateTime utcNow, int limit, CancellationToken cancellationToken) =>
        db.Orders.Where(order => order.Status == OrderStatus.Pending && order.ExpiresAtUtc <= utcNow)
            .OrderBy(order => order.ExpiresAtUtc).ThenBy(order => order.Id).Take(limit)
            .Include(order => order.Items).ToListAsync(cancellationToken);

    public void AddOrder(Order order) => db.Orders.Add(order);

    public Task<StockFlowUser?> FindUserAsync(string normalizedUsername, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(user => user.NormalizedUsername == normalizedUsername, cancellationToken);

    public async Task<bool> TryAddUserAsync(StockFlowUser user, CancellationToken cancellationToken)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            db.Entry(user).State = EntityState.Detached;
            return false;
        }
    }

    private IQueryable<Order> OrdersFor(int? customerId) => customerId is int id
        ? db.Orders.Where(order => order.CustomerId == id)
        : db.Orders;

    private sealed class WriteTransaction(IDbContextTransaction transaction) : IWriteTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
