# StockFlow

StockFlow is a .NET 10 inventory and ordering API built with ASP.NET Core Minimal APIs, EF Core and SQLite. A customer can reserve stock by placing an order. Warehouse staff can manage products and stock, and confirm orders. Cancelling a pending order releases its reservations.

The main scenario is a multi-item order with limited inventory. If a single line cannot be reserved, the whole request fails and inventory stays as it was. If two people request the last unit, just one order gets it.

## Backend architecture

StockFlow follows Clean Architecture with four projects. The [architecture walkthrough](ARCHITECTURE.md) traces an order across those projects and shows where the transaction, authorization and HTTP response are handled.

## Run with Docker Compose

Start Docker Desktop in Linux container mode. Run the following PowerShell commands from the repository root, next to [StockFlow.slnx](StockFlow.slnx). The Dockerfiles supply .NET, Node.js and Nginx inside the containers.

### First setup on a machine

Create the named volume, build the SDK stage for migrations and apply the migrations in a temporary container. [Compose](compose.yaml) uses `stockflow-data` as an external volume, so it must exist before starting the services.

```powershell
docker volume create stockflow-data
docker build --target build -t stockflow-api-migrations:local -f StockFlow.Api/Dockerfile .
docker run --rm --mount type=volume,source=stockflow-data,target=/data -e StockFlow__DatabasePath=/data/stockflow.db stockflow-api-migrations:local sh -c 'dotnet tool install dotnet-ef --tool-path /tmp/ef --version 10.0.16 && /tmp/ef/dotnet-ef database update --project /src/StockFlow.Infrastructure --startup-project /src/StockFlow.Api'
```

Wait for `Done.` before starting the services. The initial migration adds a `Keyboard` with ID `1` on a fresh database.

### Start and verify the app

```powershell
docker compose up --build -d
docker compose ps
```

Open [StockFlow](http://localhost:18081/) and check that `Keyboard` appears in the catalog. [The product API](http://localhost:18081/api/products) returns the same product as JSON. Nginx serves React on port `18081` on the host and forwards `/api/` requests to the `api` service on port `8080` inside the Compose network.

### Create a warehouse account

Customer accounts can sign up from the app. To create a warehouse account, run these commands in the same PowerShell window. Use a fresh username and a password of at least 12 characters. The password prompt hides input and Compose reads the values from the terminal environment.

```powershell
$env:StockFlow__Warehouse__Username = Read-Host 'Warehouse username'
$env:StockFlow__Warehouse__Password = [System.Net.NetworkCredential]::new('', (Read-Host 'Warehouse password' -AsSecureString)).Password
docker compose up -d --force-recreate api web
```

The API creates the configured warehouse account on startup and saves it in SQLite. Sign in through the web app with the credentials you entered. For later starts, the stored account is available for sign-in. Keep the password out of tracked files.

### Restart, update and troubleshoot

| Task | Command |
| --- | --- |
| Start the existing stack | `docker compose up -d` |
| Rebuild after a code change | `docker compose up --build -d` |
| Check service status | `docker compose ps` |
| Follow API and web logs | `docker compose logs -f api web` |
| Validate Compose configuration | `docker compose config -q` |
| Stop and remove the app containers | `docker compose down` |

When a code change adds a migration, run `docker compose down`, rerun the migration image build and migration command above, and then run `docker compose up --build -d`. The external `stockflow-data` volume is kept by `docker compose down`. If logs show `no such table`, check that migrations completed on that volume. [External volumes in Compose](https://docs.docker.com/reference/compose-file/volumes/#external)

To check persistence, place an order and note its ID. Run `docker compose up -d --force-recreate api web`, sign in again and open the same order. SQLite retains the order on `stockflow-data` when the containers are replaced.

## React web app with Vite

[StockFlow.Web](StockFlow.Web) is the browser interface for this API. Guests can browse the live catalog. Customers can sign up, place multi-item orders, view their orders and cancel pending ones. Warehouse staff can create products, adjust stock and confirm or cancel orders.

Start the API with Visual Studio or `dotnet run --project StockFlow.Api`. Then open a second terminal in the folder containing `StockFlow.slnx` and run the following commands with Node.js 24 installed.

```powershell
cd StockFlow.Web
npm ci
npm run dev
```

Open [StockFlow in your browser](http://localhost:5173). Sign up in the app for customer access. For warehouse access, sign in with the account provisioned through User Secrets below.

React sends requests to `/api` on the same origin. Vite forwards those requests to `http://localhost:5183` in development. To use a different backend port, set `STOCKFLOW_API_URL` before starting Vite. `npm run build` creates the browser bundle in `dist`. A deployment should serve that bundle and forward `/api` requests on the same origin to the ASP.NET Core API with the prefix removed. [Vite proxy configuration](https://vite.dev/config/server-options#server-proxy)

## Run locally

Requirements are the .NET 10 SDK and the EF Core CLI tool. Visual Studio 2026 can open [StockFlow.slnx](StockFlow.slnx), run the API and execute tests in Test Explorer.

From the folder containing `StockFlow.slnx`, install the EF CLI if needed and apply the migrations.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
cd StockFlow.Api
dotnet ef database update --project ../StockFlow.Infrastructure --startup-project .
```

The first migration adds a `Keyboard` with ID `1` and ten units. The database is `StockFlow.Api/stockflow.db` for the default local profile. Migrations preserve existing product and order data. Orders created before accounts were added remain visible to warehouse staff.

To provision warehouse access, open **Manage User Secrets** for `StockFlow.Api` in Visual Studio and enter your own local credentials in this shape.

```json
{
  "StockFlow:Warehouse:Username": "warehouse",
  "StockFlow:Warehouse:Password": "replace-with-your-local-password"
}
```

For a terminal session, the equivalent configuration keys are `StockFlow__Warehouse__Username` and `StockFlow__Warehouse__Password`. The app creates the configured warehouse account on startup after the database has been migrated. Use a fresh username and a password of at least 12 characters. Public registration creates customer accounts. Subsequent startups keep the warehouse account's existing password.

From the folder containing `StockFlow.slnx`, start the API.

```powershell
dotnet run --project StockFlow.Api
```

The local address is `http://localhost:5183`. This profile uses loopback HTTP for development. Use HTTPS when sending credentials or bearer tokens outside local development.

## Authenticate and send a request

In Visual Studio, open [StockFlow.http](StockFlow.Api/StockFlow.http) and select the `local` environment. Run the customer registration request, then the named `customerLogin` and `warehouseLogin` requests. The warehouse request reads its credentials from User Secrets. The protected requests use the access token from the matching login response. [Visual Studio request variables and User Secrets](https://learn.microsoft.com/en-us/aspnet/core/test/http-files?view=aspnetcore-10.0#request-variables)

In Postman, copy the methods, URLs and JSON bodies from the request file. Paste the `accessToken` from the appropriate login into the request's **Bearer Token** field. Use demo credentials and keep private values out of source control.

The API uses ASP.NET Core's built-in bearer token handler and Identity's password hasher. Access tokens carry the account ID and role. Call `/auth/login` again when the access token expires. StockFlow exposes login and registration for this API and uses a separate ownership check for customer order access. [ASP.NET Core bearer tokens](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0#use-token-based-authentication)

| Request | Access |
| --- | --- |
| `GET /`, `GET /products`, `GET /products/{id}` | Public |
| `POST /auth/register`, `POST /auth/login` | Public, with request rate limiting |
| `GET /auth/me` | Signed-in customer or warehouse staff |
| `POST /products`, `POST /products/{id}/stock` | Warehouse staff |
| `POST /orders` | Customer |
| `GET /orders`, `GET /orders/{id}`, `POST /orders/{id}/cancel` | Customer for their own orders, or warehouse staff |
| `POST /orders/{id}/confirm` | Warehouse staff |

Missing or invalid credentials produce `401`. A signed-in user without the required role receives `403`. Accessing another customer's order by ID returns `404`, the same response as a missing order. Stock adjustments use a signed `delta` and reject adjustments that would remove units reserved for pending orders.

## Show the inventory guarantees

1. As warehouse staff, create a second product with `initialStock` set to `1`. Note its ID and use `GET /products` to check the stock of both products.
2. As a customer, submit an order for one `Keyboard` and two units of the limited product. Expect `409 Conflict`. Both products should have the same counts as before and the customer's order list should have no new order.
3. Submit an order with enough stock. For a pending order, the physical count stays the same and the reserved count increases. Cancel the order to release the units, or confirm it as warehouse staff to consume the reserved units. Use separate pending orders to demo both outcomes.
4. Run the tests to demonstrate the last-unit race. Two signed-in customers make concurrent requests for one available unit. One gets `201 Created` and the other gets `409 Conflict`. Exactly one order exists for the unit.

The write transaction begins before the stock check. The order and its reservations commit together. The same transaction pattern keeps warehouse adjustments and order transitions consistent with reservations. See [the order use cases](StockFlow.Application/OrderService.cs) and [product stock operations](StockFlow.Domain/Product.cs).

## Reservation expiry

New orders return `expiresAtUtc` and have a 15-minute reservation by default. The [background worker](StockFlow.Infrastructure/OrderExpiryWorker.cs) checks for due orders at startup and every 30 seconds. It marks them `Expired` and releases their reservations in one transaction. A confirmation at or after the deadline returns `409`, even if the worker has yet to reach the order. The deadline is set when the order is submitted, so configuration changes apply to future orders. Existing orders without a deadline remain available for manual confirmation or cancellation.

For a quick local demo, set these configuration values before starting the API and submit a new order. Wait for the order to become `Expired` and check `GET /products` to see the released units.

```powershell
$env:StockFlow__OrderExpiry__ReservationDuration = '00:00:10'
$env:StockFlow__OrderExpiry__SweepInterval = '00:00:02'
dotnet run --project StockFlow.Api
```

## Run the tests

Stop a running local API before building in Visual Studio so the build can replace its output files.

```powershell
dotnet test StockFlow.slnx
```

[StockFlow.Api.Tests](StockFlow.Api.Tests/OrderApiTests.cs) sends HTTP requests through the real application and uses isolated SQLite databases. It checks confirmation, cancellation, all-or-nothing reservation, concurrent ordering, role checks and customer ownership. Expiry tests advance a controllable clock and check both the background worker and confirmation at the deadline. A [migration test](StockFlow.Api.Tests/AccountMigrationTests.cs) also verifies that the schema upgrade preserves existing order items and reservations.

The [learning guide](LEARNING-GUIDE.md) covers the earlier console, HTTP and EF Core exercises.

## OpenAPI and error responses

Run the API with the local `Development` profile and open [the OpenAPI document](http://localhost:5183/openapi/v1.json). You can import the URL into Postman. The document groups routes by feature and describes their inputs, response schemas and Bearer requirements. `AddOpenApi` enables document generation, `MapOpenApi` exposes it in Development, and `Produces` and `ProducesProblem` describe the responses of each handler. [OpenAPI document generation](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0)

[ApiDocumentation](StockFlow.Api/ApiDocumentation.cs) defines the Bearer scheme in the document and reads authorization metadata to mark protected operations. The authorization middleware enforces the policies at runtime. The access token comes from `POST /auth/login`.

Errors use `application/problem+json`. For example, an order larger than the available stock can return these fields in addition to its HTTP status `409`.

```json
{
  "title": "Conflict",
  "status": 409,
  "detail": "Product 1 only has 10 units available.",
  "instance": "/orders"
}
```

- **Expected failures.** A handler calls `Results.Problem` with its status and `detail`, such as when it rejects an empty order. Clients that previously read the `error` field can read `detail` for these business errors.
- **Empty error responses.** `UseStatusCodePages` fills in a problem response for status codes produced without a body, including a missing route or a failed authorization check. The response can omit `detail` when there is no client-facing explanation.
- **Unexpected exceptions.** `UseExceptionHandler` returns a generic problem response. Internal exception messages stay out of the response, and the HTTP status from a `BadHttpRequestException` is preserved.
- **Shared fields.** `AddProblemDetails` configures the response writer and adds the request path as `instance`. `type` identifies the problem category, and `traceId` can help correlate a response with server diagnostics. [ASP.NET Core error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0)

See [ApiContractTests](StockFlow.Api.Tests/ApiContractTests.cs) for requests that verify the document, authorization errors, malformed JSON, business errors and the generic `500` response.
