using StockFlow.Application;
using Microsoft.AspNetCore.Authentication.BearerToken;
using System.Globalization;
using System.Security.Claims;

internal static class AuthEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder auth = endpoints.MapGroup("/auth").WithTags("Authentication");
        auth.MapPost("/register", RegisterAsync).RequireRateLimiting(Access.LoginRateLimit)
            .WithSummary("Register a customer account.")
            .Produces(201).ProducesProblem(400).ProducesProblem(409).ProducesProblem(415)
            .ProducesProblem(429).ProducesProblem(500);
        auth.MapPost("/login", LoginAsync).RequireRateLimiting(Access.LoginRateLimit)
            .WithSummary("Sign in and obtain an access token.")
            .Produces<AccessTokenResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(415)
            .ProducesProblem(429).ProducesProblem(500);
        auth.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new AccountResponse(
            Access.UserId(user), user.Identity?.Name, user.FindFirstValue(ClaimTypes.Role))))
            .RequireAuthorization().WithSummary("Get the signed-in account.")
            .Produces<AccountResponse>().ProducesProblem(401).ProducesProblem(500);
    }

    private static async Task<IResult> RegisterAsync(Credentials request, AccountService accounts,
        CancellationToken cancellationToken)
    {
        var result = await accounts.RegisterAsync(request, cancellationToken);
        return result.Error is { } error ? ApiFailure.ToResult(error) : Results.StatusCode(StatusCodes.Status201Created);
    }

    private static async Task<IResult> LoginAsync(Credentials request, AccountService accounts,
        CancellationToken cancellationToken)
    {
        var result = await accounts.LoginAsync(request, cancellationToken);
        if (result.Error is { } error)
            return ApiFailure.ToResult(error);

        AccountIdentity user = result.Value!;
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role)
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, BearerTokenDefaults.AuthenticationScheme));
        return Results.SignIn(principal, authenticationScheme: BearerTokenDefaults.AuthenticationScheme);
    }
}

internal record AccountResponse(int Id, string? Username, string? Role);
