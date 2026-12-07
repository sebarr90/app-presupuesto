using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Dialogs;

public partial class SeleccionarApuDialog : Window
{
    private readonly ObservableCollection<Apu> _items = new();
    private readonly ICollectionView _view;

    public Apu? Seleccionado { get; private set; }
    public decimal Cantidad { get; private set; } = 1;

    public SeleccionarApuDialog()
    {
        InitializeComponent();
        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = Filtro;
        Grid.ItemsSource = _view;

        foreach (var a in Repo.GetApus())
        {
            var full = Repo.GetApu(a.Id);
            if (full is not null) _items.Add(full);
        }
        LblInfo.Text = $"{_items.Count} APUs disponibles";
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

    private void Filtro_Changed(object sender, TextChangedEventArgs e) => _view.Refresh();

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Seleccionado = Grid.SelectedItem as Apu;
        LblSeleccion.Text = Seleccionado is null
            ? ""
            : $"Costo directo unitario: {Formato.Moneda(Seleccionado.CostoDirecto)}";
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is Apu)
            Aceptar_Click(sender, e);
    }

    private void Aceptar_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Apu a)
        {
            MessageBox.Show("Selecciona un APU de la lista.", "Agregar partida",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!decimal.TryParse(TxtCantidad.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out var cant) || cant <= 0)
            cant = 1;

        Seleccionado = a;
        Cantidad = cant;
        DialogResult = true;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
