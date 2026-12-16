using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class ApiContractTests : IAsyncLifetime
{
    private readonly StockFlowApiFactory _factory = new();
    private static readonly object Customer = new { username = "contract-buyer", password = StockFlowApiFactory.TestPassword };

    public Task InitializeAsync() => _factory.InitializeDatabaseAsync();
    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task DevelopmentDocumentDescribesRequestBodiesResponsesAndBearerAccess()
    {
        _factory.EnvironmentName = "Development";
        using HttpClient client = _factory.CreateClient();
        JsonElement document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.Equal("StockFlow API", document.GetProperty("info").GetProperty("title").GetString());
        JsonElement scheme = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());

        JsonElement paths = document.GetProperty("paths");
        JsonElement products = paths.GetProperty("/products").GetProperty("get");
        Assert.True(!products.TryGetProperty("security", out JsonElement security) || security.GetArrayLength() == 0);
        JsonElement createOrder = paths.GetProperty("/orders").GetProperty("post");
        Assert.True(createOrder.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.True(createOrder.GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json", out _));
        JsonElement responses = createOrder.GetProperty("responses");
        Assert.True(responses.GetProperty("201").GetProperty("content").TryGetProperty("application/json", out _));
        Assert.True(responses.GetProperty("409").GetProperty("content").TryGetProperty("application/problem+json", out _));
    }

    [Fact]
    public async Task MissingRoutesMissingCredentialsAndMalformedJsonReturnProblemDetails()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage noDocument = await client.GetAsync("/openapi/v1.json");
        await ReadProblemAsync(noDocument, HttpStatusCode.NotFound);
        using HttpResponseMessage missingProduct = await client.GetAsync("/products/999");
        await ReadProblemAsync(missingProduct, HttpStatusCode.NotFound);
        using HttpResponseMessage anonymous = await client.GetAsync("/orders");
        await ReadProblemAsync(anonymous, HttpStatusCode.Unauthorized);

        using StringContent malformedJson = new("{", Encoding.UTF8, "application/json");
        using HttpResponseMessage malformed = await client.PostAsync("/auth/register", malformedJson);
        await ReadProblemAsync(malformed, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BusinessRulesAndRoleFailuresUseTheSameErrorFormat()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage registration = await client.PostAsJsonAsync("/auth/register", Customer);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using HttpResponseMessage login = await client.PostAsJsonAsync("/auth/login", Customer);
        JsonElement token = await login.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("accessToken").GetString());

        using HttpResponseMessage forbidden = await client.PostAsJsonAsync("/products/1/stock", new { delta = 1 });
        await ReadProblemAsync(forbidden, HttpStatusCode.Forbidden);
        using HttpResponseMessage invalid = await client.PostAsJsonAsync("/orders", new { items = Array.Empty<object>() });
        JsonElement validation = await ReadProblemAsync(invalid, HttpStatusCode.BadRequest);
        Assert.Equal("An order needs at least one item.", validation.GetProperty("detail").GetString());
        using HttpResponseMessage insufficient = await client.PostAsJsonAsync("/orders", new { items = new[] { new { productId = 1, quantity = 11 } } });
        JsonElement conflict = await ReadProblemAsync(insufficient, HttpStatusCode.Conflict);
        Assert.Contains("10 units available", conflict.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnexpectedExceptionsReturnGenericProblemDetails()
    {
        _factory.EnvironmentName = "Development";
        using HttpClient client = _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER reject_test_user BEFORE INSERT ON Users
            BEGIN
                SELECT RAISE(ABORT, 'private database diagnostic');
            END;
            """);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", Customer);
        JsonElement problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("private database diagnostic", problem.GetRawText());
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        Assert.Equal(response.RequestMessage?.RequestUri?.AbsolutePath, problem.GetProperty("instance").GetString());
        return problem;
    }
}
