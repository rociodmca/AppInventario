using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Inventario.Data;
using Inventario.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var databasePath = builder.Configuration["INVENTARIO_DB_PATH"]
    ?? Path.Combine(AppContext.BaseDirectory, "data", "inventario.db");
var signingKey = builder.Configuration["INVENTARIO_JWT_SIGNING_KEY"]
    ?? throw new InvalidOperationException("Configura INVENTARIO_JWT_SIGNING_KEY con al menos 32 caracteres.");
if (Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("INVENTARIO_JWT_SIGNING_KEY debe tener al menos 32 bytes.");

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
var issuer = builder.Configuration["INVENTARIO_JWT_ISSUER"] ?? "Inventario.Api";
var audience = builder.Configuration["INVENTARIO_JWT_AUDIENCE"] ?? "Inventario.App";
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddSingleton<IPasswordHasher<CloudAccount>, PasswordHasher<CloudAccount>>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();

    var email = builder.Configuration["INVENTARIO_ADMIN_EMAIL"]?.Trim().ToLowerInvariant();
    var password = builder.Configuration["INVENTARIO_ADMIN_PASSWORD"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
        throw new InvalidOperationException("Configura INVENTARIO_ADMIN_EMAIL y una INVENTARIO_ADMIN_PASSWORD de al menos 12 caracteres.");

    if (!await db.CloudAccounts.AnyAsync())
    {
        var account = new CloudAccount { Email = email };
        account.PasswordHash = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<CloudAccount>>()
            .HashPassword(account, password);
        db.CloudAccounts.Add(account);
        await db.SaveChangesAsync();
    }
}

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (InvalidOperationException exception)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
    catch (DbUpdateException exception)
    {
        app.Logger.LogWarning(exception, "Database operation was rejected.");
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { error = "El cambio entra en conflicto con los datos existentes." });
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Unhandled API error.");
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "Se produjo un error interno." });
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    AppDbContext db,
    IPasswordHasher<CloudAccount> hasher) =>
{
    var email = request.Email.Trim().ToLowerInvariant();
    var account = await db.CloudAccounts.SingleOrDefaultAsync(item => item.Email == email);
    if (account is null || hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    var expires = DateTime.UtcNow.AddHours(12);
    var token = new JwtSecurityToken(
        issuer,
        audience,
        [new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()), new Claim(ClaimTypes.Name, account.Email)],
        expires: expires,
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expires));
});

var api = app.MapGroup("/api").RequireAuthorization();

api.MapGet("/dashboard", async (InventoryService inventory) => Results.Ok(await inventory.GetDashboardAsync()));
api.MapGet("/products", async (
    InventoryService inventory,
    string? search,
    int? categoryId,
    int? locationId,
    int? supplierId,
    bool lowStockOnly = false) =>
    Results.Ok(await inventory.GetProductsAsync(search, categoryId, locationId, supplierId, lowStockOnly)));
api.MapGet("/products/{id:int}", async (int id, InventoryService inventory) =>
{
    var product = await inventory.GetProductAsync(id);
    return product is null
        ? Results.NotFound()
        : Results.Ok(new ProductEditResponse(
            product.Id, product.Name, product.Reference, product.CategoryId, product.LocationId,
            product.SupplierId, product.CostPrice, product.SalePrice, product.MinimumStock, product.CurrentStock));
});
api.MapPost("/products", async (ProductRequest request, InventoryService inventory) =>
{
    var product = request.ToProduct();
    await inventory.SaveProductAsync(product);
    return Results.Created($"/api/products/{product.Id}", new { product.Id });
});
api.MapPut("/products/{id:int}", async (int id, ProductRequest request, InventoryService inventory) =>
{
    var product = request.ToProduct();
    product.Id = id;
    await inventory.SaveProductAsync(product);
    return Results.NoContent();
});
api.MapPost("/products/{id:int}/movements", async (int id, MovementRequest request, InventoryService inventory) =>
{
    if (!Enum.TryParse<MovementType>(request.Type, true, out var type))
        throw new InvalidOperationException("El tipo de movimiento no es válido.");
    switch (type)
    {
        case MovementType.Entry:
            await inventory.RecordEntryAsync(id, request.Quantity, request.Note);
            break;
        case MovementType.Exit:
            await inventory.RecordExitAsync(id, request.Quantity, request.Note);
            break;
        case MovementType.Adjustment:
            await inventory.RecordAdjustmentAsync(id, request.Quantity, request.Note);
            break;
        default:
            throw new InvalidOperationException("El tipo de movimiento no es válido.");
    }
    return Results.NoContent();
});

api.MapGet("/catalogs/{kind}", async (string kind, CatalogService catalogs) =>
{
    if (!TryParseCatalogKind(kind, out var catalogKind))
        return Results.NotFound();
    return Results.Ok(await catalogs.GetAsync(catalogKind));
});
api.MapPost("/catalogs/{kind}", async (string kind, CatalogRequest request, CatalogService catalogs) =>
{
    if (!TryParseCatalogKind(kind, out var catalogKind))
        return Results.NotFound();
    await catalogs.SaveAsync(catalogKind, request.Id, request.Name);
    return Results.NoContent();
});
api.MapDelete("/catalogs/{kind}/{id:int}", async (string kind, int id, CatalogService catalogs) =>
{
    if (!TryParseCatalogKind(kind, out var catalogKind))
        return Results.NotFound();
    await catalogs.DeleteAsync(catalogKind, id);
    return Results.NoContent();
});

app.Run();

static bool TryParseCatalogKind(string value, out CatalogKind kind)
{
    kind = value.ToLowerInvariant() switch
    {
        "categories" => CatalogKind.Category,
        "locations" => CatalogKind.Location,
        "suppliers" => CatalogKind.Supplier,
        _ => (CatalogKind)(-1)
    };
    return Enum.IsDefined(kind);
}

sealed record LoginRequest(string Email, string Password);
sealed record LoginResponse(string AccessToken, DateTime ExpiresAt);
sealed record MovementRequest(string Type, int Quantity, string? Note);
sealed record CatalogRequest(int? Id, string Name);
sealed record ProductEditResponse(
    int Id, string Name, string Reference, int? CategoryId, int? LocationId, int? SupplierId,
    decimal CostPrice, decimal SalePrice, int MinimumStock, int CurrentStock);
sealed record ProductRequest(
    string Name, string Reference, int? CategoryId, int? LocationId, int? SupplierId,
    decimal CostPrice, decimal SalePrice, int MinimumStock)
{
    public Product ToProduct() => new()
    {
        Name = Name,
        Reference = Reference,
        CategoryId = CategoryId,
        LocationId = LocationId,
        SupplierId = SupplierId,
        CostPrice = CostPrice,
        SalePrice = SalePrice,
        MinimumStock = MinimumStock
    };
}

public partial class Program { }
