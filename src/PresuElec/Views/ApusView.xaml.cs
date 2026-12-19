using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using PresuElec.Data;
using PresuElec.Dialogs;
using PresuElec.Models;

namespace PresuElec.Views;

public partial class ApusView : UserControl, IRefreshable
{
    private readonly ObservableCollection<Apu> _items = new();
    private ICollectionView? _view;
    private Apu? _selected;

    public ApusView()
    {
        InitializeComponent();
        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        LstApus.ItemsSource = _view;
    }

    public void RefreshData()
    {
        var selId = _selected?.Id ?? 0;
        _items.Clear();
        foreach (var a in Repo.GetApus())
            _items.Add(a);
        _view?.Refresh();
        ActualizarContador();

        var sel = _items.FirstOrDefault(x => x.Id == selId) ?? _items.FirstOrDefault();
        if (sel is not null)
        {
            LstApus.SelectedItem = sel;
            CargarEditor(sel);
        }
        else
        {
            CargarEditor(null);
        }
    }

    private void ActualizarContador()
    {
        var visibles = _view?.Cast<Apu>().Count() ?? 0;
        LblCount.Text = $"{visibles} APUs";
        LblVacio.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
        LblVacio.Text = _items.Count == 0
            ? "Aún no hay APUs.\nCrea el primero con el botón de abajo."
            : "No hay APUs que coincidan\ncon la búsqueda.";
    }

    private bool Filtro(object obj)
    {
        if (obj is not Apu a) return false;
        var t = TxtBuscar.Text?.Trim() ?? "";
        if (t.Length == 0) return true;
        return a.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase)
               || a.Codigo.Contains(t, StringComparison.OrdinalIgnoreCase)
               || a.Descripcion.Contains(t, StringComparison.OrdinalIgnoreCase);
    }

    private void Filtro_Changed(object sender, TextChangedEventArgs e)
    {
        _view?.Refresh();
        ActualizarContador();
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var nuevo = LstApus.SelectedItem as Apu;
        if (ReferenceEquals(nuevo, _selected)) return;

        if (nuevo is null)
        {
            if (_items.Count == 0) CargarEditor(null);
            return;
        }

        GuardarSilencioso(null, null);
        CargarEditor(nuevo);
    }

    private void CargarEditor(Apu? a)
    {
        _selected = a;
        Editor.DataContext = a;
        GridDetalle.ItemsSource = a?.Detalles;
        Editor.Visibility = a is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Visibility = a is null ? Visibility.Visible : Visibility.Collapsed;
        a?.Recalcular();
        ActualizarVacioInsumos();
    }

    private void ActualizarVacioInsumos()
    {
        var vacio = _selected is null || _selected.Detalles.Count == 0;
        LblVacioInsumos.Visibility = vacio ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Nuevo_Click(object sender, RoutedEventArgs e)
    {
        GuardarSilencioso(null, null);
        var a = new Apu { Unidad = "UN" };
        Repo.SaveApu(a);
        _items.Add(a);
        _view?.Refresh();
        ActualizarContador();
        LstApus.SelectedItem = a;
        LstApus.ScrollIntoView(a);
        CargarEditor(a);
        Dispatcher.BeginInvoke(new Action(() => TxtNombreApu.Focus()), DispatcherPriority.Background);
    }

    private void Duplicar_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        GuardarSilencioso(null, null);

        var copia = new Apu
        {
            Codigo = string.IsNullOrWhiteSpace(_selected.Codigo) ? "" : _selected.Codigo + "-C",
            Nombre = _selected.Nombre + " (copia)",
            Unidad = _selected.Unidad,
            Descripcion = _selected.Descripcion,
            PctHerramienta = _selected.PctHerramienta,
            PctDesperdicio = _selected.PctDesperdicio,
            Notas = _selected.Notas
        };
        Repo.SaveApu(copia);

        foreach (var d in _selected.Detalles)
        {
            Repo.SaveApuDetalle(new ApuDetalle
            {
                ApuId = copia.Id,
                Tipo = d.Tipo,
                PrecioId = d.PrecioId,
                Codigo = d.Codigo,
                Nombre = d.Nombre,
                Unidad = d.Unidad,
                Cantidad = d.Cantidad,
                PrecioUnitario = d.PrecioUnitario
            });
        }

        _items.Add(copia);
        _view?.Refresh();
        ActualizarContador();
        LstApus.SelectedItem = copia;
        LstApus.ScrollIntoView(copia);
        CargarEditor(Repo.GetApu(copia.Id));
    }

    private void EliminarApu_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var nombre = string.IsNullOrWhiteSpace(_selected.Nombre) ? "(sin nombre)" : _selected.Nombre;
        if (MessageBox.Show($"¿Eliminar el APU \"{nombre}\"?\n\nNo se puede deshacer.", "Eliminar APU",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Repo.DeleteApu(_selected.Id);
        _items.Remove(_selected);
        _view?.Refresh();
        ActualizarContador();
        CargarEditor(null);
        if (_items.Count > 0) LstApus.SelectedItem = _items[0];
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        Repo.SaveApu(_selected);
        MessageBox.Show("APU guardado correctamente.", "Guardar", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void GuardarSilencioso(object? sender, RoutedEventArgs? e)
    {
        if (_selected is null || _selected.Id == 0) return;
        Repo.SaveApu(_selected);
    }

    /// <summary>Guarda cambios pendientes antes de navegar a otra pantalla o cerrar la app.</summary>
    public void GuardarPendiente() => GuardarSilencioso(null, null);

    private void AgregarMaterial_Click(object sender, RoutedEventArgs e) => AgregarInsumo(TiposPrecio.Material);
    private void AgregarManoObra_Click(object sender, RoutedEventArgs e) => AgregarInsumo(TiposPrecio.ManoObra);
    private void AgregarEquipo_Click(object sender, RoutedEventArgs e) => AgregarInsumo(TiposPrecio.Equipo);

    private void AgregarInsumo(string tipo)
    {
        if (_selected is null) return;
        GuardarSilencioso(null, null);

        var dlg = new SeleccionarPrecioDialog(tipo) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true || dlg.Seleccionado is null) return;

        var p = dlg.Seleccionado;
        var d = new ApuDetalle
        {
            ApuId = _selected.Id,
            Tipo = p.Tipo,
            PrecioId = p.Id,
            Codigo = p.Codigo,
            Nombre = p.Nombre,
            Unidad = p.Unidad,
            Cantidad = dlg.Cantidad,
            PrecioUnitario = p.Precio
        };
        Repo.SaveApuDetalle(d);
        _selected.Detalles.Add(d);
        _selected.AttachDetalle(d);
        _selected.Recalcular();
        ActualizarVacioInsumos();
    }

    private void QuitarDetalle_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || GridDetalle.SelectedItem is not ApuDetalle d) return;
        if (MessageBox.Show($"¿Quitar \"{d.Nombre}\" del APU?", "Quitar insumo",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Repo.DeleteApuDetalle(d.Id);
        _selected.Detalles.Remove(d);
        _selected.Recalcular();
        ActualizarVacioInsumos();
    }

    private void Detalle_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

    private void Detalle_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not ApuDetalle d) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Repo.SaveApuDetalle(d);
            _selected?.Recalcular();
        }), DispatcherPriority.Background);
    }

    private void ActualizarPrecios_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        GuardarSilencioso(null, null);

        var n = Repo.RefrescarPreciosApu(_selected.Id);
        var actual = Repo.GetApu(_selected.Id);
        if (actual is not null)
        {
            _selected.Detalles.Clear();
            foreach (var d in actual.Detalles)
            {
                _selected.Detalles.Add(d);
                _selected.AttachDetalle(d);
            }
            _selected.Recalcular();
        }

        ActualizarVacioInsumos();
        MessageBox.Show($"Se actualizaron {n} insumos con los precios actuales del catálogo.",
            "Actualizar precios", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
