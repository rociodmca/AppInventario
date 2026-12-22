using System.Globalization;
using Inventario.Models;
using Inventario.Client;

namespace Inventario;

public sealed class ProductEditorPage : ContentPage
{
    private readonly InventoryApiClient _api;
    private readonly int? _productId;
    private readonly Entry _name = new() { Placeholder = "Nombre" };
    private readonly Entry _reference = new() { Placeholder = "Referencia" };
    private readonly Picker _category = new() { Title = "Categoría (opcional)" };
    private readonly Picker _location = new() { Title = "Ubicación (opcional)" };
    private readonly Picker _supplier = new() { Title = "Proveedor (opcional)" };
    private readonly Entry _cost = new() { Placeholder = "Precio de coste", Keyboard = Keyboard.Numeric };
    private readonly Entry _sale = new() { Placeholder = "Precio de venta", Keyboard = Keyboard.Numeric };
    private readonly Entry _minimum = new() { Placeholder = "Stock mínimo", Keyboard = Keyboard.Numeric };
    private readonly Label _currentStock = new();

    public ProductEditorPage(InventoryApiClient api, int? productId)
    {
        _api = api;
        _productId = productId;
        Title = productId.HasValue ? "Editar artículo" : "Nuevo artículo";
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 20,
                Spacing = 10,
                Children =
                {
                    _name, _reference, _category, _location, _supplier, _cost, _sale, _minimum,
                    new Label { Text = "El stock solo cambia al registrar movimientos.", TextColor = Colors.Gray },
                    _currentStock,
                    new Button { Text = "Guardar", Command = new Command(async () => await SaveAsync()) }
                }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await LoadOptionsAsync(_category, "categories", null);
            await LoadOptionsAsync(_location, "locations", null);
            await LoadOptionsAsync(_supplier, "suppliers", null);
            if (!_productId.HasValue)
            {
                _cost.Text = "0";
                _sale.Text = "0";
                _minimum.Text = "0";
                _currentStock.Text = "Stock actual: 0";
                return;
            }

            var product = await _api.GetProductAsync(_productId.Value);
            _name.Text = product.Name;
            _reference.Text = product.Reference;
            _category.SelectedItem = FindOption(_category, product.CategoryId);
            _location.SelectedItem = FindOption(_location, product.LocationId);
            _supplier.SelectedItem = FindOption(_supplier, product.SupplierId);
            _cost.Text = product.CostPrice.ToString(CultureInfo.CurrentCulture);
            _sale.Text = product.SalePrice.ToString(CultureInfo.CurrentCulture);
            _minimum.Text = product.MinimumStock.ToString(CultureInfo.CurrentCulture);
            _currentStock.Text = $"Stock actual: {product.CurrentStock}";
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Error", exception.Message, "Aceptar");
            await Navigation.PopAsync();
        }
    }

    private async Task LoadOptionsAsync(Picker picker, string kind, int? selectedId)
    {
        var options = new List<FilterOption> { new(null, "Sin asignar") };
        options.AddRange((await _api.GetCatalogAsync(kind)).Select(item => new FilterOption(item.Id, item.Name)));
        picker.ItemsSource = options;
        picker.SelectedItem = FindOption(picker, selectedId) ?? options[0];
    }

    private static FilterOption? FindOption(Picker picker, int? id) =>
        (picker.ItemsSource as IEnumerable<FilterOption>)?.FirstOrDefault(item => item.Id == id);

    private async Task SaveAsync()
    {
        if (!decimal.TryParse(_cost.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var cost) ||
            !decimal.TryParse(_sale.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var sale) ||
            !int.TryParse(_minimum.Text, out var minimum))
        {
            await DisplayAlertAsync("Datos no válidos", "Introduce precios válidos y un stock mínimo entero.", "Aceptar");
            return;
        }
        var product = new ProductEditModel(
            _productId ?? 0, _name.Text ?? "", _reference.Text ?? "",
            (_category.SelectedItem as FilterOption)?.Id,
            (_location.SelectedItem as FilterOption)?.Id,
            (_supplier.SelectedItem as FilterOption)?.Id,
            cost, sale, minimum, 0);

        try
        {
            if (_productId.HasValue)
                await _api.UpdateProductAsync(_productId.Value, product);
            else
                await _api.CreateProductAsync(product);
            await Navigation.PopAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("No se pudo guardar", exception.Message, "Aceptar");
        }
    }
}
