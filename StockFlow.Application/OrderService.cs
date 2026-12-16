using StockFlow.Domain;

namespace StockFlow.Application;

public sealed class OrderService(IStockFlowStore store, TimeProvider clock)
{
    public async Task<OrderResponse[]> ListAsync(OrderActor actor, CancellationToken cancellationToken) =>
        (await store.ListOrdersAsync(actor.VisibleCustomerId, cancellationToken)).Select(ToResponse).ToArray();

    public async Task<OrderResponse?> FindAsync(int id, OrderActor actor, CancellationToken cancellationToken)
    {
        Order? order = await store.FindOrderAsync(id, actor.VisibleCustomerId, forUpdate: false, cancellationToken);
        return order is null ? null : ToResponse(order);
    }

    public async Task<Outcome<OrderResponse>> CreateAsync(CreateOrderRequest request, int customerId,
        TimeSpan reservationDuration, CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
            return Outcome<OrderResponse>.Invalid("An order needs at least one item.");

        Dictionary<int, int> quantities = new();
        foreach (CreateOrderItemRequest? item in request.Items)
        {
            if (item is null || item.ProductId <= 0 || item.Quantity <= 0)
                return Outcome<OrderResponse>.Invalid("Every item needs a positive product ID and quantity.");
            if (!quantities.TryAdd(item.ProductId, item.Quantity))
                return Outcome<OrderResponse>.Invalid($"Product {item.ProductId} appears more than once.");
        }

        // The lock must precede the stock read so racing requests see committed reservations.
        await using var transaction = await store.BeginWriteAsync(cancellationToken);
        Dictionary<int, Product> products = await store.LoadProductsForUpdateAsync(quantities.Keys.ToArray(), cancellationToken);
        Order order = new(customerId, clock.GetUtcNow().UtcDateTime + reservationDuration);

        foreach ((int productId, int quantity) in quantities)
        {
            if (!products.TryGetValue(productId, out Product? product))
                return Outcome<OrderResponse>.Missing($"Product {productId} was not found.");
            if (quantity > product.AvailableStockCount)
                return Outcome<OrderResponse>.Conflict($"Product {productId} only has {product.AvailableStockCount} units available.");

            product.ReserveStock(quantity);
            order.AddItem(new OrderItem(product.Id, quantity, product.Price));
        }

        store.AddOrder(order);
        await store.SaveChangesAsync(cancellationToken);
        OrderResponse response;
        try
        {
            response = ToResponse(order);
        }
        catch (OverflowException)
        {
            return Outcome<OrderResponse>.Invalid("The order total is too large.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Outcome<OrderResponse>.Success(response);
    }

    public Task<Outcome<OrderResponse>> ConfirmAsync(int id, OrderActor actor, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, OrderStatus.Confirmed, actor, cancellationToken);

    public Task<Outcome<OrderResponse>> CancelAsync(int id, OrderActor actor, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, OrderStatus.Cancelled, actor, cancellationToken);

    public async Task ExpireBatchAsync(int limit, CancellationToken cancellationToken)
    {
        await using var transaction = await store.BeginWriteAsync(cancellationToken);
        DateTime utcNow = clock.GetUtcNow().UtcDateTime;
        List<Order> due = await store.LoadDueOrdersForUpdateAsync(utcNow, limit, cancellationToken);
        foreach (Order order in due)
            await ApplyTransitionAsync(order, OrderStatus.Expired, utcNow, cancellationToken);

        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Outcome<OrderResponse>> ChangeStatusAsync(int id, OrderStatus newStatus, OrderActor actor,
        CancellationToken cancellationToken)
    {
        await using var transaction = await store.BeginWriteAsync(cancellationToken);
        Order? order = await store.FindOrderAsync(id, actor.VisibleCustomerId, forUpdate: true, cancellationToken);
        if (order is null)
            return Outcome<OrderResponse>.Missing();
        if (order.Status != OrderStatus.Pending)
            return Outcome<OrderResponse>.Conflict("Only pending orders can be changed.");

        DateTime utcNow = clock.GetUtcNow().UtcDateTime;
        bool expired = order.IsDueToExpire(utcNow);
        await ApplyTransitionAsync(order, expired ? OrderStatus.Expired : newStatus, utcNow, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return expired ? Outcome<OrderResponse>.Conflict("The order reservation has expired.")
            : Outcome<OrderResponse>.Success(ToResponse(order));
    }

    private async Task ApplyTransitionAsync(Order order, OrderStatus status, DateTime utcNow,
        CancellationToken cancellationToken)
    {
        switch (status)
        {
            case OrderStatus.Confirmed: order.Confirm(utcNow); break;
            case OrderStatus.Cancelled: order.Cancel(); break;
            case OrderStatus.Expired: order.Expire(utcNow); break;
            default: throw new ArgumentOutOfRangeException(nameof(status));
        }

        int[] productIds = order.Items.Select(item => item.ProductId).ToArray();
        Dictionary<int, Product> products = await store.LoadProductsForUpdateAsync(productIds, cancellationToken);
        foreach (OrderItem item in order.Items)
        {
            if (status == OrderStatus.Confirmed)
                products[item.ProductId].ConfirmReservedStock(item.Quantity);
            else
                products[item.ProductId].ReleaseReservedStock(item.Quantity);
        }
    }

    private static OrderResponse ToResponse(Order order) =>
        new(order.Id, order.Status.ToString(), order.Items, order.Total, order.ExpiresAtUtc);
}

public sealed record OrderActor(int UserId, bool IsWarehouse)
{
    internal int? VisibleCustomerId => IsWarehouse ? null : UserId;
}

public sealed record CreateOrderRequest(IReadOnlyList<CreateOrderItemRequest?>? Items);
public sealed record CreateOrderItemRequest(int ProductId, int Quantity);
public sealed record OrderResponse(int Id, string Status, IReadOnlyList<OrderItem> Items, decimal Total, DateTime? ExpiresAtUtc);
