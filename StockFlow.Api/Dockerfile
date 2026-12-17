FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY StockFlow.Api/ StockFlow.Api/
COPY StockFlow.Application/ StockFlow.Application/
COPY StockFlow.Domain/ StockFlow.Domain/
COPY StockFlow.Infrastructure/ StockFlow.Infrastructure/
RUN dotnet publish StockFlow.Api/StockFlow.Api.csproj -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish/ ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "StockFlow.Api.dll"]
