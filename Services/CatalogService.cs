using Inventario.Data;
using Microsoft.EntityFrameworkCore;

namespace Inventario.Services;

public enum CatalogKind
{
    Category,
    Location,
    Supplier
}

public sealed record CatalogRow(int Id, string Name);

public sealed class CatalogService(DbContextOptions<AppDbContext> options)
{
    public async Task<IReadOnlyList<CatalogRow>> GetAsync(CatalogKind kind)
    {
        await using var db = new AppDbContext(options);
        return kind switch
        {
            CatalogKind.Category => await db.Categories.AsNoTracking().OrderBy(item => item.Name).Select(item => new CatalogRow(item.Id, item.Name)).ToListAsync(),
            CatalogKind.Location => await db.Locations.AsNoTracking().OrderBy(item => item.Name).Select(item => new CatalogRow(item.Id, item.Name)).ToListAsync(),
            _ => await db.Suppliers.AsNoTracking().OrderBy(item => item.Name).Select(item => new CatalogRow(item.Id, item.Name)).ToListAsync()
        };
    }

    public async Task SaveAsync(CatalogKind kind, int? id, string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            throw new InvalidOperationException("El nombre no puede estar vacío.");

        await using var db = new AppDbContext(options);
        try
        {
            switch (kind)
            {
                case CatalogKind.Category:
                    await SaveEntryAsync(db.Categories, id, name);
                    break;
                case CatalogKind.Location:
                    await SaveEntryAsync(db.Locations, id, name);
                    break;
                case CatalogKind.Supplier:
                    await SaveEntryAsync(db.Suppliers, id, name);
                    break;
            }
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new InvalidOperationException("Ya existe un elemento con ese nombre.", exception);
        }
    }

    public async Task DeleteAsync(CatalogKind kind, int id)
    {
        await using var db = new AppDbContext(options);
        var inUse = kind switch
        {
            CatalogKind.Category => await db.Products.AnyAsync(item => item.CategoryId == id),
            CatalogKind.Location => await db.Products.AnyAsync(item => item.LocationId == id),
            _ => await db.Products.AnyAsync(item => item.SupplierId == id)
        };
        if (inUse)
            throw new InvalidOperationException("No se puede borrar: este valor está asignado a uno o más artículos.");

        switch (kind)
        {
            case CatalogKind.Category:
                db.Categories.Remove(await db.Categories.FindAsync(id) ?? throw new InvalidOperationException("No se encontró el elemento."));
                break;
            case CatalogKind.Location:
                db.Locations.Remove(await db.Locations.FindAsync(id) ?? throw new InvalidOperationException("No se encontró el elemento."));
                break;
            case CatalogKind.Supplier:
                db.Suppliers.Remove(await db.Suppliers.FindAsync(id) ?? throw new InvalidOperationException("No se encontró el elemento."));
                break;
        }
        await db.SaveChangesAsync();
    }

    private static async Task SaveEntryAsync<TEntity>(DbSet<TEntity> set, int? id, string name)
        where TEntity : CatalogEntity, new()
    {
        if (id is null)
            set.Add(new TEntity { Name = name });
        else
        {
            var entry = await set.FindAsync(id.Value)
                ?? throw new InvalidOperationException("No se encontró el elemento.");
            entry.Name = name;
        }
    }
}
