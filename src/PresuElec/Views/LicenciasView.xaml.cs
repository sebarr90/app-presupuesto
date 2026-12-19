using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using PresuElec.Data;
using PresuElec.Dialogs;
using PresuElec.Models;

namespace PresuElec.Views;

public partial class LicenciasView : UserControl, IRefreshable
{
    private readonly ObservableCollection<Licencia> _licencias = new();
    private readonly ObservableCollection<Activacion> _activaciones = new();

    public LicenciasView()
    {
        InitializeComponent();
        GridLicencias.ItemsSource = _licencias;
        GridActivaciones.ItemsSource = _activaciones;
    }

    public void RefreshData() => Recargar(null);

    private void Recargar(int? seleccionarId)
    {
        var selId = seleccionarId ?? (GridLicencias.SelectedItem as Licencia)?.Id;

        _licencias.Clear();
        foreach (var l in Repo.GetLicencias()) _licencias.Add(l);

        var vacio = _licencias.Count == 0;
        LblSinLicencias.Visibility = vacio ? Visibility.Visible : Visibility.Collapsed;
        GridLicencias.Visibility = vacio ? Visibility.Collapsed : Visibility.Visible;

        Licencia? objetivo = null;
        if (selId is int id) objetivo = _licencias.FirstOrDefault(l => l.Id == id);
        objetivo ??= _licencias.FirstOrDefault();

        GridLicencias.SelectedItem = objetivo;
        CargarDetalle();
    }

    private void Licencias_SelectionChanged(object sender, SelectionChangedEventArgs e) => CargarDetalle();

    private void CargarDetalle()
    {
        _activaciones.Clear();

        if (GridLicencias.SelectedItem is not Licencia licencia)
        {
            LblDetalleTitulo.Text = "Selecciona una licencia";
            LblDetalleInfo.Text = "Elige una licencia de la lista para ver y activar sus equipos.";
            LblUso.Text = "";
            GridActivaciones.Visibility = Visibility.Collapsed;
            LblSinActivaciones.Visibility = Visibility.Collapsed;
            BtnActivar.IsEnabled = false;
            BtnLiberar.IsEnabled = false;
            BtnEliminar.IsEnabled = false;
            return;
        }

        foreach (var a in Repo.GetActivaciones(licencia.Id))
            _activaciones.Add(a);

        LblDetalleTitulo.Text = licencia.Cliente;
        var contacto = string.IsNullOrWhiteSpace(licencia.Contacto) ? "" : $"  ·  {licencia.Contacto}";
        LblDetalleInfo.Text = $"{licencia.Codigo}  ·  creada {licencia.FechaCreacion}{contacto}";
        LblUso.Text = $"{_activaciones.Count} de {licencia.MaxEquipos} equipos activos";
        LblUso.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter()
            .ConvertFromString(_activaciones.Count >= licencia.MaxEquipos ? "#B42318" : "#157347")!;

        var sinEquipos = _activaciones.Count == 0;
        GridActivaciones.Visibility = sinEquipos ? Visibility.Collapsed : Visibility.Visible;
        LblSinActivaciones.Visibility = sinEquipos ? Visibility.Visible : Visibility.Collapsed;

        BtnActivar.IsEnabled = true;
        BtnLiberar.IsEnabled = false;
        BtnEliminar.IsEnabled = true;
    }

    private void Activaciones_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => BtnLiberar.IsEnabled = GridActivaciones.SelectedItem is Activacion;

    private void Nueva_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new NuevaLicenciaDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true && dlg.Creada is not null)
            Recargar(dlg.Creada.Id);
    }

    private void Activar_Click(object sender, RoutedEventArgs e)
    {
        if (GridLicencias.SelectedItem is not Licencia licencia) return;

        var dlg = new ActivarEquipoDialog(licencia) { Owner = Window.GetWindow(this) };
        dlg.ShowDialog();
        Recargar(licencia.Id);
    }

    private void Liberar_Click(object sender, RoutedEventArgs e)
    {
        if (GridLicencias.SelectedItem is not Licencia licencia) return;
        if (GridActivaciones.SelectedItem is not Activacion activacion)
        {
            MessageBox.Show("Selecciona en la lista el equipo que quieres liberar.",
                "Liberar equipo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"¿Liberar el equipo {activacion.EquipoCodigoVisible} de la licencia de {licencia.Cliente}?\n\n" +
                "Se libera un cupo para activar otro equipo. La clave ya entregada seguirá funcionando " +
                "en el equipo original, porque la activación es sin conexión y no se puede revocar a distancia.",
                "Liberar equipo", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        Repo.DeleteActivacion(activacion.Id);
        Recargar(licencia.Id);
    }

    private void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (GridLicencias.SelectedItem is not Licencia licencia) return;

        if (MessageBox.Show(
                $"¿Eliminar la licencia de {licencia.Cliente} ({licencia.Codigo})?\n\n" +
                "Se borrará también el registro de sus equipos activados. Las claves ya entregadas " +
                "seguirán funcionando en esos equipos, pero dejarás de tener el control de la licencia.",
                "Eliminar licencia", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        Repo.DeleteLicencia(licencia.Id);
        Recargar(null);
    }
}
