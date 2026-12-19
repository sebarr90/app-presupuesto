using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Views;

public class RecentItem
{
    public string Nombre { get; set; } = "";
    public string Cliente { get; set; } = "";
    public string TotalTexto { get; set; } = "";
    public string Detalle { get; set; } = "";
    public string Estado { get; set; } = "";
}

public partial class DashboardView : UserControl, IRefreshable
{
    public DashboardView()
    {
        InitializeComponent();
    }

    public void RefreshData()
    {
        TxtMateriales.Text = Repo.CountPrecios(TiposPrecio.Material).ToString("N0");
        TxtManoObra.Text = Repo.CountPrecios(TiposPrecio.ManoObra).ToString("N0");
        TxtEquipos.Text = Repo.CountPrecios(TiposPrecio.Equipo).ToString("N0");
        TxtApus.Text = Repo.Count("apus").ToString("N0");
        TxtClientes.Text = Repo.Count("clientes").ToString("N0");
        TxtCatalogos.Text = Repo.Count("catalogos").ToString("N0");

        var proyectos = Repo.GetProyectos();
        TxtProyectos.Text = proyectos.Count.ToString("N0");

        var clientes = Repo.GetClientes().ToDictionary(c => c.Id, c => c.Nombre);
        decimal totalGeneral = 0;
        var recents = new List<RecentItem>();

        foreach (var p in proyectos)
        {
            foreach (var item in Repo.GetProyectoItems(p.Id))
            {
                p.Items.Add(item);
                p.AttachItem(item);
            }
            p.Recalcular();
            totalGeneral += p.Total;

            if (recents.Count < 6)
            {
                recents.Add(new RecentItem
                {
                    Nombre = string.IsNullOrWhiteSpace(p.Nombre) ? "(Sin nombre)" : p.Nombre,
                    Cliente = p.ClienteId is int cid && clientes.TryGetValue(cid, out var cn) && !string.IsNullOrWhiteSpace(cn)
                        ? cn
                        : "Sin cliente asignado",
                    TotalTexto = Formato.Moneda(p.Total),
                    Detalle = p.Fecha,
                    Estado = p.Estado
                });
            }
        }

        TxtTotal.Text = Formato.Moneda(totalGeneral);
        Recents.ItemsSource = recents;
        EmptyRecent.Visibility = recents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Recents.Visibility = recents.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void NuevoPresupuesto_Click(object sender, RoutedEventArgs e) => Main?.AbrirNuevoPresupuesto();
    private void IrApu_Click(object sender, RoutedEventArgs e) => Main?.Navigate("apu");
    private void IrMateriales_Click(object sender, RoutedEventArgs e) => Main?.Navigate("materiales");
    private void IrCatalogos_Click(object sender, RoutedEventArgs e) => Main?.Navigate("catalogos");

    private void Demo_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                "Se agregarán materiales, mano de obra, equipos y APUs de ejemplo a tu base local. " +
                "No se borrará nada de lo que ya tengas.\n\n¿Continuar?",
                "Cargar datos de ejemplo", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var n = DemoDataService.Cargar();
        RefreshData();
        MessageBox.Show($"Datos de ejemplo cargados. Se agregaron {n} registros nuevos.",
            "Listo", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var ruta = Repo.BackupDatabase();
            var result = MessageBox.Show(
                "Respaldo creado correctamente:\n\n" + ruta + "\n\n¿Quieres abrir la carpeta?",
                "Respaldo", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (result == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{ruta}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo crear el respaldo:\n\n" + ex.Message, "Respaldo",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
