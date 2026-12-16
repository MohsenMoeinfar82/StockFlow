# StockFlow learning guide

This guide follows the project through the original product API. The [project README](README.md) covers the features added later, and the [architecture walkthrough](ARCHITECTURE.md) shows where those features live in the current solution.

## 1. From a console program to a web API

The console exercise taught us how to protect inventory rules. The program created a `Product` with 5 units, removed 3, rejected an attempt to remove 4 more, and rejected a negative addition. The final count was 2. `Product` owns those rules and reports violations through exceptions. The console decides what to display. The same model can therefore serve a web API without depending on HTTP or the console.

The [solution](StockFlow.slnx) groups three .NET 10 projects. Each `.csproj` describes how its project is built and what it depends on.

| Project | Responsibility |
| --- | --- |
| `StockFlow` | The [console exercise](StockFlow/Program.cs) demonstrates inventory rules directly. |
| `StockFlow.Domain` | The shared [Product](StockFlow.Domain/Product.cs) model enforces a nonblank name, a positive price, nonnegative starting stock, and valid adjustments. |
| `StockFlow.Api` | The web application receives requests, chooses responses, and saves products in SQLite. |

The console and API both reference the domain project. This lets us keep one implementation of the product rules. `Microsoft.NET.Sdk.Web` configures the API as an ASP.NET Core web project.

## 2. How the server starts

In [the API's Program.cs](StockFlow.Api/Program.cs), `WebApplication.CreateBuilder(args)` creates a `WebApplicationBuilder`. Its `Services` property is an `IServiceCollection`, the place where we register dependencies such as the database context. `Build()` creates the `WebApplication`. We then register routes, and `Run()` starts the host. Kestrel is the HTTP server that listens for incoming requests and hands them to ASP.NET Core. [ASP.NET Core Minimal APIs](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis?view=aspnetcore-10.0) · [Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-10.0)

The [launch profile](StockFlow.Api/Properties/launchSettings.json) gives local runs the address `http://localhost:5183` and the `Development` environment. `localhost` points to your computer and `5183` is the port the server listens on. The profile launches the project directly. We turned off automatic browser launch and Hot Reload for this profile after encountering a Visual Studio Browser Refresh error. The successful startup log contains `Now listening on`, and the root route gives us a quick check that the server is responding. [Visual Studio Hot Reload settings](https://learn.microsoft.com/en-us/visualstudio/debugger/edit-and-continue?view=visualstudio)

## 3. HTTP, REST and Minimal APIs

A client such as a browser or Postman sends an **HTTP request**. The request has a method and a URL, and it can carry headers and a body. The server sends a **response** containing a status code, headers and, when needed, a body. `GET` reads data. `POST` submits data to create a product in StockFlow. In our REST-style design, `/products` identifies the collection and `/products/1` identifies an individual product. JSON is the format we use to exchange product data.

**Minimal API** is the ASP.NET Core programming model we use to set up those routes directly with `MapGet` and `MapPost`. A controller-based API puts handlers in controller actions. Our [ProductEndpoints](StockFlow.Api/ProductEndpoints.cs) class accepts an `IEndpointRouteBuilder`, an interface for registering routes. `MapGroup("/products")` returns a `RouteGroupBuilder`, so the three handlers share a URL prefix. Routing matches the method and path, then runs the matching handler. [Minimal API route handlers and groups](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis?view=aspnetcore-10.0)

| Request | What StockFlow returns |
| --- | --- |
| `GET /` | `200 OK` with a plain-text startup message. |
| `GET /products` | `200 OK` with a JSON array, which can be empty. |
| `GET /products/{id:int}` | `200 OK` with a product, or `404 Not Found` if the ID has no matching row. The `int` route constraint also prevents noninteger path values from matching this route. |
| `POST /products` | `201 Created` with the new product and its URL in the `Location` header, or `400 Bad Request` for invalid product values. |

`IResult` is the ASP.NET Core interface for an endpoint's HTTP result. `Results.Ok`, `Results.NotFound`, `Results.BadRequest` and `Results.Created` build results that ASP.NET Core writes as a response. The handlers return `Task<IResult>` because the result is produced after the database operation. The API serializes product responses to JSON with fields such as `id`, `name`, `price` and `stockCount`. [Minimal API responses](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses?view=aspnetcore-10.0)

### Where handler inputs come from

| Handler input | How ASP.NET Core supplies it |
| --- | --- |
| `id` | Reads the `{id}` segment of the URL. |
| `CreateProductRequest` | Deserializes the JSON body into a request model with `name`, `price` and `initialStock`. Use `Content-Type: application/json` when sending it. |
| `StockFlowDbContext db` | Resolves the registered database context through dependency injection. |

`CreateProductRequest` is an input model, also called a DTO or data transfer object. It describes what the client can submit. The endpoint checks the incoming fields so it can return a useful `400` response before saving. `Product` also enforces its rules when used in the console or another part of the application. This gives HTTP clients a clear response and keeps the rules with the model used by both programs. [Minimal API parameter binding](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/parameter-binding?view=aspnetcore-10.0)

## 4. Why we switched from a list to SQLite

The first API kept sample products in a shared list. That let us learn routing and status codes before setting up a database. The data lived in the server process, so a restart reset the list. We used the same `lock` for reading and writing the shared list. In particular, calculating the next ID and adding the product had to happen together. Otherwise two requests could both see `2` as the largest ID and both choose `3`.

SQLite stores products in `stockflow.db`, a database file within the API's content root in our local setup. The content root is the directory ASP.NET Core uses as the base for application files. The `Products` table has one row per product, with `Id` as its primary key. SQLite generates that key on insertion. Moving reads and writes to the database let us remove the shared list, the manual ID calculation and the process-local lock. Data survives a server restart as long as the application uses the same database file. The temporary `/db/products` route let us verify that the database returned `Keyboard` before switching all three product routes together. [EF Core with SQLite](https://learn.microsoft.com/en-us/ef/core/get-started/netcore/new-db-sqlite)

## 5. What EF Core does in this project

**Entity Framework Core** is the library that maps the `Product` model to rows in a database and translates the queries we write into database operations. The `Microsoft.EntityFrameworkCore.Sqlite` NuGet package supplies the SQLite provider. The `Microsoft.EntityFrameworkCore.Tools` package supplies the EF commands for Visual Studio's Package Manager Console. Both are pinned to `10.0.16` in the API project. [Installing EF Core](https://learn.microsoft.com/en-us/ef/core/get-started/overview/install)

| Type or method | Role in StockFlow |
| --- | --- |
| `StockFlowDbContext` and `DbContext` | [StockFlowDbContext](StockFlow.Infrastructure/StockFlowDbContext.cs) is our EF Core context. Its base class coordinates queries, change tracking and saving within one unit of work. |
| `DbContextOptions<StockFlowDbContext>` | Carries the context configuration. `UseSqlite` selects the provider and `Data Source` gives it the database file path. |
| `AddDbContext` | Registers the context as a scoped service. ASP.NET Core normally creates one context per HTTP request and disposes it when the request ends. The handler receives it as a parameter. |
| `DbSet<Product>` | Represents products in the EF model. We query it to read rows and call `Add` to register a new product for insertion. |
| `ModelBuilder` and `OnModelCreating` | Configure the EF model, including the initial `Keyboard` row with ID `1`, price `45.50` and stock `10` using `HasData`. |

The private parameterless constructor and private setters let EF Core rebuild a `Product` from a stored row while regular callers continue using the validating constructor. The generated schema stores `Price` as SQLite `TEXT`, and EF Core converts it back to a decimal when it reads the row. The HTTP response still contains a JSON number. [Context lifetime and configuration](https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/) · [Entity constructors](https://learn.microsoft.com/en-us/ef/core/modeling/constructors) · [SQLite provider limitations](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations)

- **Reads.** `ToListAsync()` runs the query for the collection. `FirstOrDefaultAsync(...)` uses the ID filter and gives us a product or `null`. `AsNoTracking()` skips tracking the loaded entities because these handlers only display them.
- **Writes.** A new `Product` starts with `Id = 0`, which tells EF Core to use the database-generated key. `db.Products.Add(product)` marks it for insertion. `SaveChangesAsync()` saves it and the generated ID becomes available on the product. We then use the real ID in the `201` response and its `Location` header. [Saving data with EF Core](https://learn.microsoft.com/en-us/ef/core/saving/)
- **Awaiting database calls.** The handler waits for the read or save to complete before choosing its response. The EF methods use the async API shape you will see with other database providers. With `Microsoft.Data.Sqlite`, database I/O itself runs synchronously. [SQLite async limitations](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async)

## 6. Migrations and initial data

A **schema** is the structure of the database, including its tables, columns and keys. A **migration** describes a change to that structure. The first migration's `Up` method uses `MigrationBuilder` to create `Products` and insert `Keyboard`. `Down` describes how to undo that migration by dropping the table. The generated `ModelSnapshot` records the model at the latest migration so EF Core can compare it against future changes. SQLite records applied migrations in `__EFMigrationsHistory`. [EF Core migrations overview](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/)

`Add-Migration InitialCreate` generates the migration files. `Update-Database` applies them. With the `dotnet-ef` tool installed, the corresponding CLI commands are `dotnet ef migrations add InitialCreate` and `dotnet ef database update`. We ran the installed EF tool directly after the Visual Studio console stopped following a successful build. The console showed a generic PowerShell error, so the exact cause of that original stop was unconfirmed. The migration is already applied to the local database. [Visual Studio EF Core command reference](https://learn.microsoft.com/en-us/ef/core/cli/powershell)

## 7. Try the full request flow

1. Run `StockFlow.Api` and open [StockFlow.http](StockFlow.Api/StockFlow.http) in Visual Studio. Click **Send Request** above `GET` to read the list. A browser address bar also works for this read. [Visual Studio HTTP files](https://learn.microsoft.com/en-us/aspnet/core/test/http-files)
2. Click **Send Request** above `POST` to submit the sample `Mouse`. In Postman Desktop, send the same method and URL and choose **Body → raw → JSON** for the payload. Every successful submission creates a separate row. [Sending JSON in Postman](https://learning.postman.com/docs/use/send-requests/create-requests/parameters/)
3. Expect `201 Created`. Read the new ID from the body or follow the `Location` header with `GET`. Restart the API and repeat that `GET` to see persistence in action.
4. Try a price of `0` and expect `400`. Request an ID that does not exist and expect `404`. The invalid submission should leave the product count unchanged.

At this stage of the guide, the application covers listing, finding and creating products. The next exercise is `Order` and `OrderItem`, where saving an order and changing stock must succeed or fail together. That is where database transactions enter the project.
