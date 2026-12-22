using Inventario.Data;
using Microsoft.EntityFrameworkCore;

namespace Inventario.Services;

public sealed class InventoryService(DbContextOptions<AppDbContext> options)
{
    public async Task<IReadOnlyList<ProductRow>> GetProductsAsync(
        string? search = null,
        int? categoryId = null,
        int? locationId = null,
        int? supplierId = null,
        bool lowStockOnly = false)
    {
        await using var db = new AppDbContext(options);
        var query = db.Products
            .Include(product => product.Category)
            .Include(product => product.Location)
            .Include(product => product.Supplier)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(product => product.Name.Contains(term) || product.Reference.Contains(term));
        }
        if (categoryId.HasValue)
            query = query.Where(product => product.CategoryId == categoryId);
        if (locationId.HasValue)
            query = query.Where(product => product.LocationId == locationId);
        if (supplierId.HasValue)
            query = query.Where(product => product.SupplierId == supplierId);
        if (lowStockOnly)
            query = query.Where(product => product.CurrentStock <= product.MinimumStock);

        return await query.OrderBy(product => product.Name)
            .Select(product => new ProductRow(
                product.Id, product.Name, product.Reference,
                product.Category == null ? "" : product.Category.Name,
                product.Location == null ? "" : product.Location.Name,
                product.Supplier == null ? "" : product.Supplier.Name,
                product.CostPrice, product.SalePrice, product.MinimumStock, product.CurrentStock))
            .ToListAsync();
    }

    public async Task<Product?> GetProductAsync(int id)
    {
        await using var db = new AppDbContext(options);
        return await db.Products.AsNoTracking().FirstOrDefaultAsync(product => product.Id == id);
    }

    public async Task SaveProductAsync(Product product)
    {
        ValidateProduct(product);
        await using var db = new AppDbContext(options);
        if (product.Id == 0)
            db.Products.Add(product);
        else
        {
            var existing = await db.Products.FindAsync(product.Id)
                ?? throw new InvalidOperationException("No se encontró el artículo.");
            existing.Name = product.Name.Trim();
            existing.Reference = product.Reference.Trim();
            existing.CategoryId = product.CategoryId;
            existing.LocationId = product.LocationId;
            existing.SupplierId = product.SupplierId;
            existing.CostPrice = product.CostPrice;
            existing.SalePrice = product.SalePrice;
            existing.MinimumStock = product.MinimumStock;
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new InvalidOperationException("La referencia ya está asignada a otro artículo.", exception);
        }
    }

    public async Task RecordEntryAsync(int productId, int quantity, string? note) =>
        await RecordMovementAsync(productId, MovementType.Entry, quantity, note);

    public async Task RecordExitAsync(int productId, int quantity, string? note) =>
        await RecordMovementAsync(productId, MovementType.Exit, quantity, note);

    public async Task RecordAdjustmentAsync(int productId, int countedStock, string? note)
    {
        if (countedStock < 0)
            throw new InvalidOperationException("La cantidad contada no puede ser negativa.");
        await using var db = new AppDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId)
            ?? throw new InvalidOperationException("No se encontró el artículo.");
        var difference = checked(countedStock - product.CurrentStock);
        product.CurrentStock = countedStock;
        db.StockMovements.Add(new StockMovement
        {
            ProductId = productId,
            Type = MovementType.Adjustment,
            Quantity = difference,
            Date = DateTime.Now,
            Note = CleanNote(note)
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<DashboardSummary> GetDashboardAsync()
    {
        await using var db = new AppDbContext(options);
        var products = db.Products.AsNoTracking();
        var count = await products.CountAsync();
        var low = await products.CountAsync(product => product.CurrentStock <= product.MinimumStock);
        var value = await products.SumAsync(product => (decimal?)(product.CurrentStock * product.CostPrice)) ?? 0m;
        var lowProducts = await products.Where(product => product.CurrentStock <= product.MinimumStock)
            .OrderBy(product => product.Name)
            .Select(product => new LowStockRow(product.Id, product.Name, product.Reference,
                product.CurrentStock, product.MinimumStock))
            .ToListAsync();
        return new DashboardSummary(count, low, value, lowProducts);
    }

    private async Task RecordMovementAsync(int productId, MovementType type, int quantity, string? note)
    {
        if (quantity <= 0)
            throw new InvalidOperationException("La cantidad debe ser mayor que cero.");

        await using var db = new AppDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId)
            ?? throw new InvalidOperationException("No se encontró el artículo.");
        if (type == MovementType.Exit && quantity > product.CurrentStock)
            throw new InvalidOperationException("La salida no puede dejar el stock por debajo de cero.");

        product.CurrentStock = type == MovementType.Entry
            ? checked(product.CurrentStock + quantity)
            : product.CurrentStock - quantity;
        db.StockMovements.Add(new StockMovement
        {
            ProductId = productId,
            Type = type,
            Quantity = quantity,
            Date = DateTime.Now,
            Note = CleanNote(note)
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static void ValidateProduct(Product product)
    {
        if (string.IsNullOrWhiteSpace(product.Name) || string.IsNullOrWhiteSpace(product.Reference))
            throw new InvalidOperationException("El nombre y la referencia son obligatorios.");
        if (product.CostPrice < 0 || product.SalePrice < 0 || product.MinimumStock < 0)
            throw new InvalidOperationException("Los precios y el stock mínimo no pueden ser negativos.");
    }

    private static string? CleanNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}

public sealed record ProductRow(
    int Id, string Name, string Reference, string Category, string Location, string Supplier,
    decimal CostPrice, decimal SalePrice, int MinimumStock, int CurrentStock)
{
    public bool IsLowStock => CurrentStock <= MinimumStock;
}

public sealed record LowStockRow(int Id, string Name, string Reference, int CurrentStock, int MinimumStock);
public sealed record DashboardSummary(int ProductCount, int LowStockCount, decimal InventoryValue, IReadOnlyList<LowStockRow> LowStockProducts);
