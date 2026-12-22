namespace Inventario.Models;

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt);
public sealed record ProductRow(
    int Id, string Name, string Reference, string Category, string Location, string Supplier,
    decimal CostPrice, decimal SalePrice, int MinimumStock, int CurrentStock)
{
    public bool IsLowStock => CurrentStock <= MinimumStock;
}
public sealed record ProductEditModel(
    int Id, string Name, string Reference, int? CategoryId, int? LocationId, int? SupplierId,
    decimal CostPrice, decimal SalePrice, int MinimumStock, int CurrentStock);
public sealed record DashboardSummary(int ProductCount, int LowStockCount, decimal InventoryValue, IReadOnlyList<LowStockRow> LowStockProducts);
public sealed record LowStockRow(int Id, string Name, string Reference, int CurrentStock, int MinimumStock);
public sealed record CatalogRow(int Id, string Name);
public sealed record FilterOption(int? Id, string Name)
{
    public override string ToString() => Name;
}
