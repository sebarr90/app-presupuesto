using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Microsoft.Win32;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Views;

public partial class PreciosView : UserControl, IRefreshable
{
    private readonly string _tipo;
    private readonly ObservableCollection<PrecioItem> _items = new();
    private ICollectionView? _view;

    public PreciosView() : this(TiposPrecio.Material) { }

    public PreciosView(string tipo)
    {
        InitializeComponent();
        _tipo = tipo;
        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        Grid.ItemsSource = _view;
        ConfigurarTextos();
    }

    private void ConfigurarTextos()
    {
        ColCategoria.Header = _tipo switch
        {
            TiposPrecio.ManoObra => "Especialidad",
            TiposPrecio.Equipo => "Tipo / uso",
            _ => "Categoría"
        };
        LblCategoriaFiltro.Text = _tipo switch
        {
            TiposPrecio.ManoObra => "Especialidad",
            TiposPrecio.Equipo => "Tipo / uso",
            _ => "Categoría"
        };
        BtnNuevo.Content = _tipo switch
        {
            TiposPrecio.ManoObra => "+  Mano de obra",
            TiposPrecio.Equipo => "+  Equipo",
            _ => "+  Material"
        };
    }

    public void RefreshData()
    {
        CargarCategorias();
        Recargar();
    }

    private void CargarCategorias()
    {
        var sel = CmbCategoria.SelectedItem as string;
        CmbCategoria.Items.Clear();
        CmbCategoria.Items.Add("Todas");
        foreach (var c in Repo.GetCategorias(_tipo))
            CmbCategoria.Items.Add(c);
        CmbCategoria.SelectedItem = sel is not null && CmbCategoria.Items.Contains(sel) ? sel : "Todas";
    }

    private void Recargar()
    {
        _items.Clear();
        foreach (var p in Repo.GetPrecios(_tipo))
            _items.Add(p);
        _view?.Refresh();
        ActualizarResumen();
    }

    private bool Filtro(object obj)
    {
        if (obj is not PrecioItem p) return false;
        var texto = TxtBuscar.Text?.Trim() ?? "";
        if (texto.Length > 0)
        {
            var ok = p.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
                     || p.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                     || p.Categoria.Contains(texto, StringComparison.OrdinalIgnoreCase)
                     || p.Notas.Contains(texto, StringComparison.OrdinalIgnoreCase);
            if (!ok) return false;
        }

        if (CmbCategoria.SelectedItem is string cat && cat != "Todas")
            return string.Equals(p.Categoria, cat, StringComparison.OrdinalIgnoreCase);

        return true;
    }

    private void Filtro_Changed(object sender, RoutedEventArgs e)
    {
        _view?.Refresh();
        ActualizarResumen();
    }

    private void ActualizarResumen()
    {
        var visibles = _view?.Cast<PrecioItem>().Count() ?? 0;
        LblResumen.Text = $"{visibles} de {_items.Count} ítems";
        LblVacio.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
        LblVacio.Text = _items.Count == 0
            ? "Aún no hay registros en esta categoría.\nUsa el botón de arriba para crear el primero."
            : "No hay resultados que coincidan\ncon la búsqueda o el filtro.";
    }

    private void Nuevo_Click(object sender, RoutedEventArgs e)
    {
        var p = new PrecioItem { Tipo = _tipo, Unidad = "UN" };
        Repo.SavePrecio(p);
        _items.Add(p);
        _view?.Refresh();
        ActualizarResumen();
        Grid.SelectedItem = p;
        Grid.ScrollIntoView(p);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Grid.CurrentCell = new DataGridCellInfo(p, Grid.Columns[1]);
            Grid.BeginEdit();
        }), DispatcherPriority.Background);
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => BtnEliminar.IsEnabled = Grid.SelectedItem is PrecioItem;

    private void Grid_BeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Column.DisplayIndex == Grid.Columns.Count - 1)
            e.Cancel = true;
    }

    private void Grid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not PrecioItem item) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Repo.SavePrecio(item);
            ActualizarResumen();
        }), DispatcherPriority.Background);
    }

    private void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not PrecioItem p) return;
        var nombre = string.IsNullOrWhiteSpace(p.Nombre) ? "(sin nombre)" : p.Nombre;
        if (MessageBox.Show($"¿Eliminar \"{nombre}\"?", "Confirmar eliminación",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Repo.DeletePrecio(p.Id);
        _items.Remove(p);
        ActualizarResumen();
    }

    private void Importar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Importar precios desde CSV",
            Filter = "Archivos CSV (*.csv)|*.csv|Todos los archivos (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var n = ExportService.ImportPreciosCsv(_tipo, dlg.FileName);
            CargarCategorias();
            Recargar();
            MessageBox.Show($"Se importaron {n} ítems desde el archivo.", "Importar precios",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo importar el archivo:\n\n" + ex.Message, "Importar precios",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Exportar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Exportar precios a CSV",
            Filter = "Archivos CSV (*.csv)|*.csv",
            FileName = $"precios_{_tipo}.csv"
        };
        if (dlg.ShowDialog() != true) return;

        var visibles = _view?.Cast<PrecioItem>().ToList() ?? new List<PrecioItem>();
        ExportService.ExportPreciosCsv(_tipo, visibles, dlg.FileName);
        MessageBox.Show($"Se exportaron {visibles.Count} ítems.", "Exportar precios",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
