using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Views;

public partial class ClientesView : UserControl, IRefreshable
{
    private readonly ObservableCollection<Cliente> _items = new();
    private ICollectionView? _view;

    public ClientesView()
    {
        InitializeComponent();
        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        Grid.ItemsSource = _view;
    }

    public void RefreshData()
    {
        _items.Clear();
        foreach (var c in Repo.GetClientes()) _items.Add(c);
        _view?.Refresh();
        ActualizarResumen();
    }

    private bool Filtro(object obj)
    {
        if (obj is not Cliente c) return false;
        var t = TxtBuscar.Text?.Trim() ?? "";
        if (t.Length == 0) return true;
        return c.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase)
               || c.Telefono.Contains(t, StringComparison.OrdinalIgnoreCase)
               || c.Email.Contains(t, StringComparison.OrdinalIgnoreCase)
               || c.Direccion.Contains(t, StringComparison.OrdinalIgnoreCase)
               || c.Comuna.Contains(t, StringComparison.OrdinalIgnoreCase);
    }

    private void Filtro_Changed(object sender, RoutedEventArgs e)
    {
        _view?.Refresh();
        ActualizarResumen();
    }

    private void ActualizarResumen()
    {
        var visibles = _view?.Cast<Cliente>().Count() ?? 0;
        LblResumen.Text = $"{visibles} de {_items.Count} clientes";
        LblVacio.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
        LblVacio.Text = _items.Count == 0
            ? "Aún no hay clientes.\nCrea el primero con el botón de arriba."
            : "No hay clientes que coincidan\ncon la búsqueda.";
    }

    private void Nuevo_Click(object sender, RoutedEventArgs e)
    {
        var c = new Cliente();
        Repo.SaveCliente(c);
        _items.Add(c);
        _view?.Refresh();
        ActualizarResumen();
        Grid.SelectedItem = c;
        Grid.ScrollIntoView(c);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Grid.CurrentCell = new DataGridCellInfo(c, Grid.Columns[0]);
            Grid.BeginEdit();
        }), DispatcherPriority.Background);
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => BtnEliminar.IsEnabled = Grid.SelectedItem is Cliente;

    private void Grid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not Cliente item) return;
        Dispatcher.BeginInvoke(new Action(() => Repo.SaveCliente(item)), DispatcherPriority.Background);
    }

    private void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Cliente c) return;
        var nombre = string.IsNullOrWhiteSpace(c.Nombre) ? "(sin nombre)" : c.Nombre;
        if (MessageBox.Show($"¿Eliminar el cliente \"{nombre}\"?", "Confirmar eliminación",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Repo.DeleteCliente(c.Id);
        _items.Remove(c);
        ActualizarResumen();
    }
}
