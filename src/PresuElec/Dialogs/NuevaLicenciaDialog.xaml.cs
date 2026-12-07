using System.Windows;
using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Dialogs;

public partial class NuevaLicenciaDialog : Window
{
    public Licencia? Creada { get; private set; }

    public NuevaLicenciaDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => TxtCliente.Focus();
    }

    private void Crear_Click(object sender, RoutedEventArgs e)
    {
        LblError.Visibility = Visibility.Collapsed;

        var cliente = TxtCliente.Text.Trim();
        if (cliente.Length == 0)
        {
            Error("Escribe el nombre del cliente.");
            return;
        }

        if (!int.TryParse(TxtMax.Text.Trim(), out var max) || max < 1 || max > 10)
        {
            Error("El máximo de equipos debe ser un número entre 1 y 10.");
            return;
        }

        var licencia = new Licencia
        {
            Cliente = cliente,
            Contacto = TxtContacto.Text.Trim(),
            MaxEquipos = max,
            Notas = TxtNotas.Text.Trim()
        };

        try
        {
            Repo.SaveLicencia(licencia);
            Creada = licencia;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Error("No se pudo crear la licencia: " + ex.Message);
        }
    }

    private void Error(string mensaje)
    {
        LblError.Text = mensaje;
        LblError.Visibility = Visibility.Visible;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
