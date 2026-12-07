using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Services;

public static class DemoDataService
{
    public static int Cargar()
    {
        var agregados = 0;

        PrecioItem Add(string tipo, string codigo, string nombre, string categoria, string unidad, decimal precio)
        {
            var existente = Repo.FindPrecioByCodigo(tipo, codigo);
            if (existente is not null) return existente;
            var p = new PrecioItem
            {
                Tipo = tipo,
                Codigo = codigo,
                Nombre = nombre,
                Categoria = categoria,
                Unidad = unidad,
                Precio = precio
            };
            Repo.SavePrecio(p);
            agregados++;
            return p;
        }

        var cable15 = Add(TiposPrecio.Material, "MAT-001", "Cable THHN 1,5 mm²", "Cables", "M", 620);
        var cable25 = Add(TiposPrecio.Material, "MAT-002", "Cable THHN 2,5 mm²", "Cables", "M", 850);
        var cable4 = Add(TiposPrecio.Material, "MAT-003", "Cable THHN 4 mm²", "Cables", "M", 1350);
        var tierra = Add(TiposPrecio.Material, "MAT-004", "Cable de tierra 2,5 mm²", "Cables", "M", 700);
        var tubo = Add(TiposPrecio.Material, "MAT-005", "Tubo conduit PVC 20 mm", "Canalización", "M", 900);
        var emt = Add(TiposPrecio.Material, "MAT-006", "Tubería EMT 20 mm", "Canalización", "M", 2800);
        var cajaRect = Add(TiposPrecio.Material, "MAT-007", "Caja rectangular 4x2", "Cajas", "UN", 1200);
        var cajaOct = Add(TiposPrecio.Material, "MAT-008", "Caja octogonal", "Cajas", "UN", 1500);
        var interruptor = Add(TiposPrecio.Material, "MAT-009", "Interruptor 9/32", "Artefactos", "UN", 3500);
        var enchufe = Add(TiposPrecio.Material, "MAT-010", "Enchufe doble 10 A", "Artefactos", "UN", 4200);
        var tablero = Add(TiposPrecio.Material, "MAT-011", "Tablero eléctrico 12 circuitos", "Tableros", "UN", 35000);
        var automatico = Add(TiposPrecio.Material, "MAT-012", "Automático 16 A", "Protecciones", "UN", 6500);
        var diferencial = Add(TiposPrecio.Material, "MAT-013", "Diferencial 2x25 A 30 mA", "Protecciones", "UN", 28000);
        var panel = Add(TiposPrecio.Material, "MAT-014", "Luminaria LED panel 18 W", "Iluminación", "UN", 9500);
        var foco = Add(TiposPrecio.Material, "MAT-015", "Foco LED 9 W", "Iluminación", "UN", 2500);

        var electricista = Add(TiposPrecio.ManoObra, "MO-001", "Electricista instalador", "Electricista", "HR", 18000);
        var ayudante = Add(TiposPrecio.ManoObra, "MO-002", "Ayudante electricista", "Ayudante", "HR", 10000);
        var maestro = Add(TiposPrecio.ManoObra, "MO-003", "Maestro electricista", "Maestro", "HR", 25000);

        var escalera = Add(TiposPrecio.Equipo, "EQ-001", "Escalera telescópica", "Acceso", "DÍA", 15000);
        var taladro = Add(TiposPrecio.Equipo, "EQ-002", "Taladro percutor", "Herramientas", "DÍA", 12000);
        var multimetro = Add(TiposPrecio.Equipo, "EQ-003", "Multímetro", "Instrumentos", "DÍA", 5000);

        int AddApu(string codigo, string nombre, string unidad, string descripcion,
            decimal pctHerramienta, decimal pctDesperdicio,
            params (PrecioItem p, decimal cant)[] detalles)
        {
            var existente = Repo.GetApus().FirstOrDefault(a =>
                string.Equals(a.Codigo, codigo, StringComparison.OrdinalIgnoreCase));
            if (existente is not null) return existente.Id;

            var apu = new Apu
            {
                Codigo = codigo,
                Nombre = nombre,
                Unidad = unidad,
                Descripcion = descripcion,
                PctHerramienta = pctHerramienta,
                PctDesperdicio = pctDesperdicio
            };
            Repo.SaveApu(apu);
            foreach (var (p, cant) in detalles)
            {
                Repo.SaveApuDetalle(new ApuDetalle
                {
                    ApuId = apu.Id,
                    Tipo = p.Tipo,
                    PrecioId = p.Id,
                    Codigo = p.Codigo,
                    Nombre = p.Nombre,
                    Unidad = p.Unidad,
                    Cantidad = cant,
                    PrecioUnitario = p.Precio
                });
            }
            agregados++;
            return apu.Id;
        }

        AddApu("APU-001", "Punto de iluminación simple", "UN",
            "Punto de iluminación con interruptor, canalización y foco LED.",
            5, 5,
            (cable15, 12), (tubo, 6), (cajaOct, 1), (interruptor, 1), (foco, 1),
            (electricista, 1.5m), (ayudante, 1m));

        AddApu("APU-002", "Punto de enchufe doble", "UN",
            "Punto de enchufe doble 10 A con canalización.",
            5, 5,
            (cable25, 10), (tubo, 5), (cajaRect, 1), (enchufe, 1),
            (electricista, 1.5m), (ayudante, 1m));

        AddApu("APU-003", "Instalación de tablero 12 circuitos", "UN",
            "Montaje de tablero con protecciones y alimentación.",
            5, 3,
            (tablero, 1), (automatico, 8), (diferencial, 1), (cable4, 10), (tierra, 10),
            (maestro, 2m), (electricista, 6m), (ayudante, 4m));

        AddApu("APU-004", "Canalización EMT 20 mm", "ML",
            "Canalización metálica EMT de 20 mm por metro lineal.",
            5, 5,
            (emt, 1), (cajaRect, 0.1m), (electricista, 0.3m), (ayudante, 0.2m));

        AddApu("APU-005", "Luminaria LED panel 18 W", "UN",
            "Instalación y conexión de luminaria LED panel.",
            5, 0,
            (panel, 1), (cable15, 3), (electricista, 0.75m), (ayudante, 0.5m));

        _ = escalera; _ = taladro; _ = multimetro;

        return agregados;
    }
}
