using System.IO;
using System.Text;
using System.Windows;
using PresuElec.Data;
using PresuElec.Models;
using PresuElec.Views;

namespace PresuElec.Services;

/// <summary>Pruebas automáticas del núcleo. Se ejecutan con el argumento --selftest.</summary>
public static class SelfTest
{
    public static string Run(string dir)
    {
        var sb = new StringBuilder();
        void Ok(string m) => sb.AppendLine("OK   " + m);
        void Fail(string m) => sb.AppendLine("FAIL " + m);
        void Check(bool cond, string m)
        {
            if (cond) Ok(m);
            else Fail(m);
        }

        // 1. Datos de ejemplo
        DemoDataService.Cargar();
        Repo.SetConfig("empresa_nombre", "Empresa de Prueba SpA");
        Repo.SetConfig("empresa_giro", "Instalaciones eléctricas");
        Repo.SetConfig("empresa_rut", "76.123.456-7");
        Repo.SetConfig("empresa_direccion", "Av. Siempre Viva 123");
        Repo.SetConfig("empresa_comuna", "Santiago");
        Repo.SetConfig("empresa_telefono", "+56 9 1234 5678");
        Repo.SetConfig("empresa_email", "contacto@empresa.cl");
        var precios = Repo.GetPrecios();
        var apus = Repo.GetApus();
        Check(precios.Count >= 20, $"datos de ejemplo: {precios.Count} precios, {apus.Count} APUs");
        Check(apus.Count >= 5, $"APUs de ejemplo: {apus.Count}");
        Check(Repo.GetConfig("empresa_giro") == "Instalaciones eléctricas", "datos de empresa para el PDF");

        // 2. Cálculo de APU
        var apu = apus.Count > 0 ? Repo.GetApu(apus[0].Id) : null;
        Check(apu is { CostoDirecto: > 0 }, $"cálculo APU: {apu?.Codigo} = {apu?.CostoDirecto:N0}");

        // 3. Cálculo de presupuesto
        var p = new Proyecto
        {
            Nombre = "Presupuesto de prueba", PctGg = 10, PctUtilidad = 15, PctIva = 19,
            ElaboradoPor = "Tester QA"
        };
        Repo.SaveProyecto(p);
        var item = new ProyectoItem
        {
            ProyectoId = p.Id,
            Descripcion = "Partida de prueba",
            Unidad = "UN",
            Cantidad = 2,
            PrecioUnitario = 1000
        };
        Repo.SaveProyectoItem(item);
        p.Items.Add(item);
        p.AttachItem(item);
        p.Recalcular();
        Check(p.CostoDirecto == 2000 && p.GastosGenerales == 200 && p.Utilidad == 330 &&
              p.Subtotal == 2530 && p.Iva == 480.7m && p.Total == 3010.7m,
            $"totales: CD {p.CostoDirecto} + GG {p.GastosGenerales} + UT {p.Utilidad} + IVA {p.Iva} = {p.Total}");

        // 4. Exportaciones
        var pdf = Path.Combine(dir, "prueba.pdf");
        var xlsx = Path.Combine(dir, "prueba.xlsx");
        var csv = Path.Combine(dir, "prueba.csv");
        ExportService.ExportPdf(p, "Cliente de prueba", pdf);
        ExportService.ExportExcel(p, "Cliente de prueba", xlsx);
        ExportService.ExportCsv(p, "Cliente de prueba", csv);
        Check(File.Exists(pdf) && new FileInfo(pdf).Length > 1000, $"export PDF ({new FileInfo(pdf).Length:N0} bytes)");
        Check(File.Exists(xlsx) && new FileInfo(xlsx).Length > 1000, $"export Excel ({new FileInfo(xlsx).Length:N0} bytes)");
        Check(File.Exists(csv) && new FileInfo(csv).Length > 100, $"export CSV ({new FileInfo(csv).Length:N0} bytes)");

        // 4b. Elaborado por (firma del presupuesto)
        var pFirma = Repo.GetProyectos().FirstOrDefault(x => x.Id == p.Id);
        Check(pFirma?.ElaboradoPor == "Tester QA", "elaborado por guardado y recuperado");

        // 5. Paquete de catálogo (crear, leer, clave incorrecta, importar)
        var pack = Path.Combine(dir, "catalogo.presuelec");
        const string clave = "CLAVE-TEST-1234";
        var meta = new PackMeta { Nombre = "Catálogo de prueba", Version = "1.0", Proveedor = "PresuElec" };
        CatalogPackService.CreatePack(pack, meta, clave, true, true, true, true);
        Check(File.Exists(pack), $"paquete creado ({new FileInfo(pack).Length:N0} bytes)");

        var leida = CatalogPackService.ReadMeta(pack);
        Check(leida.Nombre == meta.Nombre && leida.Precios == precios.Count && leida.Apus == apus.Count,
            $"metadatos del paquete: {leida.Precios} precios, {leida.Apus} APUs");

        var claveMalaRechazada = false;
        try { CatalogPackService.ImportPack(pack, "CLAVE-INCORRECTA"); }
        catch (InvalidOperationException) { claveMalaRechazada = true; }
        Check(claveMalaRechazada, "clave incorrecta rechazada");

        var clientesAntes = Repo.Count("clientes");
        var proyectosAntes = Repo.Count("proyectos");
        Repo.BorrarTodo();
        var r = CatalogPackService.ImportPack(pack, clave);
        var precios2 = Repo.GetPrecios();
        var apus2 = Repo.GetApus();
        Check(precios2.Count == precios.Count && apus2.Count == apus.Count,
            $"importación del paquete: {r.PreciosImportados} precios, {r.ApusImportados} APUs");
        Check(Repo.Count("clientes") == 0 && Repo.Count("proyectos") == 0,
            $"el paquete no incluye clientes ni proyectos (antes {clientesAntes}/{proyectosAntes}, ahora 0/0)");

        var apu2 = apus2.Count > 0 ? Repo.GetApu(apus2[0].Id) : null;
        Check(apu2 is { Detalles.Count: > 0 }, "los APUs importados conservan sus insumos");

        // 6. Actualización de registros
        var pr = Repo.GetPrecios().First();
        pr.Nombre += " (editado)";
        Repo.SavePrecio(pr);
        var pr2 = Repo.GetPrecio(pr.Id);
        Check(pr2?.Nombre == pr.Nombre, "actualización de precio por id");

        // 7. Respaldo
        var backup = Repo.BackupDatabase();
        Check(File.Exists(backup), "respaldo de base de datos");

        // 8. Vistas (parseo XAML + navegación + carga de datos)
        try
        {
            var main = new MainWindow();
            Ok("ventana principal creada");

            foreach (var seccion in new[]
                     {
                         "inicio", "presupuestos", "apu", "materiales", "mano_obra",
                         "equipos", "clientes", "catalogos", "licencia", "config"
                     })
            {
                main.Navigate(seccion);
                Ok($"vista {seccion} cargada");
            }

            var catalogoView = new CatalogosView();
            Check(catalogoView.CardCrear.Visibility ==
                  (Edicion.EsVendedor ? Visibility.Visible : Visibility.Collapsed),
                $"edición {Edicion.Nombre}: creación de catálogos {(Edicion.EsVendedor ? "habilitada" : "oculta")}");
        }
        catch (Exception ex)
        {
            Fail("vistas: " + ex.Message);
        }

        // 9. Licencias de activación (registro del vendedor)
        try
        {
            var lic = new Licencia { Cliente = "Cliente de prueba", MaxEquipos = 2 };
            Repo.SaveLicencia(lic);
            Check(lic.Id > 0 && lic.Codigo.StartsWith("LIC-"), $"licencia creada: {lic.Codigo}");

            var a1 = Repo.RegistrarActivacion(lic.Id, "ABCD-0000-1111-2222", "PC oficina");
            var a2 = Repo.RegistrarActivacion(lic.Id, "1111-2222-3333-4444", "PC terreno");
            Check(a1.Slot == 1 && a2.Slot == 2, $"activaciones registradas: posiciones {a1.Slot} y {a2.Slot}");

            var terceroRechazado = false;
            try { Repo.RegistrarActivacion(lic.Id, "9999-8888-7777-6666"); }
            catch (InvalidOperationException) { terceroRechazado = true; }
            Check(terceroRechazado, "máximo de 2 equipos respetado");

            var duplicadoRechazado = false;
            try { Repo.RegistrarActivacion(lic.Id, "ABCD-0000-1111-2222"); }
            catch (InvalidOperationException) { duplicadoRechazado = true; }
            Check(duplicadoRechazado, "equipo duplicado rechazado");

            var licRecargada = Repo.GetLicencia(lic.Id);
            Check(licRecargada is { EquiposActivos: 2, TieneCupo: false },
                $"cupo de la licencia: {licRecargada?.UsoEquipos}");

            Repo.DeleteActivacion(a1.Id);
            var a3 = Repo.RegistrarActivacion(lic.Id, "9999-8888-7777-6666", "reemplazo");
            Check(a3.Slot == 3, $"liberar equipo permite activar otro (posición {a3.Slot})");

            Check(LicenseService.EsCodigoEquipoValido(LicenseService.CodigoEquipo()),
                $"código de equipo: {LicenseService.CodigoEquipo()}");
            Check(LicenseService.VerificarToken("no.es.un.token") is null,
                "clave de activación inválida rechazada");

            if (LicenseService.HayClaveVendedor)
            {
                var token = LicenseService.GenerarClaveActivacion(licRecargada!, "ABCD-0000-1111-2222", 1);
                var verificada = LicenseService.VerificarToken(token);
                Check(verificada is { } v && v.LicenciaId == lic.Codigo && v.Cliente == lic.Cliente,
                    "firma y verificación de la clave de activación");
                Check(verificada?.EquipoCodigo == "ABCD-0000-1111-2222", "la clave conserva el equipo de destino");

                var alterada = token[..^4] + (token[^4] == 'A' ? "BBBB" : "AAAA");
                Check(LicenseService.VerificarToken(alterada) is null, "clave alterada rechazada");

                var tokenLocal = LicenseService.GenerarClaveActivacion(
                    licRecargada!, LicenseService.CodigoEquipo(), 1);
                LicenseService.GuardarActivacion(tokenLocal);
                Check(LicenseService.EstaActivado(), "activación local guardada y verificada");
                LicenseService.BorrarActivacionLocal();
                Check(!LicenseService.EstaActivado(), "activación local eliminada");

                // Copiar la carpeta o la licencia a otro PC: la clave es válida,
                // pero está firmada para otro código de equipo y debe rechazarse.
                var tokenOtroEquipo = LicenseService.GenerarClaveActivacion(
                    licRecargada!, "ABCD-0000-1111-2222", 2);
                var otroEquipoRechazado = false;
                try { LicenseService.GuardarActivacion(tokenOtroEquipo); }
                catch (InvalidOperationException) { otroEquipoRechazado = true; }
                Check(otroEquipoRechazado && !LicenseService.EstaActivado(),
                    "clave de otro equipo no activa este PC");
            }
            else
            {
                Check(!LicenseService.HayClaveVendedor,
                    "edición cliente sin clave privada del vendedor");
            }

            Repo.DeleteLicencia(lic.Id);
            Check(Repo.GetLicencia(lic.Id) is null, "licencia y activaciones eliminadas");
        }
        catch (Exception ex)
        {
            Fail("licencias: " + ex.Message);
        }

        sb.AppendLine();
        sb.AppendLine(sb.ToString().Contains("FAIL") ? "RESULTADO: HAY FALLAS" : "RESULTADO: TODO OK");
        return sb.ToString();
    }
}
