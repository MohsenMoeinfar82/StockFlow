using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal sealed class StockFlowApiFactory : WebApplicationFactory<Program>
{
    public const string WarehouseUsername = "qa-warehouse";
    public const string TestPassword = "Test-only-password-123!";
    public TestClock Clock { get; } = new();
    public string EnvironmentName { get; set; } = "Testing";
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromSeconds(30);

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("stockflow-tests-");
    private string DatabasePath => Path.Combine(_directory.FullName, "test.db");
    private string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = DatabasePath,
        ForeignKeys = true
    }.ConnectionString;

    public async Task InitializeDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlite(ConnectionString).Options;
        await using var db = new StockFlowDbContext(options);
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddSingleton<TimeProvider>(Clock);
        });
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["StockFlow:DatabasePath"] = DatabasePath,
                ["StockFlow:Warehouse:Username"] = WarehouseUsername,
                ["StockFlow:Warehouse:Password"] = TestPassword,
                ["StockFlow:OrderExpiry:SweepInterval"] = SweepInterval.ToString("c")
            }));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        using var connection = new SqliteConnection(ConnectionString);
        SqliteConnection.ClearPool(connection);
        foreach (FileInfo file in _directory.GetFiles())
        {
            file.Delete();
        }

        _directory.Delete();
    }
}

internal sealed class TestClock : TimeProvider
{
    private long _utcTicks = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc).Ticks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

    public void Advance(TimeSpan amount) => Interlocked.Add(ref _utcTicks, amount.Ticks);
}
