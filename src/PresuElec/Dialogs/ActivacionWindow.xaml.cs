using System.Windows;
using PresuElec.Services;

namespace PresuElec.Dialogs;

public partial class ActivacionWindow : Window
{
    public ActivacionWindow()
    {
        InitializeComponent();
        TxtCodigoEquipo.Text = LicenseService.CodigoEquipo();
        Loaded += (_, _) => TxtClave.Focus();
    }

    private void CopiarCodigo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(TxtCodigoEquipo.Text);
        }
        catch
        {
            // El portapapeles puede estar ocupado por otra aplicación.
        }
    }

    private void Activar_Click(object sender, RoutedEventArgs e)
    {
        LblError.Visibility = Visibility.Collapsed;
        try
        {
            LicenseService.GuardarActivacion(TxtClave.Text);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            LblError.Text = ex.Message;
            LblError.Visibility = Visibility.Visible;
        }
    }

    private void Salir_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
