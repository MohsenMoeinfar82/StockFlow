namespace StockFlow.Application;

public sealed class ProductService(IStockFlowStore store)
{
    public Task<List<Product>> ListAsync(CancellationToken cancellationToken) => store.ListProductsAsync(cancellationToken);

    public Task<Product?> FindAsync(int id, CancellationToken cancellationToken) =>
        store.FindProductAsync(id, forUpdate: false, cancellationToken);

    public async Task<Outcome<Product>> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return Outcome<Product>.Invalid("Product name is required.");
        if (request.Price <= 0m)
            return Outcome<Product>.Invalid("Price must be greater than zero.");
        if (request.InitialStock < 0)
            return Outcome<Product>.Invalid("Initial stock cannot be negative.");

        Product product = new(0, request.Name, request.Price, request.InitialStock);
        store.AddProduct(product);
        await store.SaveChangesAsync(cancellationToken);
        return Outcome<Product>.Success(product);
    }

    public async Task<Outcome<Product>> AdjustStockAsync(int id, int delta, CancellationToken cancellationToken)
    {
        if (delta == 0)
            return Outcome<Product>.Invalid("The stock adjustment must be nonzero.");

        await using var transaction = await store.BeginWriteAsync(cancellationToken);
        Product? product = await store.FindProductAsync(id, forUpdate: true, cancellationToken);
        if (product is null)
            return Outcome<Product>.Missing();
        if (delta > int.MaxValue - product.StockCount || delta < -product.AvailableStockCount)
            return Outcome<Product>.Conflict("The adjustment exceeds the allowed stock or would remove reserved units.");

        if (delta > 0)
            product.AddStock(delta);
        else
            product.RemoveStock(-delta);

        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Outcome<Product>.Success(product);
    }
}

public sealed record CreateProductRequest(string? Name, decimal Price, int InitialStock);
public sealed record StockAdjustmentRequest(int Delta);
