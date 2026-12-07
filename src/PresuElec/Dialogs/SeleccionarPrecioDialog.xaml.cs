using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Dialogs;

public partial class SeleccionarPrecioDialog : Window
{
    private readonly ObservableCollection<PrecioItem> _items = new();
    private readonly ICollectionView _view;

    public PrecioItem? Seleccionado { get; private set; }
    public decimal Cantidad { get; private set; } = 1;

    public SeleccionarPrecioDialog(string tipo)
    {
        InitializeComponent();
        Title = "Agregar " + TiposPrecio.Etiqueta(tipo).ToLowerInvariant();
        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        Grid.ItemsSource = _view;

        foreach (var p in Repo.GetPrecios(tipo))
            _items.Add(p);
        LblInfo.Text = $"{_items.Count} insumos disponibles";
    }

    private bool Filtro(object obj)
    {
        if (obj is not PrecioItem p) return false;
        var t = TxtBuscar.Text?.Trim() ?? "";
        if (t.Length == 0) return true;
        return p.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase)
               || p.Codigo.Contains(t, StringComparison.OrdinalIgnoreCase)
               || p.Categoria.Contains(t, StringComparison.OrdinalIgnoreCase);
    }

    private void Filtro_Changed(object sender, TextChangedEventArgs e) => _view.Refresh();

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => Seleccionado = Grid.SelectedItem as PrecioItem;

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is PrecioItem)
            Aceptar_Click(sender, e);
    }

    private void Aceptar_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not PrecioItem p)
        {
            MessageBox.Show("Selecciona un insumo de la lista.", "Agregar insumo",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!decimal.TryParse(TxtCantidad.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out var cant) || cant <= 0)
            cant = 1;

        Seleccionado = p;
        Cantidad = cant;
        DialogResult = true;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
