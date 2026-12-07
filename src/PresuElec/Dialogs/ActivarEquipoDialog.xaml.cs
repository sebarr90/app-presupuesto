using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Dialogs;

public partial class ActivarEquipoDialog : Window
{
    private readonly Licencia _licencia;
    private readonly ObservableCollection<Activacion> _activaciones = new();
    private string _ultimoCodigo = "";

    public ActivarEquipoDialog(Licencia licencia)
    {
        _licencia = licencia;
        InitializeComponent();
        GridActivaciones.ItemsSource = _activaciones;
        LblLicencia.Text = $"{licencia.Cliente}  ·  {licencia.Codigo}";
        Cargar();
        Loaded += (_, _) => TxtEquipo.Focus();
    }

    private void Cargar()
    {
        _activaciones.Clear();
        foreach (var a in Repo.GetActivaciones(_licencia.Id))
            _activaciones.Add(a);

        var completo = _activaciones.Count >= _licencia.MaxEquipos;
        PillCupo.Background = Color(completo ? "#FBE9E7" : "#E7F6EC");
        LblCupo.Foreground = Color(completo ? "#C0392B" : "#1E7D4F");
        LblCupo.Text = $"{_activaciones.Count} de {_licencia.MaxEquipos} equipos";

        LblSinEquipos.Visibility = _activaciones.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GridActivaciones.Visibility = _activaciones.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Generar_Click(object sender, RoutedEventArgs e)
    {
        LblError.Visibility = Visibility.Collapsed;

        var codigo = LicenseService.NormalizarEquipo(TxtEquipo.Text);
        if (!LicenseService.EsCodigoEquipoValido(codigo))
        {
            Error("El código de equipo debe tener 16 caracteres (formato XXXX-XXXX-XXXX-XXXX). " +
                  "Pídeselo al cliente tal como aparece en su ventana de activación.");
            return;
        }

        var existente = _activaciones.FirstOrDefault(a =>
            LicenseService.NormalizarEquipo(a.EquipoCodigo) == codigo);

        int slot;
        if (existente is null)
        {
            if (_activaciones.Count >= _licencia.MaxEquipos)
            {
                Error($"Esta licencia ya tiene {_licencia.MaxEquipos} equipos activos. " +
                      "Libera un equipo en la lista antes de activar otro.");
                return;
            }

            try
            {
                slot = Repo.RegistrarActivacion(_licencia.Id, codigo, TxtNotas.Text.Trim()).Slot;
            }
            catch (Exception ex)
            {
                Error(ex.Message);
                return;
            }
        }
        else
        {
            slot = existente.Slot;
        }

        try
        {
            TxtClave.Text = LicenseService.GenerarClaveActivacion(_licencia, codigo, slot);
        }
        catch (Exception ex)
        {
            Error("No se pudo generar la clave: " + ex.Message);
            return;
        }

        _ultimoCodigo = codigo;
        PnlResultado.Visibility = Visibility.Visible;
        LblResultadoInfo.Text = existente is null
            ? $"{_licencia.Cliente}  ·  equipo {LicenseService.FormatearEquipo(codigo)}  ·  posición {slot} de {_licencia.MaxEquipos}"
            : $"{_licencia.Cliente}  ·  equipo {LicenseService.FormatearEquipo(codigo)}  ·  clave regenerada para la posición {slot}";

        TxtNotas.Clear();
        Cargar();
    }

    private void Copiar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtClave.Text)) return;
        try
        {
            Clipboard.SetText(TxtClave.Text);
        }
        catch
        {
            MessageBox.Show("No se pudo copiar al portapapeles. Selecciona el texto y cópialo manualmente.",
                "Copiar clave", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtClave.Text)) return;

        var dlg = new SaveFileDialog
        {
            Title = "Guardar clave de activación",
            Filter = "Archivo de texto (*.txt)|*.txt",
            FileName = "clave-" + _ultimoCodigo + ".txt"
        };
        if (dlg.ShowDialog() != true) return;

        var texto = $"""
            VM Electric — Clave de activación
            Cliente: {_licencia.Cliente}
            Licencia: {_licencia.Codigo}
            Equipo: {LicenseService.FormatearEquipo(_ultimoCodigo)}
            Generada: {DateTime.Now:yyyy-MM-dd HH:mm}
            Máximo de equipos de la licencia: {_licencia.MaxEquipos}

            {TxtClave.Text}

            Instrucciones para el cliente:
            1. Abre VM Electric en el equipo indicado.
            2. Pega la clave completa en la ventana de activación.
            3. Pulsa «Activar».
            """;

        try
        {
            File.WriteAllText(dlg.FileName, texto, new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo guardar el archivo:\n\n" + ex.Message,
                "Guardar clave", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Cerrar_Click(object sender, RoutedEventArgs e) => Close();

    private void Error(string mensaje)
    {
        LblError.Text = mensaje;
        LblError.Visibility = Visibility.Visible;
    }

    private static Brush Color(string hex)
        => (Brush)new BrushConverter().ConvertFromString(hex)!;
}
