using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

public sealed class OrderApiTests : IAsyncLifetime
{
    private readonly StockFlowApiFactory _factory = new();

    public Task InitializeAsync() => _factory.InitializeDatabaseAsync();
    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task ConfirmConsumesReservedStockOnlyOnce()
    {
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        using HttpResponseMessage created = await SubmitOrderAsync(customer, new Line(1, 2));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        OrderView order = await ReadAsync<OrderView>(created);
        Assert.Equal("Pending", order.Status);
        Assert.Equal(91m, order.Total);
        Assert.Equal($"/orders/{order.Id}", created.Headers.Location?.OriginalString);
        await AssertStockAsync(customer, 1, total: 10, reserved: 2, available: 8);

        using HttpResponseMessage confirmation = await warehouse.PostAsync($"/orders/{order.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        Assert.Equal("Confirmed", (await ReadAsync<OrderView>(confirmation)).Status);
        await AssertStockAsync(customer, 1, total: 8, reserved: 0, available: 8);

        using HttpResponseMessage repeated = await warehouse.PostAsync($"/orders/{order.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        await AssertStockAsync(customer, 1, total: 8, reserved: 0, available: 8);
    }

    [Fact]
    public async Task CancelReleasesReservedStock()
    {
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpResponseMessage created = await SubmitOrderAsync(customer, new Line(1, 3));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        OrderView order = await ReadAsync<OrderView>(created);
        await AssertStockAsync(customer, 1, total: 10, reserved: 3, available: 7);

        using HttpResponseMessage cancellation = await customer.PostAsync($"/orders/{order.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancellation.StatusCode);
        Assert.Equal("Cancelled", (await ReadAsync<OrderView>(cancellation)).Status);
        await AssertStockAsync(customer, 1, total: 10, reserved: 0, available: 10);

        using HttpResponseMessage repeated = await customer.PostAsync($"/orders/{order.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        await AssertStockAsync(customer, 1, total: 10, reserved: 0, available: 10);
    }

    [Fact]
    public async Task InsufficientSecondItemLeavesNoOrderOrPartialReservation()
    {
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        int limitedProduct = await CreateProductAsync(warehouse, initialStock: 1);

        using HttpResponseMessage rejected = await SubmitOrderAsync(customer, new Line(1, 2), new Line(limitedProduct, 2));
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Empty((await customer.GetFromJsonAsync<OrderView[]>("/orders"))!);
        await AssertStockAsync(customer, 1, total: 10, reserved: 0, available: 10);
        await AssertStockAsync(customer, limitedProduct, total: 1, reserved: 0, available: 1);
    }

    [Fact]
    public async Task OnlyOneConcurrentOrderCanReserveTheLastUnit()
    {
        using HttpClient first = await CreateCustomerAsync("buyer-one");
        using HttpClient second = await CreateCustomerAsync("buyer-two");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        int productId = await CreateProductAsync(warehouse, initialStock: 1);

        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<HttpResponseMessage> firstOrder = PlaceOrderWhenReadyAsync(first);
        Task<HttpResponseMessage> secondOrder = PlaceOrderWhenReadyAsync(second);
        start.SetResult();

        using HttpResponseMessage firstResponse = await firstOrder;
        using HttpResponseMessage secondResponse = await secondOrder;
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict },
            new[] { firstResponse.StatusCode, secondResponse.StatusCode }.Order().ToArray());
        await AssertStockAsync(warehouse, productId, total: 1, reserved: 1, available: 0);
        Assert.Single((await warehouse.GetFromJsonAsync<OrderView[]>("/orders"))!);

        async Task<HttpResponseMessage> PlaceOrderWhenReadyAsync(HttpClient client)
        {
            await start.Task;
            return await SubmitOrderAsync(client, new Line(productId, 1));
        }
    }

    [Fact]
    public async Task CustomersCanReadAndCancelOnlyTheirOwnOrders()
    {
        using HttpClient owner = await CreateCustomerAsync("buyer-one");
        using HttpClient other = await CreateCustomerAsync("buyer-two");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        using HttpResponseMessage created = await SubmitOrderAsync(owner, new Line(1, 1));
        OrderView order = await ReadAsync<OrderView>(created);

        Assert.Equal(order.Id, Assert.Single((await owner.GetFromJsonAsync<OrderView[]>("/orders"))!).Id);
        Assert.Empty((await other.GetFromJsonAsync<OrderView[]>("/orders"))!);
        using HttpResponseMessage hidden = await other.GetAsync($"/orders/{order.Id}");
        using HttpResponseMessage forbiddenCancellation = await other.PostAsync($"/orders/{order.Id}/cancel", null);
        using HttpResponseMessage ownerConfirmation = await owner.PostAsync($"/orders/{order.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forbiddenCancellation.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerConfirmation.StatusCode);
        Assert.Equal(order.Id, (await warehouse.GetFromJsonAsync<OrderView>($"/orders/{order.Id}"))!.Id);
        await AssertStockAsync(owner, 1, total: 10, reserved: 1, available: 9);
    }

    [Fact]
    public async Task PublicRegistrationCannotGrantWarehousePermissions()
    {
        using HttpClient anonymous = _factory.CreateClient();
        using HttpResponseMessage publicRead = await anonymous.GetAsync("/products");
        using HttpResponseMessage missingToken = await SubmitOrderAsync(anonymous, new Line(1, 1));
        using HttpResponseMessage wrongPassword = await anonymous.PostAsJsonAsync("/auth/login", new { username = StockFlowApiFactory.WarehouseUsername, password = "wrong-password-123" });
        Assert.Equal(HttpStatusCode.OK, publicRead.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missingToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);

        using HttpResponseMessage account = await anonymous.PostAsJsonAsync("/auth/register", new
        {
            username = "buyer-one",
            password = StockFlowApiFactory.TestPassword,
            role = "Warehouse"
        });
        Assert.Equal(HttpStatusCode.Created, account.StatusCode);
        using HttpResponseMessage duplicate = await anonymous.PostAsJsonAsync("/auth/register", new
        {
            username = "BUYER-ONE",
            password = StockFlowApiFactory.TestPassword
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        using HttpClient customer = await LoginAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        Assert.Equal("Customer", (await customer.GetFromJsonAsync<AccountView>("/auth/me"))!.Role);
        using HttpResponseMessage forbiddenProduct = await customer.PostAsJsonAsync("/products", new { name = "Mouse", price = 10, initialStock = 1 });
        using HttpResponseMessage forbiddenStock = await customer.PostAsJsonAsync("/products/1/stock", new { delta = 1 });
        using HttpResponseMessage forbiddenOrder = await SubmitOrderAsync(warehouse, new Line(1, 1));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenProduct.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStock.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenOrder.StatusCode);

        int productId = await CreateProductAsync(warehouse, initialStock: 1);
        using HttpResponseMessage adjustment = await warehouse.PostAsJsonAsync($"/products/{productId}/stock", new { delta = 2 });
        Assert.Equal(HttpStatusCode.OK, adjustment.StatusCode);
        await AssertStockAsync(anonymous, productId, total: 3, reserved: 0, available: 3);

        using HttpResponseMessage order = await SubmitOrderAsync(customer, new Line(productId, 2));
        Assert.Equal(HttpStatusCode.Created, order.StatusCode);
        using HttpResponseMessage tooMuch = await warehouse.PostAsJsonAsync($"/products/{productId}/stock", new { delta = -2 });
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);
        await AssertStockAsync(anonymous, productId, total: 3, reserved: 2, available: 1);
    }

    [Fact]
    public async Task BackgroundWorkerExpiresOrdersAndReleasesEveryItem()
    {
        _factory.SweepInterval = TimeSpan.FromMilliseconds(25);
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        int secondProduct = await CreateProductAsync(warehouse, initialStock: 5);
        using HttpResponseMessage created = await SubmitOrderAsync(customer, new Line(1, 2), new Line(secondProduct, 3));
        OrderView order = await ReadAsync<OrderView>(created);
        Assert.Equal(_factory.Clock.GetUtcNow().AddMinutes(15).UtcDateTime, order.ExpiresAtUtc);
        Assert.Equal(DateTimeKind.Utc, order.ExpiresAtUtc!.Value.Kind);
        _factory.Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal("Pending", (await customer.GetFromJsonAsync<OrderView>($"/orders/{order.Id}"))!.Status);

        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForExpiryAsync(customer, order.Id);
        await AssertStockAsync(customer, 1, total: 10, reserved: 0, available: 10);
        await AssertStockAsync(customer, secondProduct, total: 5, reserved: 0, available: 5);
    }

    [Fact]
    public async Task ConfirmationAtTheDeadlineExpiresTheOrderEvenBeforeTheNextSweep()
    {
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        using HttpResponseMessage created = await SubmitOrderAsync(customer, new Line(1, 2));
        OrderView order = await ReadAsync<OrderView>(created);

        _factory.Clock.Advance(TimeSpan.FromMinutes(15));
        using HttpResponseMessage confirmation = await warehouse.PostAsync($"/orders/{order.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, confirmation.StatusCode);
        Assert.Equal("Expired", (await customer.GetFromJsonAsync<OrderView>($"/orders/{order.Id}"))!.Status);
        await AssertStockAsync(customer, 1, total: 10, reserved: 0, available: 10);
    }

    [Fact]
    public async Task ConfirmationCompetingWithExpiryCannotConsumeOrReleaseStockTwice()
    {
        _factory.SweepInterval = TimeSpan.FromMilliseconds(25);
        using HttpClient customer = await CreateCustomerAsync("buyer-one");
        using HttpClient warehouse = await CreateWarehouseClientAsync();
        using HttpResponseMessage first = await SubmitOrderAsync(customer, new Line(1, 2));
        OrderView due = await ReadAsync<OrderView>(first);

        _factory.Clock.Advance(TimeSpan.FromMinutes(14));
        using HttpResponseMessage second = await SubmitOrderAsync(customer, new Line(1, 3));
        OrderView stillPending = await ReadAsync<OrderView>(second);

        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Task<HttpResponseMessage> confirmationRequest = warehouse.PostAsync($"/orders/{due.Id}/confirm", null);
        await WaitForExpiryAsync(customer, due.Id);
        using HttpResponseMessage confirmation = await confirmationRequest;
        Assert.Equal(HttpStatusCode.Conflict, confirmation.StatusCode);
        await AssertStockAsync(customer, 1, total: 10, reserved: 3, available: 7);

        using HttpResponseMessage earlierConfirmation = await warehouse.PostAsync($"/orders/{stillPending.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, earlierConfirmation.StatusCode);
        _factory.Clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal("Confirmed", (await customer.GetFromJsonAsync<OrderView>($"/orders/{stillPending.Id}"))!.Status);
        await AssertStockAsync(customer, 1, total: 7, reserved: 0, available: 7);
    }

    private static async Task WaitForExpiryAsync(HttpClient client, int orderId)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        while (true)
        {
            OrderView? order = await client.GetFromJsonAsync<OrderView>($"/orders/{orderId}", timeout.Token);
            if (order?.Status == "Expired")
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), timeout.Token);
        }
    }

    private async Task<HttpClient> CreateCustomerAsync(string username)
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage registered = await client.PostAsJsonAsync("/auth/register", new
        {
            username,
            password = StockFlowApiFactory.TestPassword
        });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        return await LoginAsync(username);
    }

    private Task<HttpClient> CreateWarehouseClientAsync() => LoginAsync(StockFlowApiFactory.WarehouseUsername);

    private async Task<HttpClient> LoginAsync(string username)
    {
        HttpClient client = _factory.CreateClient();
        try
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", new
            {
                username,
                password = StockFlowApiFactory.TestPassword
            });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await ReadAsync<TokenView>(response)).AccessToken);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static Task<HttpResponseMessage> SubmitOrderAsync(HttpClient client, params Line[] items) =>
        client.PostAsJsonAsync("/orders", new { items });

    private static async Task<int> CreateProductAsync(HttpClient warehouse, int initialStock)
    {
        using HttpResponseMessage response = await warehouse.PostAsJsonAsync("/products", new { name = "Mouse", price = 25m, initialStock });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync<ProductView>(response)).Id;
    }

    private static async Task AssertStockAsync(HttpClient client, int id, int total, int reserved, int available)
    {
        ProductView? product = await client.GetFromJsonAsync<ProductView>($"/products/{id}");
        Assert.NotNull(product);
        Assert.Equal(total, product.StockCount);
        Assert.Equal(reserved, product.ReservedStockCount);
        Assert.Equal(available, product.AvailableStockCount);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<T>())!;

    private sealed record Line(int ProductId, int Quantity);
    private sealed record TokenView(string AccessToken);
    private sealed record AccountView(string Role);
    private sealed record OrderView(int Id, string Status, decimal Total, DateTime? ExpiresAtUtc);
    private sealed record ProductView(int Id, int StockCount, int ReservedStockCount, int AvailableStockCount);
}
