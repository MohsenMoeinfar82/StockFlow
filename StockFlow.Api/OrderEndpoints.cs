using StockFlow.Application;
using Microsoft.Extensions.Options;
using System.Security.Claims;

internal static class OrderEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder orders = endpoints.MapGroup("/orders").RequireAuthorization(Access.Orders).WithTags("Orders");
        orders.MapGet("", GetOrdersAsync).WithSummary("List orders visible to the signed-in account.")
            .Produces<OrderResponse[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(500);
        orders.MapGet("/{id:int}", GetOrderAsync).WithSummary("Get a visible order by ID.")
            .Produces<OrderResponse>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(500);
        orders.MapPost("", CreateOrderAsync).RequireAuthorization(Access.Customer)
            .WithSummary("Place a customer order and reserve its stock.")
            .Produces<OrderResponse>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409).ProducesProblem(415).ProducesProblem(500);
        orders.MapPost("/{id:int}/confirm", ConfirmOrderAsync).RequireAuthorization(Access.Warehouse)
            .WithSummary("Confirm a pending order as warehouse staff.")
            .Produces<OrderResponse>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404)
            .ProducesProblem(409).ProducesProblem(500);
        orders.MapPost("/{id:int}/cancel", CancelOrderAsync)
            .WithSummary("Cancel a visible pending order and release its stock.")
            .Produces<OrderResponse>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404)
            .ProducesProblem(409).ProducesProblem(500);
    }

    private static async Task<IResult> GetOrdersAsync(ClaimsPrincipal user, OrderService orders, CancellationToken cancellationToken) =>
        Results.Ok(await orders.ListAsync(Access.OrderActor(user), cancellationToken));

    private static async Task<IResult> GetOrderAsync(int id, ClaimsPrincipal user, OrderService orders,
        CancellationToken cancellationToken)
    {
        OrderResponse? order = await orders.FindAsync(id, Access.OrderActor(user), cancellationToken);
        return order is null ? Results.NotFound() : Results.Ok(order);
    }

    private static async Task<IResult> CreateOrderAsync(CreateOrderRequest request, ClaimsPrincipal user,
        OrderService orders, IOptions<OrderExpiryOptions> options, CancellationToken cancellationToken)
    {
        var result = await orders.CreateAsync(request, Access.UserId(user), options.Value.ReservationDuration, cancellationToken);
        return result.Error is { } error
            ? ApiFailure.ToResult(error)
            : Results.Created($"/orders/{result.Value!.Id}", result.Value);
    }

    private static async Task<IResult> ConfirmOrderAsync(int id, ClaimsPrincipal user, OrderService orders,
        CancellationToken cancellationToken)
    {
        var result = await orders.ConfirmAsync(id, Access.OrderActor(user), cancellationToken);
        return result.Error is { } error ? ApiFailure.ToResult(error) : Results.Ok(result.Value);
    }

    private static async Task<IResult> CancelOrderAsync(int id, ClaimsPrincipal user, OrderService orders,
        CancellationToken cancellationToken)
    {
        var result = await orders.CancelAsync(id, Access.OrderActor(user), cancellationToken);
        return result.Error is { } error ? ApiFailure.ToResult(error) : Results.Ok(result.Value);
    }
}
