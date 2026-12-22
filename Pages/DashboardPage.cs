using Inventario.Models;
using Inventario.Client;

namespace Inventario;

public sealed class DashboardPage : ContentPage
{
    private readonly InventoryApiClient _api;
    private readonly Label _articles = new() { FontSize = 24, FontAttributes = FontAttributes.Bold };
    private readonly Label _lowStock = new() { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Colors.DarkOrange };
    private readonly Label _value = new() { FontSize = 24, FontAttributes = FontAttributes.Bold };
    private readonly CollectionView _lowStockList = new();

    public DashboardPage(InventoryApiClient api)
    {
        _api = api;
        Title = "Inicio";
        _lowStockList.EmptyView = new Label { Text = "No hay artículos con stock bajo.", Padding = 12 };
        _lowStockList.ItemTemplate = new DataTemplate(() =>
        {
            var name = new Label { FontAttributes = FontAttributes.Bold };
            name.SetBinding(Label.TextProperty, nameof(LowStockRow.Name));
            var details = new Label { FontSize = 13, TextColor = Colors.Gray };
            details.SetBinding(Label.TextProperty, new Binding(nameof(LowStockRow.CurrentStock), stringFormat: "Stock {0}"));
            var minimum = new Label { FontSize = 13, TextColor = Colors.Gray };
            minimum.SetBinding(Label.TextProperty, new Binding(nameof(LowStockRow.MinimumStock), stringFormat: "Mínimo {0}"));
            return new VerticalStackLayout { Padding = new Thickness(12, 8), Children = { name, details, minimum } };
        });

        Content = new VerticalStackLayout
        {
            Padding = 18,
            Spacing = 12,
            Children =
            {
                new Label { Text = "Resumen", FontSize = 28, FontAttributes = FontAttributes.Bold },
                MetricCard("Artículos", _articles),
                MetricCard("Bajo mínimo", _lowStock),
                MetricCard("Valor a precio de coste", _value),
                new Label { Text = "Artículos con stock bajo", FontSize = 20, FontAttributes = FontAttributes.Bold, Margin = new Thickness(0, 8, 0, 0) },
                _lowStockList
            }
        };
        _lowStockList.VerticalOptions = LayoutOptions.Fill;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var summary = await _api.GetDashboardAsync();
            _articles.Text = summary.ProductCount.ToString();
            _lowStock.Text = summary.LowStockCount.ToString();
            _value.Text = summary.InventoryValue.ToString("C2");
            _lowStockList.ItemsSource = summary.LowStockProducts;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Error", exception.Message, "Aceptar");
        }
    }

    private static Border MetricCard(string title, Label value)
    {
        var card = new Border
        {
            Padding = 14,
            Stroke = Color.FromArgb("#D7E0E8"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            Content = new VerticalStackLayout
            {
                Spacing = 3,
                Children = { new Label { Text = title, FontSize = 14, TextColor = Colors.Gray }, value }
            }
        };
        return card;
    }
}
