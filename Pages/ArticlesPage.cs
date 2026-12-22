using Inventario.Models;
using Inventario.Client;

namespace Inventario;

public sealed class ArticlesPage : ContentPage
{
    private readonly InventoryApiClient _api;
    private readonly SearchBar _search = new() { Placeholder = "Buscar nombre o referencia" };
    private readonly Picker _category = new() { Title = "Categoría" };
    private readonly Picker _location = new() { Title = "Ubicación" };
    private readonly Picker _supplier = new() { Title = "Proveedor" };
    private readonly Switch _lowStock = new();
    private readonly CollectionView _products = new() { SelectionMode = SelectionMode.Single };

    public ArticlesPage(InventoryApiClient api)
    {
        _api = api;
        Title = "Artículos";
        _products.EmptyView = new Label { Text = "No hay artículos. Crea el primero.", Padding = 16, HorizontalOptions = LayoutOptions.Center };
        _products.ItemTemplate = new DataTemplate(() =>
        {
            var title = new Label { FontAttributes = FontAttributes.Bold, FontSize = 17 };
            title.SetBinding(Label.TextProperty, nameof(ProductRow.Name));
            var reference = new Label { FontSize = 13, TextColor = Colors.Gray };
            reference.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.Reference), stringFormat: "Ref. {0}"));
            var stock = new Label { FontSize = 14 };
            stock.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.CurrentStock), stringFormat: "Stock: {0}"));
            var low = new Label { Text = "BAJO MÍNIMO", TextColor = Colors.DarkRed, FontSize = 12, FontAttributes = FontAttributes.Bold };
            low.SetBinding(IsVisibleProperty, nameof(ProductRow.IsLowStock));
            var cost = new Label { FontSize = 13, TextColor = Colors.Gray };
            cost.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.CostPrice), stringFormat: "Coste {0:C2}"));
            var sale = new Label { FontSize = 13, TextColor = Colors.Gray };
            sale.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.SalePrice), stringFormat: "Venta {0:C2}"));
            var category = new Label { FontSize = 13, TextColor = Colors.Gray };
            category.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.Category), stringFormat: "Categoría: {0}"));
            var location = new Label { FontSize = 13, TextColor = Colors.Gray };
            location.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.Location), stringFormat: "Ubicación: {0}"));
            var supplier = new Label { FontSize = 13, TextColor = Colors.Gray };
            supplier.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.Supplier), stringFormat: "Proveedor: {0}"));
            return new Border
            {
                Padding = 12,
                Margin = new Thickness(4, 3),
                Stroke = Color.FromArgb("#D7E0E8"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                Content = new VerticalStackLayout { Spacing = 3, Children = { title, reference, category, location, supplier, stock, cost, sale, low } }
            };
        });

        var filterGrid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        filterGrid.Add(_category, 0, 0);
        filterGrid.Add(_location, 1, 0);
        filterGrid.Add(_supplier, 0, 1);
        var lowFilter = new HorizontalStackLayout { Children = { new Label { Text = "Solo stock bajo", VerticalOptions = LayoutOptions.Center }, _lowStock } };
        filterGrid.Add(lowFilter, 1, 1);

        var actions = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 4
        };
        actions.Add(MakeButton("Nuevo", async () => await Navigation.PushAsync(new ProductEditorPage(_api, null))), 0, 0);
        actions.Add(MakeButton("Editar", async () => await EditSelectedAsync()), 1, 0);
        actions.Add(MakeButton("Movimiento", async () => await RecordMovementAsync()), 2, 0);

        var layout = new Grid
        {
            Padding = 12,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }
        };
        layout.Add(_search, 0, 0);
        layout.Add(filterGrid, 0, 1);
        layout.Add(actions, 0, 2);
        Grid.SetRowSpan(_products, 1);
        layout.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        layout.Add(_products, 0, 3);
        Content = layout;

        _search.TextChanged += async (_, _) => await RefreshProductsAsync();
        _category.SelectedIndexChanged += async (_, _) => await RefreshProductsAsync();
        _location.SelectedIndexChanged += async (_, _) => await RefreshProductsAsync();
        _supplier.SelectedIndexChanged += async (_, _) => await RefreshProductsAsync();
        _lowStock.Toggled += async (_, _) => await RefreshProductsAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await LoadFiltersAsync();
            await RefreshProductsAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Error", exception.Message, "Aceptar");
        }
    }

    private async Task LoadFiltersAsync()
    {
        await SetOptionsAsync(_category, "categories", "Todas las categorías");
        await SetOptionsAsync(_location, "locations", "Todas las ubicaciones");
        await SetOptionsAsync(_supplier, "suppliers", "Todos los proveedores");
    }

    private async Task SetOptionsAsync(Picker picker, string kind, string allLabel)
    {
        var items = new List<FilterOption> { new(null, allLabel) };
        items.AddRange((await _api.GetCatalogAsync(kind)).Select(item => new FilterOption(item.Id, item.Name)));
        picker.ItemsSource = items;
        picker.SelectedIndex = 0;
    }

    private async Task RefreshProductsAsync()
    {
        try
        {
            _products.ItemsSource = await _api.GetProductsAsync(
                _search.Text,
                (_category.SelectedItem as FilterOption)?.Id,
                (_location.SelectedItem as FilterOption)?.Id,
                (_supplier.SelectedItem as FilterOption)?.Id,
                _lowStock.IsToggled);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Error al cargar artículos", exception.Message, "Aceptar");
        }
    }

    private async Task EditSelectedAsync()
    {
        if (_products.SelectedItem is not ProductRow selected)
        {
            await DisplayAlertAsync("Artículos", "Selecciona un artículo primero.", "Aceptar");
            return;
        }
        await Navigation.PushAsync(new ProductEditorPage(_api, selected.Id));
    }

    private async Task RecordMovementAsync()
    {
        if (_products.SelectedItem is not ProductRow product)
        {
            await DisplayAlertAsync("Artículos", "Selecciona un artículo primero.", "Aceptar");
            return;
        }
        var kind = await DisplayActionSheetAsync("Tipo de movimiento", "Cancelar", null, "Entrada", "Salida", "Ajuste por conteo");
        if (kind is null or "Cancelar")
            return;

        var label = kind == "Ajuste por conteo" ? "Cantidad contada" : "Cantidad";
        var input = await DisplayPromptAsync(kind, label, "Continuar", "Cancelar", keyboard: Keyboard.Numeric);
        if (!int.TryParse(input, out var quantity))
        {
            if (input is not null)
                await DisplayAlertAsync("Cantidad no válida", "Introduce una cantidad entera.", "Aceptar");
            return;
        }
        var note = await DisplayPromptAsync(kind, "Nota (opcional)", "Guardar", "Cancelar");
        if (note is null)
            return;
        try
        {
            var type = kind switch { "Entrada" => "Entry", "Salida" => "Exit", _ => "Adjustment" };
            await _api.RecordMovementAsync(product.Id, type, quantity, note);
            await RefreshProductsAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("No se pudo registrar el movimiento", exception.Message, "Aceptar");
        }
    }

    private static Button MakeButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text, FontSize = 13, Padding = new Thickness(5, 10) };
        button.Clicked += async (_, _) => await action();
        return button;
    }
}
