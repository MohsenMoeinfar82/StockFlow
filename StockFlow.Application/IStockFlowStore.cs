using StockFlow.Domain;

namespace StockFlow.Application;

public interface IStockFlowStore
{
    Task<IWriteTransaction> BeginWriteAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<List<Product>> ListProductsAsync(CancellationToken cancellationToken);
    Task<Product?> FindProductAsync(int id, bool forUpdate, CancellationToken cancellationToken);
    Task<Dictionary<int, Product>> LoadProductsForUpdateAsync(int[] ids, CancellationToken cancellationToken);
    void AddProduct(Product product);

    Task<List<Order>> ListOrdersAsync(int? customerId, CancellationToken cancellationToken);
    Task<Order?> FindOrderAsync(int id, int? customerId, bool forUpdate, CancellationToken cancellationToken);
    Task<List<Order>> LoadDueOrdersForUpdateAsync(DateTime utcNow, int limit, CancellationToken cancellationToken);
    void AddOrder(Order order);

    Task<StockFlowUser?> FindUserAsync(string normalizedUsername, CancellationToken cancellationToken);
    Task<bool> TryAddUserAsync(StockFlowUser user, CancellationToken cancellationToken);
}

public interface IWriteTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
