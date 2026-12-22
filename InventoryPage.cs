using Inventario.Client;

namespace Inventario;

public sealed class InventoryPage : TabbedPage
{
    private readonly InventoryApiClient _api;

    public InventoryPage(InventoryApiClient api)
    {
        _api = api;
        Children.Add(new NavigationPage(new DashboardPage(api)) { Title = "Inicio" });
        Children.Add(new NavigationPage(new ArticlesPage(api)) { Title = "Artículos" });
        Children.Add(new NavigationPage(new CatalogsPage(api)) { Title = "Catálogos" });
        ToolbarItems.Add(new ToolbarItem("Cerrar sesión", null, async () => await LogoutAsync()));
    }

    private async Task LogoutAsync()
    {
        var confirmed = await DisplayAlertAsync("Cerrar sesión", "¿Quieres cerrar la sesión en este dispositivo?", "Cerrar sesión", "Cancelar");
        if (!confirmed)
            return;
        SecureStorage.Default.Remove("inventory.token");
        _api.SetAccessToken(null);
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window is not null)
            window.Page = new NavigationPage(new LoginPage(_api));
    }
}
