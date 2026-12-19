using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Views;

public partial class CatalogosView : UserControl, IRefreshable
{
    private readonly ObservableCollection<Catalogo> _catalogos = new();
    private string? _packPath;

    public CatalogosView()
    {
        InitializeComponent();
        Grid.ItemsSource = _catalogos;
        AplicarEdicion();
    }

    private void AplicarEdicion()
    {
        if (Edicion.EsVendedor) return;

        // Edición cliente: solo importar catálogos, sin creación de paquetes.
        CardCrear.Visibility = Visibility.Collapsed;
        ColCrear.Width = new GridLength(0);
        System.Windows.Controls.Grid.SetColumnSpan(CardImportar, 2);
        CardImportar.Margin = new Thickness(0);
        CardInfoVenta.Visibility = Visibility.Collapsed;
        LblSinCatalogos.Text =
            "Aún no has instalado catálogos. Importa uno con la clave de licencia que te entregó el proveedor.";
    }

    public void RefreshData()
    {
        _catalogos.Clear();
        foreach (var c in Repo.GetCatalogos())
            _catalogos.Add(c);

        var vacio = _catalogos.Count == 0;
        LblSinCatalogos.Visibility = vacio ? Visibility.Visible : Visibility.Collapsed;
        Grid.Visibility = vacio ? Visibility.Collapsed : Visibility.Visible;
        Grid.SelectedItem = null;
        BtnQuitar.IsEnabled = false;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => BtnQuitar.IsEnabled = Grid.SelectedItem is Catalogo;

    private void Seleccionar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar catálogo VM Electric",
            Filter = "Catálogo VM Electric (*.presuelec)|*.presuelec|Todos los archivos (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var meta = CatalogPackService.ReadMeta(dlg.FileName);
            _packPath = dlg.FileName;
            LblPreviewNombre.Text = string.IsNullOrWhiteSpace(meta.Nombre) ? "(Sin nombre)" : meta.Nombre;
            LblPreviewProveedor.Text = $"Proveedor: {(string.IsNullOrWhiteSpace(meta.Proveedor) ? "—" : meta.Proveedor)}  ·  Versión {meta.Version}";
            LblPreviewDescripcion.Text = meta.Descripcion;
            LblPreviewContenido.Text = $"{meta.Precios} precios · {meta.Apus} APUs  ·  Creado {meta.Creado}";
            PnlPreview.Visibility = Visibility.Visible;
            TxtClaveImport.Focus();
        }
        catch (Exception ex)
        {
            _packPath = null;
            PnlPreview.Visibility = Visibility.Collapsed;
            MessageBox.Show("No se pudo leer el archivo:\n\n" + ex.Message, "Catálogo no válido",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Importar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_packPath))
        {
            MessageBox.Show("Primero selecciona el archivo .presuelec del catálogo.", "Importar catálogo",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var clave = TxtClaveImport.Text.Trim();
        if (clave.Length == 0)
        {
            MessageBox.Show("Ingresa la clave de licencia que te entregó el proveedor.", "Importar catálogo",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var r = CatalogPackService.ImportPack(_packPath, clave);
            MessageBox.Show(
                "Catálogo importado correctamente.\n\n" +
                $"Precios nuevos: {r.PreciosImportados}\n" +
                $"Precios ya existentes (omitidos): {r.PreciosOmitidos}\n" +
                $"APUs nuevos: {r.ApusImportados}\n" +
                $"APUs ya existentes (omitidos): {r.ApusOmitidos}",
                "Importar catálogo", MessageBoxButton.OK, MessageBoxImage.Information);

            _packPath = null;
            PnlPreview.Visibility = Visibility.Collapsed;
            TxtClaveImport.Clear();
            RefreshData();
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo importar el catálogo:\n\n" + ex.Message, "Importar catálogo",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void GenerarClave_Click(object sender, RoutedEventArgs e)
        => TxtClaveVenta.Text = CatalogPackService.GenerarClave();

    private void Crear_Click(object sender, RoutedEventArgs e)
    {
        var nombre = TxtNombreVenta.Text.Trim();
        if (nombre.Length == 0)
        {
            MessageBox.Show("Escribe un nombre para el catálogo.", "Crear paquete",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var clave = TxtClaveVenta.Text.Trim();
        if (clave.Length < 4)
        {
            MessageBox.Show("Define una clave de licencia de al menos 4 caracteres, o usa «Generar».",
                "Crear paquete", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var incluyeMateriales = ChkMateriales.IsChecked == true;
        var incluyeManoObra = ChkManoObra.IsChecked == true;
        var incluyeEquipos = ChkEquipos.IsChecked == true;
        var incluyeApus = ChkApus.IsChecked == true;
        if (!incluyeMateriales && !incluyeManoObra && !incluyeEquipos && !incluyeApus)
        {
            MessageBox.Show("Selecciona al menos un tipo de contenido para el paquete.", "Crear paquete",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "Guardar paquete de catálogo",
            Filter = "Catálogo VM Electric (*.presuelec)|*.presuelec",
            FileName = Limpio(nombre) + ".presuelec"
        };
        if (dlg.ShowDialog() != true) return;

        var meta = new PackMeta
        {
            Nombre = nombre,
            Version = string.IsNullOrWhiteSpace(TxtVersionVenta.Text) ? "1.0" : TxtVersionVenta.Text.Trim(),
            Proveedor = TxtProveedorVenta.Text.Trim(),
            Descripcion = TxtDescripcionVenta.Text.Trim()
        };

        try
        {
            CatalogPackService.CreatePack(dlg.FileName, meta, clave,
                incluyeMateriales, incluyeManoObra, incluyeEquipos, incluyeApus);

            MessageBox.Show(
                "Paquete creado correctamente.\n\n" +
                $"Archivo: {dlg.FileName}\n" +
                $"Contenido: {meta.Precios} precios · {meta.Apus} APUs\n\n" +
                "Guarda la clave de licencia y entrégasela al comprador después del pago. " +
                "Sin esa clave el catálogo no se puede importar.",
                "Paquete creado", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo crear el paquete:\n\n" + ex.Message, "Crear paquete",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Catalogo c)
        {
            MessageBox.Show("Selecciona un catálogo de la lista.", "Quitar catálogo",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"¿Quitar el catálogo \"{c.Nombre}\"?\n\n" +
                $"También se eliminarán {c.PreciosImportados} precios y {c.ApusImportados} APUs importados desde este catálogo. " +
                "Esta acción no se puede deshacer.",
                "Quitar catálogo", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        Repo.DeleteCatalogo(c.Id, true);
        RefreshData();
    }

    private static string Limpio(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return string.IsNullOrWhiteSpace(s) ? "catalogo" : s.Trim();
    }
}
