# StockFlow backend architecture

Clean Architecture keeps business rules and use cases at the center. The outer projects supply the delivery and persistence details. Here, ASP.NET Core delivers the requests and EF Core implements storage against SQLite.

| Layer | Responsibility in StockFlow |
| --- | --- |
| **Domain** | [Product](StockFlow.Domain/Product.cs) and [Order](StockFlow.Domain/Order.cs) enforce valid stock and status transitions. The console exercise can call these rules directly. |
| **Application** | [OrderService](StockFlow.Application/OrderService.cs), [ProductService](StockFlow.Application/ProductService.cs) and [AccountService](StockFlow.Application/AccountService.cs) coordinate the use cases. This layer references Domain and defines the storage and password hashing interfaces used by those services. |
| **Infrastructure** | [SqliteStockFlowStore](StockFlow.Infrastructure/SqliteStockFlowStore.cs) implements storage with EF Core. [ServiceRegistration](StockFlow.Infrastructure/ServiceRegistration.cs) configures SQLite and password hashing. This layer also owns the [migrations](StockFlow.Infrastructure/Migrations) and the [expiry worker](StockFlow.Infrastructure/OrderExpiryWorker.cs). |
| **API** | Endpoints bind HTTP requests, apply authorization policies and translate use-case results into status codes and `ProblemDetails`. [Program.cs](StockFlow.Api/Program.cs) connects the layers through dependency injection. |

```mermaid
flowchart LR
    API --> Application
    API --> Infrastructure
    Infrastructure --> Application
    Application --> Domain
```

The arrows show compile-time references. `OrderService` calls [IStockFlowStore](StockFlow.Application/IStockFlowStore.cs). At runtime the API supplies `SqliteStockFlowStore` as that interface's implementation.

## Follow `POST /orders`

1. [OrderEndpoints](StockFlow.Api/OrderEndpoints.cs) requires the Customer policy, reads the customer ID from the token claims and passes the request to `OrderService`.
2. `OrderService` validates the request and starts a write transaction through `IStockFlowStore` before reading stock. The store returns the tracked products. `Product.ReserveStock` enforces the stock rules for each item.
3. If any line fails, the transaction is disposed without a commit. If all lines pass, the store saves the order and reservations and the use case commits. The expiry worker calls the same application service for reserve-release logic.
4. The use case returns an [Outcome](StockFlow.Application/Outcome.cs). The endpoint turns success into `201 Created` with a `Location` header. [ApiFailure](StockFlow.Api/ApiFailure.cs) maps a stock conflict to `409` with `ProblemDetails`.

The move keeps the existing SQLite file and migration IDs. When you need a new migration, run this command from `StockFlow.Api`. The target project holds the migration files and the startup project supplies configuration.

```powershell
dotnet ef migrations add YourMigrationName --project ../StockFlow.Infrastructure --startup-project .
```
