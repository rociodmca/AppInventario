using Inventario.Client;

namespace Inventario;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>();

        builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
        builder.Services.AddSingleton<InventoryApiClient>();
        builder.Services.AddTransient<LoginPage>();
        return builder.Build();
    }
}
