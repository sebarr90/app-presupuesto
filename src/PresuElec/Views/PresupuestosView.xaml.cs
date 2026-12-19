using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Microsoft.Win32;
using PresuElec.Data;
using PresuElec.Dialogs;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Views;

public partial class PresupuestosView : UserControl, IRefreshable
{
    private readonly ObservableCollection<Proyecto> _proyectos = new();
    private ICollectionView? _view;
    private Proyecto? _selected;
    private List<Cliente> _clientes = new();
    private bool _ignorarSeleccion;

    public PresupuestosView()
    {
        InitializeComponent();
        CmbEstado.ItemsSource = new[] { "Borrador", "Enviado", "Aprobado", "Rechazado", "Facturado" };
        _view = CollectionViewSource.GetDefaultView(_proyectos);
        _view.Filter = Filtro;
        LstProyectos.ItemsSource = _view;
    }

    public void RefreshData()
    {
        _clientes = Repo.GetClientes();
        var listaClientes = new List<Cliente> { new() { Id = 0, Nombre = "(Sin cliente)" } };
        listaClientes.AddRange(_clientes);
        CmbCliente.ItemsSource = listaClientes;

        var mapa = _clientes.ToDictionary(c => c.Id, c => c.Nombre);
        _ignorarSeleccion = true;
        try
        {
            _proyectos.Clear();
            foreach (var p in Repo.GetProyectos())
            {
                p.ClienteNombre = p.ClienteId is int cid && mapa.TryGetValue(cid, out var n) ? n : "Sin cliente";
                foreach (var item in Repo.GetProyectoItems(p.Id))
                {
                    p.Items.Add(item);
                    p.AttachItem(item);
                }
                p.Recalcular();
                _proyectos.Add(p);
            }
            LstProyectos.SelectedItem = null;
        }
        finally
        {
            _ignorarSeleccion = false;
        }

        _view?.Refresh();
        ActualizarContador();

        // Siempre se entra con un formulario en blanco listo para un presupuesto
        // nuevo; el último presupuesto editado queda solo en la lista lateral.
        NuevoBorrador();
    }

    /// <summary>
    /// Abre el editor con un presupuesto vacío que todavía no está guardado.
    /// Recién se persiste cuando el usuario escribe datos, agrega partidas o exporta.
    /// </summary>
    private void NuevoBorrador()
    {
        CargarEditor(new Proyecto
        {
            Fecha = DateTime.Today.ToString("yyyy-MM-dd"),
            Estado = "Borrador",
            PctIva = 19
        });
    }

    /// <summary>Un presupuesto en blanco no debe llegar a la base solo por perder el foco.</summary>
    private static bool TieneDatos(Proyecto p) =>
        p.Items.Count > 0
        || !string.IsNullOrWhiteSpace(p.Nombre)
        || p.ClienteId is not null
        || !string.IsNullOrWhiteSpace(p.Direccion)
        || !string.IsNullOrWhiteSpace(p.Comuna)
        || !string.IsNullOrWhiteSpace(p.Notas)
        || !string.IsNullOrWhiteSpace(p.ElaboradoPor)
        || p.PctGg != 0
        || p.PctUtilidad != 0
        || p.PctIva != 19
        || p.Estado != "Borrador"
        || p.Fecha != DateTime.Today.ToString("yyyy-MM-dd");

    private void ActualizarContador()
    {
        LblCount.Text = $"{_proyectos.Count}";
        var visibles = _view?.Cast<Proyecto>().Count() ?? 0;
        LblVacio.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
        LblVacio.Text = _proyectos.Count == 0
            ? "Aún no hay presupuestos guardados.\nCrea el primero con el botón de abajo."
            : "No hay presupuestos que coincidan\ncon la búsqueda.";
    }

    private bool Filtro(object obj)
    {
        if (obj is not Proyecto p) return false;
        var t = TxtBuscar.Text?.Trim() ?? "";
        if (t.Length == 0) return true;
        return p.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase)
               || p.ClienteNombre.Contains(t, StringComparison.OrdinalIgnoreCase)
               || p.Comuna.Contains(t, StringComparison.OrdinalIgnoreCase)
               || p.Estado.Contains(t, StringComparison.OrdinalIgnoreCase);
    }

    private void Filtro_Changed(object sender, TextChangedEventArgs e)
    {
        _view?.Refresh();
        ActualizarContador();
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ignorarSeleccion) return;
        var nuevo = LstProyectos.SelectedItem as Proyecto;
        if (ReferenceEquals(nuevo, _selected)) return;
        if (nuevo is null)
        {
            if (_proyectos.Count == 0) CargarEditor(null);
            return;
        }

        GuardarSilencioso();
        CargarEditor(nuevo);
    }

    private void CargarEditor(Proyecto? p)
    {
        _selected = p;
        Editor.DataContext = p;
        GridItems.ItemsSource = p?.Items;
        Editor.Visibility = p is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Visibility = p is null ? Visibility.Visible : Visibility.Collapsed;

        if (p is not null)
        {
            CmbCliente.SelectedValue = p.ClienteId ?? 0;
            p.Recalcular();
        }
        ActualizarVacioPartidas();
    }

    private void ActualizarVacioPartidas()
    {
        var vacio = _selected is null || _selected.Items.Count == 0;
        LblVacioPartidas.Visibility = vacio ? Visibility.Visible : Visibility.Collapsed;
    }

    public void NuevoProyecto()
    {
        GuardarSilencioso();
        var p = new Proyecto
        {
            Nombre = "Nuevo presupuesto",
            Fecha = DateTime.Today.ToString("yyyy-MM-dd"),
            Estado = "Borrador",
            PctIva = 19
        };
        Repo.SaveProyecto(p);
        p.ClienteNombre = "Sin cliente";
        _proyectos.Add(p);
        _view?.Refresh();
        ActualizarContador();
        LstProyectos.SelectedItem = p;
        LstProyectos.ScrollIntoView(p);
        CargarEditor(p);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            TxtNombreProyecto.Focus();
            TxtNombreProyecto.SelectAll();
        }), DispatcherPriority.Background);
    }

    private void Nuevo_Click(object sender, RoutedEventArgs e) => NuevoProyecto();

    private void EliminarProyecto_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;

        if (_selected.Id == 0)
        {
            // El formulario en blanco todavía no está en la base: solo se descarta.
            if (TieneDatos(_selected) &&
                MessageBox.Show("El presupuesto actual no está guardado.\n¿Descartar los cambios?", "Descartar borrador",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            _ignorarSeleccion = true;
            try { LstProyectos.SelectedItem = null; }
            finally { _ignorarSeleccion = false; }

            CargarEditor(null);
            return;
        }

        var nombre = string.IsNullOrWhiteSpace(_selected.Nombre) ? "(sin nombre)" : _selected.Nombre;
        if (MessageBox.Show($"¿Eliminar el presupuesto \"{nombre}\"?\n\nNo se puede deshacer.", "Eliminar presupuesto",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        // Posición del elemento dentro de la lista completa para elegir el
        // siguiente presupuesto después de borrar.
        var indice = Math.Max(0, _proyectos.IndexOf(_selected));

        Repo.DeleteProyecto(_selected.Id);
        _ignorarSeleccion = true;
        try
        {
            _proyectos.Remove(_selected);
            LstProyectos.SelectedItem = null;
        }
        finally
        {
            _ignorarSeleccion = false;
        }
        ActualizarContador();

        // Se selecciona el siguiente (o el anterior si era el último) para poder
        // seguir eliminando presupuestos sin tener que volver a hacer clic en la lista.
        if (_proyectos.Count > 0)
        {
            var siguiente = _proyectos[Math.Min(indice, _proyectos.Count - 1)];
            CargarEditor(siguiente);
            _ignorarSeleccion = true;
            try
            {
                LstProyectos.SelectedItem = siguiente;
                LstProyectos.ScrollIntoView(siguiente);
            }
            finally
            {
                _ignorarSeleccion = false;
            }
        }
        else
        {
            // Sin presupuestos guardados no se crea otro borrador vacío.
            CargarEditor(null);
        }
    }

    private void Guardar_Click(object sender, RoutedEventArgs e) => GuardarProyecto(true);

    private void GuardarProyecto(bool mostrarMensaje)
    {
        if (_selected is null) return;

        var cliente = CmbCliente.SelectedItem as Cliente;
        _selected.ClienteNombre = cliente is null || cliente.Id == 0 ? "Sin cliente" : cliente.Nombre;
        _selected.ClienteId = cliente is null || cliente.Id == 0 ? null : cliente.Id;

        var esNuevo = _selected.Id == 0;
        if (esNuevo && string.IsNullOrWhiteSpace(_selected.Nombre))
            _selected.Nombre = "Nuevo presupuesto";

        Repo.SaveProyecto(_selected);
        foreach (var item in _selected.Items)
            Repo.SaveProyectoItem(item);
        _selected.Recalcular();

        if (esNuevo)
        {
            // El borrador pasa a la lista recién ahora que existe en la base.
            _proyectos.Add(_selected);
            ActualizarContador();
        }

        if (mostrarMensaje)
            MessageBox.Show("Presupuesto guardado correctamente.", "Guardar",
                MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void GuardarSilencioso(object? sender = null, EventArgs? e = null)
    {
        if (_selected is null) return;
        // Un formulario en blanco no se guarda solo por perder el foco.
        if (_selected.Id == 0 && !TieneDatos(_selected)) return;
        GuardarProyecto(false);
    }

    /// <summary>Guarda cambios pendientes antes de navegar a otra pantalla o cerrar la app.</summary>
    public void GuardarPendiente() => GuardarSilencioso();

    private int ProximoOrden() => _selected is null ? 0 : (_selected.Items.Count == 0 ? 0 : _selected.Items.Max(i => i.Orden) + 1);

    private void AgregarApu_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;

        var dlg = new SeleccionarApuDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true || dlg.Seleccionado is null) return;

        // Se guarda recién con la partida confirmada, para no crear presupuestos vacíos.
        GuardarProyecto(false);

        var a = dlg.Seleccionado;
        var item = new ProyectoItem
        {
            ProyectoId = _selected.Id,
            Orden = ProximoOrden(),
            Codigo = a.Codigo,
            Descripcion = a.Nombre,
            Unidad = a.Unidad,
            Cantidad = dlg.Cantidad,
            PrecioUnitario = a.CostoDirecto,
            ApuId = a.Id
        };
        Repo.SaveProyectoItem(item);
        _selected.Items.Add(item);
        _selected.AttachItem(item);
        _selected.Recalcular();
        ActualizarVacioPartidas();
    }

    private void AgregarInsumo_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;

        var dlg = new SeleccionarPrecioDialog(TiposPrecio.Material, permitirCambiarTipo: true)
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() != true || dlg.Seleccionado is null) return;

        // Se guarda recién con la partida confirmada, para no crear presupuestos vacíos.
        GuardarProyecto(false);

        var precio = dlg.Seleccionado;
        var item = new ProyectoItem
        {
            ProyectoId = _selected.Id,
            Orden = ProximoOrden(),
            Codigo = precio.Codigo,
            Descripcion = precio.Nombre,
            Unidad = precio.Unidad,
            Cantidad = dlg.Cantidad,
            PrecioUnitario = precio.Precio
        };
        Repo.SaveProyectoItem(item);
        _selected.Items.Add(item);
        _selected.AttachItem(item);
        _selected.Recalcular();
        ActualizarVacioPartidas();
        GridItems.SelectedItem = item;
        GridItems.ScrollIntoView(item);
    }

    private void AgregarManual_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        GuardarProyecto(false);

        var item = new ProyectoItem
        {
            ProyectoId = _selected.Id,
            Orden = ProximoOrden(),
            Descripcion = "Nueva partida",
            Unidad = "UN",
            Cantidad = 1,
            PrecioUnitario = 0
        };
        Repo.SaveProyectoItem(item);
        _selected.Items.Add(item);
        _selected.AttachItem(item);
        _selected.Recalcular();
        ActualizarVacioPartidas();
        GridItems.SelectedItem = item;
        GridItems.ScrollIntoView(item);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            GridItems.CurrentCell = new DataGridCellInfo(item, GridItems.Columns[1]);
            GridItems.BeginEdit();
        }), DispatcherPriority.Background);
    }

    private void QuitarItem_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || GridItems.SelectedItem is not ProyectoItem item) return;
        Repo.DeleteProyectoItem(item.Id);
        _selected.Items.Remove(item);
        _selected.Recalcular();
        ActualizarVacioPartidas();
    }

    private void Subir_Click(object sender, RoutedEventArgs e) => Mover(-1);
    private void Bajar_Click(object sender, RoutedEventArgs e) => Mover(1);

    private void Mover(int delta)
    {
        if (_selected is null || GridItems.SelectedItem is not ProyectoItem item) return;
        var idx = _selected.Items.IndexOf(item);
        var nuevo = idx + delta;
        if (nuevo < 0 || nuevo >= _selected.Items.Count) return;

        _selected.Items.Move(idx, nuevo);
        for (var i = 0; i < _selected.Items.Count; i++)
        {
            _selected.Items[i].Orden = i;
            Repo.SaveProyectoItem(_selected.Items[i]);
        }
        GridItems.SelectedItem = item;
        GridItems.ScrollIntoView(item);
    }

    private void Item_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not ProyectoItem item) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Repo.SaveProyectoItem(item);
            _selected?.Recalcular();
        }), DispatcherPriority.Background);
    }

    private Proyecto? PrepararExportacion()
    {
        if (_selected is null)
        {
            MessageBox.Show("Selecciona un presupuesto para exportar.", "Exportar",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }
        GuardarProyecto(false);
        return _selected;
    }

    private static string Limpio(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return string.IsNullOrWhiteSpace(s) ? "presupuesto" : s.Trim();
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        var p = PrepararExportacion();
        if (p is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "Exportar presupuesto a PDF",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            FileName = Limpio($"Presupuesto_{p.Id:0000}_{p.Nombre}") + ".pdf"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            ExportService.ExportPdf(p, p.ClienteNombre, dlg.FileName);
            MessageBox.Show("PDF generado correctamente.", "Exportar PDF",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo generar el PDF:\n\n" + ex.Message, "Exportar PDF",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Excel_Click(object sender, RoutedEventArgs e)
    {
        var p = PrepararExportacion();
        if (p is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "Exportar presupuesto a Excel",
            Filter = "Planilla Excel (*.xlsx)|*.xlsx",
            FileName = Limpio($"Presupuesto_{p.Id:0000}_{p.Nombre}") + ".xlsx"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            ExportService.ExportExcel(p, p.ClienteNombre, dlg.FileName);
            MessageBox.Show("Planilla Excel generada correctamente.", "Exportar Excel",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo generar el Excel:\n\n" + ex.Message, "Exportar Excel",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Csv_Click(object sender, RoutedEventArgs e)
    {
        var p = PrepararExportacion();
        if (p is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "Exportar presupuesto a CSV",
            Filter = "Archivo CSV (*.csv)|*.csv",
            FileName = Limpio($"Presupuesto_{p.Id:0000}_{p.Nombre}") + ".csv"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            ExportService.ExportCsv(p, p.ClienteNombre, dlg.FileName);
            MessageBox.Show("Archivo CSV generado correctamente.", "Exportar CSV",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo generar el CSV:\n\n" + ex.Message, "Exportar CSV",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
