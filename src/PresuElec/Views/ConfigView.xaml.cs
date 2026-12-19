using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PresuElec.Data;

namespace PresuElec.Views;

public partial class ConfigView : UserControl, IRefreshable
{
    public ConfigView()
    {
        InitializeComponent();
        LblVersion.Text = "VM Electric 1.0 · Presupuestos de instalaciones eléctricas · Funciona 100% local";
    }

    public void RefreshData()
    {
        TxtNombre.Text = Repo.GetConfig("empresa_nombre");
        TxtGiro.Text = Repo.GetConfig("empresa_giro");
        TxtRut.Text = Repo.GetConfig("empresa_rut");
        TxtDireccion.Text = Repo.GetConfig("empresa_direccion");
        TxtComuna.Text = Repo.GetConfig("empresa_comuna");
        TxtTelefono.Text = Repo.GetConfig("empresa_telefono");
        TxtEmail.Text = Repo.GetConfig("empresa_email");
        TxtWeb.Text = Repo.GetConfig("empresa_web");
        TxtLogo.Text = Repo.GetConfig("empresa_logo");
        TxtValidez.Text = Repo.GetConfig("presupuesto_validez", "15");
        TxtRutaDb.Text = AppPaths.DbPath;
        ActualizarLogoPreview();
    }

    private void ActualizarLogoPreview()
    {
        var ruta = TxtLogo.Text?.Trim() ?? "";
        if (ruta.Length > 0 && File.Exists(ruta))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(ruta, UriKind.Absolute);
                bmp.EndInit();
                ImgLogo.Source = bmp;
                ImgLogo.Visibility = Visibility.Visible;
                LblLogoVacio.Visibility = Visibility.Collapsed;
                return;
            }
            catch
            {
                // Si el archivo no es una imagen válida, se muestra el marcador vacío.
            }
        }

        ImgLogo.Source = null;
        ImgLogo.Visibility = Visibility.Collapsed;
        LblLogoVacio.Visibility = Visibility.Visible;
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        Repo.SetConfig("empresa_nombre", TxtNombre.Text.Trim());
        Repo.SetConfig("empresa_giro", TxtGiro.Text.Trim());
        Repo.SetConfig("empresa_rut", TxtRut.Text.Trim());
        Repo.SetConfig("empresa_direccion", TxtDireccion.Text.Trim());
        Repo.SetConfig("empresa_comuna", TxtComuna.Text.Trim());
        Repo.SetConfig("empresa_telefono", TxtTelefono.Text.Trim());
        Repo.SetConfig("empresa_email", TxtEmail.Text.Trim());
        Repo.SetConfig("empresa_web", TxtWeb.Text.Trim());
        Repo.SetConfig("empresa_logo", TxtLogo.Text.Trim());
        Repo.SetConfig("presupuesto_validez", TxtValidez.Text.Trim());

        MessageBox.Show("Datos de la empresa guardados correctamente.", "Configuración",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BuscarLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar logo",
            Filter = "Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            TxtLogo.Text = dlg.FileName;
            ActualizarLogoPreview();
        }
    }

    private void AbrirCarpeta_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.DataDir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo abrir la carpeta:\n\n" + ex.Message, "Configuración",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Respaldar_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var ruta = Repo.BackupDatabase();
            MessageBox.Show("Respaldo creado correctamente:\n\n" + ruta, "Respaldo",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo crear el respaldo:\n\n" + ex.Message, "Respaldo",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Restaurar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar respaldo",
            Filter = "Base de datos VM Electric (*.db)|*.db|Todos los archivos (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        if (MessageBox.Show(
                "Se reemplazará la base de datos actual por el respaldo seleccionado.\n\n" +
                "Se perderán los cambios hechos después de ese respaldo. ¿Continuar?",
                "Restaurar respaldo", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            File.Copy(dlg.FileName, AppPaths.DbPath, true);
            foreach (var sufijo in new[] { "-wal", "-shm" })
            {
                var f = AppPaths.DbPath + sufijo;
                if (File.Exists(f)) File.Delete(f);
            }
            MessageBox.Show("Respaldo restaurado. Cierra y vuelve a abrir VM Electric para ver los datos restaurados.",
                "Restaurar respaldo", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo restaurar el respaldo:\n\n" + ex.Message, "Restaurar respaldo",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BorrarTodo_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                "¿Borrar TODOS los datos de este equipo?\n\n" +
                "Se eliminarán precios, APUs, clientes, presupuestos y catálogos instalados.",
                "Borrar todos los datos", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        if (MessageBox.Show("Esta acción no se puede deshacer. ¿Confirmas definitivamente?",
                "Borrar todos los datos", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        Repo.BorrarTodo();
        MessageBox.Show("Se eliminaron todos los datos. La aplicación está como nueva.",
            "Borrar todos los datos", MessageBoxButton.OK, MessageBoxImage.Information);
        RefreshData();
    }
}
