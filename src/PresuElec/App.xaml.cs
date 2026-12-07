using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using PresuElec.Data;
using PresuElec.Dialogs;
using PresuElec.Services;
using QuestPDF.Infrastructure;

namespace PresuElec;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // La ventana de activación se cierra antes de crear la ventana principal.
        // WPF la toma como MainWindow y, con los modos automáticos, cerraría la
        // aplicación justo después de activar. Usamos cierre explícito hasta
        // tener la ventana principal lista.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var culture = CultureInfo.GetCultureInfo("es-CL");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));

        // QuestPDF: licencia comunitaria (gratuita para empresas con ingresos bajo USD 1M).
        QuestPDF.Settings.License = LicenseType.Community;

        var esTest = e.Args.Any(a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
        string? testDir = null;
        if (esTest)
        {
            testDir = Path.Combine(Path.GetTempPath(), "presuelec_selftest_" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("PRESUELEC_DATA_DIR", testDir);
        }

        try
        {
            Db.Initialize();
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo inicializar la base de datos local:\n\n" + ex.Message,
                "VM Electric", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        if (esTest)
        {
            string log;
            try
            {
                log = SelfTest.Run(testDir!);
            }
            catch (Exception ex)
            {
                log = "FAIL excepción no controlada:\n" + ex;
            }

            var salida = Path.Combine(Path.GetTempPath(), "presuelec_selftest.log");
            File.WriteAllText(salida, log);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                MostrarError(ex);
        };

        // La edición cliente exige una activación válida para este equipo.
        // La edición vendedor no se activa: es la que emite las claves.
        if (!Edicion.EsVendedor)
        {
            var omitirActivacion = false;
#if DEBUG
            // Solo en desarrollo: permite capturar pantallas concretas sin activar.
            omitirActivacion = e.Args.Any(a => a.StartsWith("--view=", StringComparison.OrdinalIgnoreCase));
#endif
            if (!omitirActivacion && !LicenseService.EstaActivado())
            {
                var activacion = new ActivacionWindow();
                if (activacion.ShowDialog() != true)
                {
                    Shutdown();
                    return;
                }
            }
        }

        MainWindow win;
        try
        {
            win = new MainWindow();
        }
        catch (Exception ex)
        {
            MostrarError(ex);
            Shutdown(1);
            return;
        }
        MainWindow = win;

        var vistaArg = e.Args.FirstOrDefault(a => a.StartsWith("--view=", StringComparison.OrdinalIgnoreCase));
        if (vistaArg is not null)
        {
            var key = vistaArg["--view=".Length..];
            win.Loaded += (_, _) => win.Navigate(key);
        }

        win.Show();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
    }

    private void OnDispatcherUnhandled(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MostrarError(e.Exception);
        e.Handled = true;
    }

    private static void MostrarError(Exception ex)
    {
        MessageBox.Show(
            "Ocurrió un error inesperado. Tus datos están guardados en este PC.\n\n" + ex.Message,
            "VM Electric", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
