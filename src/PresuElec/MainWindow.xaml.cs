using System.Windows;
using System.Windows.Controls;
using PresuElec.Models;
using PresuElec.Services;
using PresuElec.Views;

namespace PresuElec;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, FrameworkElement> _views = new();
    private string _current = "";

    private readonly Dictionary<string, (string titulo, string subtitulo)> _meta = new()
    {
        ["inicio"] = ("Inicio", "Resumen de tu catálogo y de tus presupuestos"),
        ["presupuestos"] = ("Presupuestos", "Crea, edita y exporta tus presupuestos de instalaciones eléctricas"),
        ["apu"] = ("Análisis de precios unitarios (APU)", "Define el costo unitario de cada partida con materiales, mano de obra y equipos"),
        ["materiales"] = ("Materiales", "Tu base de precios de materiales, 100% local"),
        ["mano_obra"] = ("Mano de obra", "Costos por hora y especialidad"),
        ["equipos"] = ("Equipos y herramientas", "Costos de uso de equipos y herramientas"),
        ["clientes"] = ("Clientes", "Datos guardados únicamente en este PC"),
        ["catalogos"] = ("Catálogos y licencias", "Importa catálogos de precios o crea paquetes para vender"),
        ["licencia"] = ("Mi licencia", "Estado de activación de este equipo"),
        ["config"] = ("Configuración", "Datos de tu empresa, respaldos y privacidad"),
    };

    public MainWindow()
    {
        InitializeComponent();
        if (Edicion.EsVendedor)
        {
            Title += " — Edición vendedor";
            NavLicencia.Content = "Licencias de clientes";
        }
        Loaded += (_, _) => Navigate("inicio");
        Closing += (_, _) => GuardarVistaActual();
    }

    private void GuardarVistaActual()
    {
        if (!_views.TryGetValue(_current, out var actual)) return;
        if (actual is PresupuestosView pv) pv.GuardarPendiente();
        else if (actual is ApusView av) av.GuardarPendiente();
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.CommandParameter is string key)
            Navigate(key);
    }

    public void Navigate(string key)
    {
        if (_current == key)
        {
            GuardarVistaActual();
            if (_views.TryGetValue(key, out var actual) && actual is IRefreshable rr) rr.RefreshData();
            return;
        }

        GuardarVistaActual();

        if (!_views.TryGetValue(key, out var view))
        {
            view = key switch
            {
                "inicio" => new DashboardView(),
                "presupuestos" => new PresupuestosView(),
                "apu" => new ApusView(),
                "materiales" => new PreciosView(TiposPrecio.Material),
                "mano_obra" => new PreciosView(TiposPrecio.ManoObra),
                "equipos" => new PreciosView(TiposPrecio.Equipo),
                "clientes" => new ClientesView(),
                "catalogos" => new CatalogosView(),
                "licencia" => Edicion.EsVendedor ? new LicenciasView() : new MiLicenciaView(),
                "config" => new ConfigView(),
                _ => new DashboardView()
            };
            _views[key] = view;
        }

        ContentHost.Content = view;
        _current = key;

        if (view is IRefreshable r) r.RefreshData();

        if (_meta.TryGetValue(key, out var m))
        {
            TituloPagina.Text = m.titulo;
            SubtituloPagina.Text = m.subtitulo;
        }

        if (key == "catalogos" && !Edicion.EsVendedor)
            SubtituloPagina.Text = "Importa los catálogos de precios que hayas adquirido";

        if (key == "licencia" && Edicion.EsVendedor)
        {
            TituloPagina.Text = "Licencias de clientes";
            SubtituloPagina.Text = "Genera claves de activación y controla los equipos de cada cliente";
        }

        var botones = new[]
        {
            (NavInicio, "inicio"), (NavPresupuestos, "presupuestos"), (NavApus, "apu"),
            (NavMateriales, "materiales"), (NavManoObra, "mano_obra"), (NavEquipos, "equipos"),
            (NavClientes, "clientes"), (NavCatalogos, "catalogos"), (NavLicencia, "licencia"),
            (NavConfig, "config")
        };
        foreach (var (btn, k) in botones)
            btn.Tag = k == key ? "active" : "";
    }

    private void NuevoPresupuesto_Click(object sender, RoutedEventArgs e) => AbrirNuevoPresupuesto();

    public void AbrirNuevoPresupuesto()
    {
        Navigate("presupuestos");
        if (_views.TryGetValue("presupuestos", out var v) && v is PresupuestosView pv)
            pv.NuevoProyecto();
    }
}
