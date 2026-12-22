using System.IO;
using Inventario.Data;
using Inventario.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Inventario.Tests;

public sealed class InventoryServiceTests
{
    [Fact]
    public async Task Movements_update_stock_and_adjustment_stores_the_difference()
    {
        await using var database = await TestDatabase.CreateAsync();
        var product = await database.SaveNewProductAsync();

        await database.Inventory.RecordEntryAsync(product, 10, "Reposición");
        await database.Inventory.RecordExitAsync(product, 3, null);
        await database.Inventory.RecordAdjustmentAsync(product, 4, "Conteo");

        var savedProduct = await database.Inventory.GetProductAsync(product);
        Assert.Equal(4, savedProduct!.CurrentStock);

        await using var db = new AppDbContext(database.Options);
        var movements = await db.StockMovements.OrderBy(item => item.Id).ToListAsync();
        Assert.Collection(movements,
            entry => { Assert.Equal(MovementType.Entry, entry.Type); Assert.Equal(10, entry.Quantity); },
            exit => { Assert.Equal(MovementType.Exit, exit.Type); Assert.Equal(3, exit.Quantity); },
            adjustment => { Assert.Equal(MovementType.Adjustment, adjustment.Type); Assert.Equal(-3, adjustment.Quantity); });
    }

    [Fact]
    public async Task Exit_larger_than_stock_is_rejected_without_recording_a_movement()
    {
        await using var database = await TestDatabase.CreateAsync();
        var product = await database.SaveNewProductAsync();
        await database.Inventory.RecordEntryAsync(product, 2, null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.Inventory.RecordExitAsync(product, 3, null));

        Assert.Contains("por debajo de cero", exception.Message);
        Assert.Equal(2, (await database.Inventory.GetProductAsync(product))!.CurrentStock);
        await using var db = new AppDbContext(database.Options);
        Assert.Equal(1, await db.StockMovements.CountAsync());
    }

    [Fact]
    public async Task Dashboard_value_uses_current_stock_times_cost_price()
    {
        await using var database = await TestDatabase.CreateAsync();
        var product = await database.SaveNewProductAsync(cost: 2.75m);
        await database.Inventory.RecordEntryAsync(product, 4, null);

        var summary = await database.Inventory.GetDashboardAsync();

        Assert.Equal(1, summary.ProductCount);
        Assert.Equal(11m, summary.InventoryValue);
    }
}

internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _path;
    public DbContextOptions<AppDbContext> Options { get; }
    public InventoryService Inventory { get; }

    private TestDatabase(string path)
    {
        _path = path;
        Options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path}").Options;
        Inventory = new InventoryService(Options);
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"inventario-tests-{Guid.NewGuid():N}.db");
        var database = new TestDatabase(path);
        await using var db = new AppDbContext(database.Options);
        await db.Database.EnsureCreatedAsync();
        return database;
    }

    public async Task<int> SaveNewProductAsync(decimal cost = 1m)
    {
        await Inventory.SaveProductAsync(new Product
        {
            Name = "Producto de prueba",
            Reference = Guid.NewGuid().ToString("N"),
            CostPrice = cost,
            SalePrice = cost + 1,
            MinimumStock = 1
        });
        await using var db = new AppDbContext(Options);
        return await db.Products.Select(item => item.Id).SingleAsync();
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_path))
            File.Delete(_path);
        return ValueTask.CompletedTask;
    }
}
