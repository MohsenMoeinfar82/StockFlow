using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Diagnostics;
using StockFlow.Application;
using StockFlow.Infrastructure;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options => ApiDocumentation.Configure(options));
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path.Value);

builder.Services.AddStockFlowInfrastructure();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<OrderExpiryOptions>()
    .BindConfiguration("StockFlow:OrderExpiry")
    .Validate(options => options.ReservationDuration > TimeSpan.Zero &&
        options.ReservationDuration <= TimeSpan.FromDays(365) &&
        options.SweepInterval > TimeSpan.Zero && options.SweepInterval <= TimeSpan.FromHours(1),
        "Set a positive reservation duration up to 365 days and a positive sweep interval up to one hour.")
    .ValidateOnStart();
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Access.Customer, policy => policy.RequireRole(Access.Customer))
    .AddPolicy(Access.Warehouse, policy => policy.RequireRole(Access.Warehouse))
    .AddPolicy(Access.Orders, policy => policy.RequireRole(Access.Customer, Access.Warehouse));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(Access.LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

await WarehouseAccount.EnsureConfiguredAccountAsync(app.Services, app.Configuration);

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().ExcludeFromDescription();
}

app.MapGet("/", () => "StockFlow API is running.")
    .WithTags("Service")
    .WithSummary("Check that StockFlow is running.");
AuthEndpoints.Map(app);
ProductEndpoints.Map(app);
OrderEndpoints.Map(app);

app.Run();

public partial class Program { }
