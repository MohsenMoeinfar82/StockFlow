using StockFlow.Application;
using StockFlow;

internal static class ProductEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder products = endpoints.MapGroup("/products").WithTags("Products");
        products.MapGet("", GetProductsAsync).WithSummary("List products and stock counts.")
            .Produces<Product[]>().ProducesProblem(500);
        products.MapGet("/{id:int}", GetProductAsync).WithSummary("Get a product by ID.")
            .Produces<Product>().ProducesProblem(404).ProducesProblem(500);
        products.MapPost("", CreateProductAsync).RequireAuthorization(Access.Warehouse)
            .WithSummary("Create a product as warehouse staff.")
            .Produces<Product>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(415).ProducesProblem(500);
        products.MapPost("/{id:int}/stock", AdjustStockAsync).RequireAuthorization(Access.Warehouse)
            .WithSummary("Increase or decrease stock as warehouse staff.")
            .Produces<Product>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409).ProducesProblem(415).ProducesProblem(500);
    }

    private static async Task<IResult> GetProductsAsync(ProductService products, CancellationToken cancellationToken) =>
        Results.Ok(await products.ListAsync(cancellationToken));

    private static async Task<IResult> GetProductAsync(int id, ProductService products, CancellationToken cancellationToken)
    {
        Product? product = await products.FindAsync(id, cancellationToken);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    private static async Task<IResult> CreateProductAsync(CreateProductRequest request, ProductService products,
        CancellationToken cancellationToken)
    {
        var result = await products.CreateAsync(request, cancellationToken);
        return result.Error is { } error
            ? ApiFailure.ToResult(error)
            : Results.Created($"/products/{result.Value!.Id}", result.Value);
    }

    private static async Task<IResult> AdjustStockAsync(int id, StockAdjustmentRequest request,
        ProductService products, CancellationToken cancellationToken)
    {
        var result = await products.AdjustStockAsync(id, request.Delta, cancellationToken);
        return result.Error is { } error ? ApiFailure.ToResult(error) : Results.Ok(result.Value);
    }
}
