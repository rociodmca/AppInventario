using Microsoft.EntityFrameworkCore;

namespace Inventario.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<CloudAccount> CloudAccounts => Set<CloudAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureCatalog<Category>(modelBuilder, "Categories");
        ConfigureCatalog<Location>(modelBuilder, "Locations");
        ConfigureCatalog<Supplier>(modelBuilder, "Suppliers");

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasIndex(product => product.Reference).IsUnique();
            entity.Property(product => product.Name).HasMaxLength(200).IsRequired();
            entity.Property(product => product.Reference).HasMaxLength(100).IsRequired();
            entity.Property(product => product.CostPrice).HasPrecision(12, 2);
            entity.Property(product => product.SalePrice).HasPrecision(12, 2);
            entity.HasOne(product => product.Category).WithMany().HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(product => product.Location).WithMany().HasForeignKey(product => product.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(product => product.Supplier).WithMany().HasForeignKey(product => product.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.Property(movement => movement.Note).HasMaxLength(500);
            entity.HasOne(movement => movement.Product).WithMany(product => product.Movements)
                .HasForeignKey(movement => movement.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CloudAccount>(entity =>
        {
            entity.HasIndex(account => account.Email).IsUnique();
            entity.Property(account => account.Email).HasMaxLength(320).IsRequired();
            entity.Property(account => account.PasswordHash).IsRequired();
        });
    }

    private static void ConfigureCatalog<TEntity>(ModelBuilder modelBuilder, string table)
        where TEntity : CatalogEntity
    {
        modelBuilder.Entity<TEntity>(entity =>
        {
            entity.ToTable(table);
            entity.HasIndex(item => item.Name).IsUnique();
            entity.Property(item => item.Name).HasMaxLength(120).IsRequired();
        });
    }
}

public abstract class CatalogEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Category : CatalogEntity { }
public sealed class Location : CatalogEntity { }
public sealed class Supplier : CatalogEntity { }

public sealed class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Reference { get; set; } = "";
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public int? LocationId { get; set; }
    public Location? Location { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SalePrice { get; set; }
    public int MinimumStock { get; set; }
    public int CurrentStock { get; set; }
    public ICollection<StockMovement> Movements { get; set; } = new List<StockMovement>();
}

public sealed class StockMovement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public MovementType Type { get; set; }
    public int Quantity { get; set; }
    public DateTime Date { get; set; }
    public string? Note { get; set; }
}

public sealed class CloudAccount
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

public enum MovementType
{
    Entry,
    Exit,
    Adjustment
}
