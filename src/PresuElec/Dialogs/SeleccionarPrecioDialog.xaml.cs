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
    private bool _cargando;

    public PrecioItem? Seleccionado { get; private set; }
    public decimal Cantidad { get; private set; } = 1;

    /// <param name="tipo">Tipo inicial: material, mano_obra o equipo.</param>
    /// <param name="permitirCambiarTipo">
    /// Si es verdadero, el diálogo muestra un selector para alternar entre los
    /// tres catálogos (uso desde Presupuestos). Si es falso se mantiene el
    /// comportamiento del editor de APUs, con el tipo fijo.
    /// </param>
    public SeleccionarPrecioDialog(string tipo, bool permitirCambiarTipo = false)
    {
        InitializeComponent();

        Title = permitirCambiarTipo
            ? "Agregar insumo al presupuesto"
            : "Agregar " + TiposPrecio.Etiqueta(tipo).ToLowerInvariant();

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        Grid.ItemsSource = _view;

        if (permitirCambiarTipo)
        {
            PanelTipo.Visibility = Visibility.Visible;
            LblCantidad.Text = "Cantidad";
            LblAyuda.Text = "La cantidad se puede ajustar luego en la tabla de partidas.";

            _cargando = true;
            CmbTipo.SelectedItem = CmbTipo.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => (string?)i.Tag == tipo) ?? CmbTipo.Items[0];
            _cargando = false;
        }

        CargarTipo(tipo);
    }

    private void Tipo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_cargando) return;
        if ((CmbTipo.SelectedItem as ComboBoxItem)?.Tag is not string tipo) return;
        CargarTipo(tipo);
    }

    private void CargarTipo(string tipo)
    {
        _items.Clear();
        foreach (var p in Repo.GetPrecios(tipo))
            _items.Add(p);

        Seleccionado = null;
        Grid.SelectedItem = null;
        BtnAgregar.IsEnabled = false;
        ActualizarVacio();
    }

    private void ActualizarVacio()
    {
        var visibles = _view.Cast<PrecioItem>().Count();
        LblVacio.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
        LblVacio.Text = _items.Count == 0
            ? "No hay insumos cargados en esta categoría.\nPuedes agregarlos desde el catálogo de precios."
            : "No hay insumos que coincidan con la búsqueda.";
        LblInfo.Text = visibles == _items.Count
            ? $"{_items.Count} insumos disponibles"
            : $"{visibles} de {_items.Count} insumos";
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

    private void Filtro_Changed(object sender, TextChangedEventArgs e)
    {
        _view.Refresh();
        ActualizarVacio();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Seleccionado = Grid.SelectedItem as PrecioItem;
        BtnAgregar.IsEnabled = Seleccionado is not null;
    }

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
