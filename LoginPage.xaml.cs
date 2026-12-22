using Inventario.Client;

namespace Inventario;

public partial class LoginPage : ContentPage
{
    private const string ServerKey = "inventory.server";
    private const string TokenKey = "inventory.token";
    private readonly InventoryApiClient _api;
    private bool _restoredSession;

    public LoginPage(InventoryApiClient api)
    {
        InitializeComponent();
        _api = api;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_restoredSession)
            return;
        _restoredSession = true;

        try
        {
            ServerEntry.Text = await SecureStorage.Default.GetAsync(ServerKey);
            var token = await SecureStorage.Default.GetAsync(TokenKey);
            if (string.IsNullOrWhiteSpace(ServerEntry.Text) || string.IsNullOrWhiteSpace(token))
                return;
            _api.SetServer(ServerEntry.Text);
            _api.SetAccessToken(token);
            await _api.GetDashboardAsync();
            OpenInventory();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            _api.SetAccessToken(null);
            SecureStorage.Default.Remove(TokenKey);
            if (exception is not InvalidOperationException)
                await DisplayAlertAsync("Sin conexión", "No se pudo validar la sesión. Comprueba la conexión e inicia sesión de nuevo.", "Aceptar");
        }
    }

    private async void LoginButton_Clicked(object? sender, EventArgs e)
    {
        LoginButton.IsEnabled = false;
        BusyIndicator.IsVisible = true;
        BusyIndicator.IsRunning = true;
        try
        {
            _api.SetServer(ServerEntry.Text ?? "");
            var response = await _api.LoginAsync(EmailEntry.Text ?? "", PasswordEntry.Text ?? "");
            _api.SetAccessToken(response.AccessToken);
            await SecureStorage.Default.SetAsync(ServerKey, ServerEntry.Text!.Trim());
            await SecureStorage.Default.SetAsync(TokenKey, response.AccessToken);
            OpenInventory();
        }
        catch (Exception exception)
        {
            _api.SetAccessToken(null);
            await DisplayAlertAsync("No se pudo iniciar sesión", exception.Message, "Aceptar");
        }
        finally
        {
            BusyIndicator.IsRunning = false;
            BusyIndicator.IsVisible = false;
            LoginButton.IsEnabled = true;
        }
    }

    private void OpenInventory()
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window is not null)
            window.Page = new InventoryPage(_api);
    }
}
