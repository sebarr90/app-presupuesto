using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PresuElec.Services;

namespace PresuElec.Views;

public partial class MiLicenciaView : UserControl, IRefreshable
{
    public MiLicenciaView()
    {
        InitializeComponent();
    }

    public void RefreshData()
    {
        TxtCodigoEquipo.Text = LicenseService.CodigoEquipo();
        var local = LicenseService.LicenciaActual();

        if (local is null)
        {
            PintarEstado(false);
            LblCliente.Text = "—";
            LblLicencia.Text = "—";
            LblEquipo.Text = "—";
            LblFecha.Text = "—";
            BtnQuitar.IsEnabled = false;
            return;
        }

        PintarEstado(true);
        LblCliente.Text = string.IsNullOrWhiteSpace(local.Cliente) ? "—" : local.Cliente;
        LblLicencia.Text = local.LicenciaId;
        LblEquipo.Text = local.UsoEquipo;
        LblFecha.Text = local.FechaEmision;
        BtnQuitar.IsEnabled = true;
    }

    private void PintarEstado(bool activado)
    {
        PillEstado.Background = Color(activado ? "#E7F6EC" : "#FBE9E7");
        LblEstado.Foreground = Color(activado ? "#1E7D4F" : "#C0392B");
        LblEstado.Text = activado ? "Activado" : "Sin activar";
    }

    private void CopiarCodigo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(TxtCodigoEquipo.Text);
        }
        catch
        {
            // Portapapeles ocupado.
        }
    }

    private void Activar_Click(object sender, RoutedEventArgs e)
    {
        LblMensaje.Visibility = Visibility.Collapsed;
        try
        {
            var local = LicenseService.GuardarActivacion(TxtClave.Text);
            TxtClave.Clear();
            RefreshData();
            LblMensaje.Foreground = Color("#1E7D4F");
            LblMensaje.Text = $"Licencia activada correctamente para {local.Cliente} ({local.UsoEquipo}).";
            LblMensaje.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            LblMensaje.Foreground = Color("#C0392B");
            LblMensaje.Text = ex.Message;
            LblMensaje.Visibility = Visibility.Visible;
        }
    }

    private void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                "Se quitará la activación de este equipo.\n\n" +
                "Para volver a usar VM Electric deberás ingresar una clave de activación. " +
                "¿Deseas continuar?",
                "Quitar activación", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        LicenseService.BorrarActivacionLocal();
        MessageBox.Show("La activación se quitó de este equipo. VM Electric se cerrará.",
            "Activación", MessageBoxButton.OK, MessageBoxImage.Information);

        Window.GetWindow(this)?.Close();
    }

    private static Brush Color(string hex)
        => (Brush)new BrushConverter().ConvertFromString(hex)!;
}
