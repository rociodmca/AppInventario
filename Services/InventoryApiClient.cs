using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Inventario.Models;

namespace Inventario.Client;

public sealed class InventoryApiClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string? _accessToken;

    public void SetServer(string serverUrl)
    {
        if (!Uri.TryCreate(serverUrl.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(uri.Host))
            throw new InvalidOperationException("Introduce la dirección segura del servicio, empezando por https://.");
        httpClient.BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public void SetAccessToken(string? accessToken) => _accessToken = accessToken;

    public async Task<LoginResponse> LoginAsync(string email, string password) =>
        await SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", new { email, password }, authorized: false);

    public Task<DashboardSummary> GetDashboardAsync() => GetAsync<DashboardSummary>("api/dashboard");

    public async Task<IReadOnlyList<ProductRow>> GetProductsAsync(
        string? search = null, int? categoryId = null, int? locationId = null, int? supplierId = null, bool lowStockOnly = false)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        if (categoryId.HasValue)
            query.Add("categoryId=" + categoryId.Value);
        if (locationId.HasValue)
            query.Add("locationId=" + locationId.Value);
        if (supplierId.HasValue)
            query.Add("supplierId=" + supplierId.Value);
        if (lowStockOnly)
            query.Add("lowStockOnly=true");
        var suffix = query.Count == 0 ? "" : "?" + string.Join("&", query);
        return await GetAsync<List<ProductRow>>("api/products" + suffix);
    }

    public Task<ProductEditModel> GetProductAsync(int id) => GetAsync<ProductEditModel>($"api/products/{id}");

    public Task CreateProductAsync(ProductEditModel product) =>
        SendNoContentAsync(HttpMethod.Post, "api/products", product);

    public Task UpdateProductAsync(int id, ProductEditModel product) =>
        SendNoContentAsync(HttpMethod.Put, $"api/products/{id}", product);

    public Task RecordMovementAsync(int id, string type, int quantity, string? note) =>
        SendNoContentAsync(HttpMethod.Post, $"api/products/{id}/movements", new { type, quantity, note });

    public async Task<IReadOnlyList<CatalogRow>> GetCatalogAsync(string kind) =>
        await GetAsync<List<CatalogRow>>($"api/catalogs/{kind}");

    public Task SaveCatalogAsync(string kind, int? id, string name) =>
        SendNoContentAsync(HttpMethod.Post, $"api/catalogs/{kind}", new { id, name });

    public Task DeleteCatalogAsync(string kind, int id) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/catalogs/{kind}/{id}");

    private async Task<T> GetAsync<T>(string path) =>
        await SendAsync<T>(HttpMethod.Get, path);

    private async Task SendNoContentAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = CreateRequest(method, path, body, authorized: true);
        using var response = await httpClient.SendAsync(request);
        await EnsureSuccessAsync(response);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null, bool authorized = true)
    {
        using var request = CreateRequest(method, path, body, authorized);
        using var response = await httpClient.SendAsync(request);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
            ?? throw new InvalidOperationException("El servicio devolvió una respuesta vacía.");
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, object? body, bool authorized)
    {
        if (httpClient.BaseAddress is null)
            throw new InvalidOperationException("Configura la dirección del servicio antes de iniciar sesión.");
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);
        if (authorized)
        {
            if (string.IsNullOrWhiteSpace(_accessToken))
                throw new InvalidOperationException("La sesión ha caducado. Inicia sesión de nuevo.");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var content = await response.Content.ReadAsStringAsync();
        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Correo o contraseña incorrectos, o la sesión ha caducado.",
            HttpStatusCode.NotFound => "No se encontró el elemento solicitado.",
            HttpStatusCode.Conflict => "El cambio entra en conflicto con los datos existentes.",
            _ => TryGetErrorMessage(content) ?? $"El servicio respondió con el estado {(int)response.StatusCode}."
        };
        throw new InvalidOperationException(message);
    }

    private static string? TryGetErrorMessage(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            return document.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
