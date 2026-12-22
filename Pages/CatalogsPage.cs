using Inventario.Models;
using Inventario.Client;

namespace Inventario;

public sealed class CatalogsPage : ContentPage
{
    private readonly InventoryApiClient _api;
    private readonly Picker _kind = new() { Title = "Tipo de catálogo" };
    private readonly CollectionView _items = new() { SelectionMode = SelectionMode.Single };
    private static readonly (string Key, string Label)[] Kinds =
    [
        ("categories", "Categorías"),
        ("locations", "Ubicaciones"),
        ("suppliers", "Proveedores")
    ];

    public CatalogsPage(InventoryApiClient api)
    {
        _api = api;
        Title = "Catálogos";
        _kind.ItemsSource = Kinds.Select(kind => kind.Label).ToList();
        _kind.SelectedIndex = 0;
        _items.ItemTemplate = new DataTemplate(() =>
        {
            var label = new Label { Padding = 12, FontSize = 16 };
            label.SetBinding(Label.TextProperty, nameof(CatalogRow.Name));
            return new Border
            {
                Margin = new Thickness(4, 2),
                Stroke = Color.FromArgb("#D7E0E8"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                Content = label
            };
        });
        var actions = new HorizontalStackLayout
        {
            Children =
            {
                MakeButton("Añadir", AddAsync),
                MakeButton("Renombrar", RenameAsync),
                MakeButton("Borrar", DeleteAsync)
            }
        };
        Content = new VerticalStackLayout
        {
            Padding = 12,
            Children =
            {
                _kind,
                new Label { Text = "No se puede borrar un valor asignado a artículos.", TextColor = Colors.Gray, Margin = new Thickness(4) },
                actions,
                _items
            }
        };
        _items.VerticalOptions = LayoutOptions.Fill;
        _kind.SelectedIndexChanged += async (_, _) => await RefreshAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshAsync();
    }

    private string SelectedKind => Kinds[Math.Max(_kind.SelectedIndex, 0)].Key;

    private async Task RefreshAsync()
    {
        try
        {
            _items.ItemsSource = await _api.GetCatalogAsync(SelectedKind);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Error", exception.Message, "Aceptar");
        }
    }

    private async Task AddAsync() => await SaveAsync(null);

    private async Task RenameAsync()
    {
        if (_items.SelectedItem is not CatalogRow selected)
        {
            await DisplayAlertAsync("Catálogos", "Selecciona un elemento para renombrar.", "Aceptar");
            return;
        }
        await SaveAsync(selected);
    }

    private async Task DeleteAsync()
    {
        if (_items.SelectedItem is not CatalogRow selected)
        {
            await DisplayAlertAsync("Catálogos", "Selecciona un elemento para borrar.", "Aceptar");
            return;
        }
        if (!await DisplayAlertAsync("Borrar catálogo", $"¿Borrar «{selected.Name}»?", "Borrar", "Cancelar"))
            return;
        try
        {
            await _api.DeleteCatalogAsync(SelectedKind, selected.Id);
            await RefreshAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("No se pudo borrar", exception.Message, "Aceptar");
        }
    }

    private async Task SaveAsync(CatalogRow? selected)
    {
        var name = await DisplayPromptAsync(selected is null ? "Añadir elemento" : "Renombrar elemento", "Nombre", initialValue: selected?.Name);
        if (name is null)
            return;
        try
        {
            await _api.SaveCatalogAsync(SelectedKind, selected?.Id, name);
            await RefreshAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("No se pudo guardar", exception.Message, "Aceptar");
        }
    }

    private static Button MakeButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text, FontSize = 13, Padding = new Thickness(8, 10) };
        button.Clicked += async (_, _) => await action();
        return button;
    }
}
