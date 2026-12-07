using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using PresuElec.Services;

namespace PresuElec.Models;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    protected void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class TiposPrecio
{
    public const string Material = "material";
    public const string ManoObra = "mano_obra";
    public const string Equipo = "equipo";

    public static string Etiqueta(string tipo) => tipo switch
    {
        Material => "Material",
        ManoObra => "Mano de obra",
        Equipo => "Equipo",
        _ => tipo
    };

    public static string EtiquetaPlural(string tipo) => tipo switch
    {
        Material => "Materiales",
        ManoObra => "Mano de obra",
        Equipo => "Equipos",
        _ => tipo
    };
}

/// <summary>Un ítem de precio: material, mano de obra o equipo.</summary>
public class PrecioItem : ObservableObject
{
    private int _id;
    private string _tipo = TiposPrecio.Material;
    private string _codigo = "";
    private string _nombre = "";
    private string _categoria = "";
    private string _unidad = "UN";
    private decimal _precio;
    private string _notas = "";
    private string _actualizado = "";
    private int? _origenCatalogoId;

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Tipo { get => _tipo; set { if (Set(ref _tipo, value)) Raise(nameof(TipoEtiqueta)); } }
    public string Codigo { get => _codigo; set => Set(ref _codigo, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public string Categoria { get => _categoria; set => Set(ref _categoria, value); }
    public string Unidad { get => _unidad; set => Set(ref _unidad, value); }
    public decimal Precio { get => _precio; set => Set(ref _precio, value); }
    public string Notas { get => _notas; set => Set(ref _notas, value); }
    public string Actualizado { get => _actualizado; set => Set(ref _actualizado, value); }
    public int? OrigenCatalogoId { get => _origenCatalogoId; set => Set(ref _origenCatalogoId, value); }

    public string TipoEtiqueta => TiposPrecio.Etiqueta(Tipo);
}

public class ApuDetalle : ObservableObject
{
    private int _id;
    private int _apuId;
    private string _tipo = TiposPrecio.Material;
    private int? _precioId;
    private string _codigo = "";
    private string _nombre = "";
    private string _unidad = "UN";
    private decimal _cantidad = 1;
    private decimal _precioUnitario;

    public int Id { get => _id; set => Set(ref _id, value); }
    public int ApuId { get => _apuId; set => Set(ref _apuId, value); }
    public string Tipo { get => _tipo; set { if (Set(ref _tipo, value)) Raise(nameof(TipoEtiqueta)); } }
    public int? PrecioId { get => _precioId; set => Set(ref _precioId, value); }
    public string Codigo { get => _codigo; set => Set(ref _codigo, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public string Unidad { get => _unidad; set => Set(ref _unidad, value); }
    public decimal Cantidad { get => _cantidad; set { if (Set(ref _cantidad, value)) Raise(nameof(Subtotal)); } }
    public decimal PrecioUnitario { get => _precioUnitario; set { if (Set(ref _precioUnitario, value)) Raise(nameof(Subtotal)); } }

    public string TipoEtiqueta => TiposPrecio.Etiqueta(Tipo);
    public decimal Subtotal => Math.Round(Cantidad * PrecioUnitario, 2);
}

public class Apu : ObservableObject
{
    private int _id;
    private string _codigo = "";
    private string _nombre = "";
    private string _unidad = "UN";
    private string _descripcion = "";
    private decimal _pctHerramienta;
    private decimal _pctDesperdicio;
    private string _notas = "";
    private string _actualizado = "";
    private int? _origenCatalogoId;

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Codigo { get => _codigo; set => Set(ref _codigo, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public string Unidad { get => _unidad; set => Set(ref _unidad, value); }
    public string Descripcion { get => _descripcion; set => Set(ref _descripcion, value); }
    public decimal PctHerramienta { get => _pctHerramienta; set { if (Set(ref _pctHerramienta, value)) Recalcular(); } }
    public decimal PctDesperdicio { get => _pctDesperdicio; set { if (Set(ref _pctDesperdicio, value)) Recalcular(); } }
    public string Notas { get => _notas; set => Set(ref _notas, value); }
    public string Actualizado { get => _actualizado; set => Set(ref _actualizado, value); }
    public int? OrigenCatalogoId { get => _origenCatalogoId; set => Set(ref _origenCatalogoId, value); }

    public ObservableCollection<ApuDetalle> Detalles { get; } = new();

    private decimal _costoMaterial;
    private decimal _costoManoObra;
    private decimal _costoEquipo;
    private decimal _herramienta;
    private decimal _desperdicio;
    private decimal _costoDirecto;

    public decimal CostoMaterial { get => _costoMaterial; private set => Set(ref _costoMaterial, value); }
    public decimal CostoManoObra { get => _costoManoObra; private set => Set(ref _costoManoObra, value); }
    public decimal CostoEquipo { get => _costoEquipo; private set => Set(ref _costoEquipo, value); }
    public decimal Herramienta { get => _herramienta; private set => Set(ref _herramienta, value); }
    public decimal Desperdicio { get => _desperdicio; private set => Set(ref _desperdicio, value); }
    public decimal CostoDirecto { get => _costoDirecto; private set => Set(ref _costoDirecto, value); }

    public void AttachDetalle(ApuDetalle d)
    {
        d.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ApuDetalle.Cantidad) or nameof(ApuDetalle.PrecioUnitario))
                Recalcular();
        };
        Recalcular();
    }

    public void Recalcular()
    {
        CostoMaterial = Detalles.Where(d => d.Tipo == TiposPrecio.Material).Sum(d => d.Subtotal);
        CostoManoObra = Detalles.Where(d => d.Tipo == TiposPrecio.ManoObra).Sum(d => d.Subtotal);
        CostoEquipo = Detalles.Where(d => d.Tipo == TiposPrecio.Equipo).Sum(d => d.Subtotal);
        Desperdicio = Math.Round(CostoMaterial * PctDesperdicio / 100m, 2);
        Herramienta = Math.Round(CostoManoObra * PctHerramienta / 100m, 2);
        CostoDirecto = Math.Round(CostoMaterial + Desperdicio + CostoManoObra + Herramienta + CostoEquipo, 2);
    }
}

public class Cliente : ObservableObject
{
    private int _id;
    private string _nombre = "";
    private string _telefono = "";
    private string _email = "";
    private string _direccion = "";
    private string _comuna = "";
    private string _notas = "";

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public string Telefono { get => _telefono; set => Set(ref _telefono, value); }
    public string Email { get => _email; set => Set(ref _email, value); }
    public string Direccion { get => _direccion; set => Set(ref _direccion, value); }
    public string Comuna { get => _comuna; set => Set(ref _comuna, value); }
    public string Notas { get => _notas; set => Set(ref _notas, value); }

    public override string ToString() => string.IsNullOrWhiteSpace(Nombre) ? "(Sin nombre)" : Nombre;
}

public class ProyectoItem : ObservableObject
{
    private int _id;
    private int _proyectoId;
    private int _orden;
    private string _codigo = "";
    private string _descripcion = "";
    private string _unidad = "UN";
    private decimal _cantidad = 1;
    private decimal _precioUnitario;
    private int? _apuId;

    public int Id { get => _id; set => Set(ref _id, value); }
    public int ProyectoId { get => _proyectoId; set => Set(ref _proyectoId, value); }
    public int Orden { get => _orden; set => Set(ref _orden, value); }
    public string Codigo { get => _codigo; set => Set(ref _codigo, value); }
    public string Descripcion { get => _descripcion; set => Set(ref _descripcion, value); }
    public string Unidad { get => _unidad; set => Set(ref _unidad, value); }
    public decimal Cantidad { get => _cantidad; set { if (Set(ref _cantidad, value)) Raise(nameof(Subtotal)); } }
    public decimal PrecioUnitario { get => _precioUnitario; set { if (Set(ref _precioUnitario, value)) Raise(nameof(Subtotal)); } }
    public int? ApuId { get => _apuId; set => Set(ref _apuId, value); }

    public decimal Subtotal => Math.Round(Cantidad * PrecioUnitario, 2);
}

public class Proyecto : ObservableObject
{
    private int _id;
    private string _nombre = "";
    private int? _clienteId;
    private string _direccion = "";
    private string _comuna = "";
    private string _fecha = DateTime.Today.ToString("yyyy-MM-dd");
    private string _estado = "Borrador";
    private decimal _pctGg;
    private decimal _pctUtilidad;
    private decimal _pctIva = 19;
    private string _notas = "";
    private string _elaboradoPor = "";

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public int? ClienteId { get => _clienteId; set => Set(ref _clienteId, value); }
    public string Direccion { get => _direccion; set => Set(ref _direccion, value); }
    public string Comuna { get => _comuna; set => Set(ref _comuna, value); }
    public string Fecha { get => _fecha; set => Set(ref _fecha, value); }
    public string Estado { get => _estado; set => Set(ref _estado, value); }
    public decimal PctGg { get => _pctGg; set { if (Set(ref _pctGg, value)) Recalcular(); } }
    public decimal PctUtilidad { get => _pctUtilidad; set { if (Set(ref _pctUtilidad, value)) Recalcular(); } }
    public decimal PctIva { get => _pctIva; set { if (Set(ref _pctIva, value)) Recalcular(); } }
    public string Notas { get => _notas; set => Set(ref _notas, value); }
    /// <summary>Nombre de quien elaboró el presupuesto; se imprime en la firma del PDF.</summary>
    public string ElaboradoPor { get => _elaboradoPor; set => Set(ref _elaboradoPor, value); }

    public ObservableCollection<ProyectoItem> Items { get; } = new();

    private string _clienteNombre = "";
    public string ClienteNombre { get => _clienteNombre; set => Set(ref _clienteNombre, value); }

    private decimal _costoDirecto;
    private decimal _gastosGenerales;
    private decimal _utilidad;
    private decimal _subtotal;
    private decimal _iva;
    private decimal _total;

    public decimal CostoDirecto { get => _costoDirecto; private set => Set(ref _costoDirecto, value); }
    public decimal GastosGenerales { get => _gastosGenerales; private set => Set(ref _gastosGenerales, value); }
    public decimal Utilidad { get => _utilidad; private set => Set(ref _utilidad, value); }
    public decimal Subtotal { get => _subtotal; private set => Set(ref _subtotal, value); }
    public decimal Iva { get => _iva; private set => Set(ref _iva, value); }
    public decimal Total { get => _total; private set => Set(ref _total, value); }

    public void AttachItem(ProyectoItem item)
    {
        item.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ProyectoItem.Cantidad) or nameof(ProyectoItem.PrecioUnitario))
                Recalcular();
        };
        Recalcular();
    }

    public void Recalcular()
    {
        CostoDirecto = Math.Round(Items.Sum(i => i.Subtotal), 2);
        GastosGenerales = Math.Round(CostoDirecto * PctGg / 100m, 2);
        Utilidad = Math.Round((CostoDirecto + GastosGenerales) * PctUtilidad / 100m, 2);
        Subtotal = Math.Round(CostoDirecto + GastosGenerales + Utilidad, 2);
        Iva = Math.Round(Subtotal * PctIva / 100m, 2);
        Total = Math.Round(Subtotal + Iva, 2);
    }
}

public class Catalogo : ObservableObject
{
    private int _id;
    private string _nombre = "";
    private string _version = "";
    private string _proveedor = "";
    private string _descripcion = "";
    private string _licencia = "";
    private string _fechaInstalacion = "";
    private int _preciosImportados;
    private int _apusImportados;

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Nombre { get => _nombre; set => Set(ref _nombre, value); }
    public string Version { get => _version; set => Set(ref _version, value); }
    public string Proveedor { get => _proveedor; set => Set(ref _proveedor, value); }
    public string Descripcion { get => _descripcion; set => Set(ref _descripcion, value); }
    public string Licencia { get => _licencia; set => Set(ref _licencia, value); }
    public string FechaInstalacion { get => _fechaInstalacion; set => Set(ref _fechaInstalacion, value); }
    public int PreciosImportados { get => _preciosImportados; set => Set(ref _preciosImportados, value); }
    public int ApusImportados { get => _apusImportados; set => Set(ref _apusImportados, value); }

    public string Resumen => $"{PreciosImportados} precios · {ApusImportados} APUs";

    public string LicenciaMask => string.IsNullOrWhiteSpace(Licencia)
        ? ""
        : Licencia.Length <= 6 ? "••••" : Licencia[..4] + "••••" + Licencia[^2..];
}

// ---------------- Licencias de activación (registro del vendedor) ----------------

/// <summary>Licencia emitida por el vendedor para un cliente.</summary>
public class Licencia : ObservableObject
{
    private int _id;
    private string _codigo = "";
    private string _cliente = "";
    private string _contacto = "";
    private int _maxEquipos = 2;
    private string _fechaCreacion = "";
    private string _notas = "";
    private int _equiposActivos;

    public int Id { get => _id; set => Set(ref _id, value); }
    public string Codigo { get => _codigo; set => Set(ref _codigo, value); }
    public string Cliente { get => _cliente; set => Set(ref _cliente, value); }
    public string Contacto { get => _contacto; set => Set(ref _contacto, value); }
    public int MaxEquipos { get => _maxEquipos; set { if (Set(ref _maxEquipos, value)) Raise(nameof(UsoEquipos)); } }
    public string FechaCreacion { get => _fechaCreacion; set => Set(ref _fechaCreacion, value); }
    public string Notas { get => _notas; set => Set(ref _notas, value); }
    public int EquiposActivos { get => _equiposActivos; set { if (Set(ref _equiposActivos, value)) Raise(nameof(UsoEquipos)); } }

    public string UsoEquipos => $"{EquiposActivos} / {MaxEquipos}";
    public bool TieneCupo => EquiposActivos < MaxEquipos;
    public string Estado => TieneCupo ? "Con cupo" : "Completa";

    public override string ToString() => string.IsNullOrWhiteSpace(Cliente) ? Codigo : Cliente;
}

/// <summary>Equipo activado dentro de una licencia del registro del vendedor.</summary>
public class Activacion : ObservableObject
{
    private int _id;
    private int _licenciaId;
    private int _slot;
    private string _equipoCodigo = "";
    private string _fecha = "";
    private string _notas = "";

    public int Id { get => _id; set => Set(ref _id, value); }
    public int LicenciaId { get => _licenciaId; set => Set(ref _licenciaId, value); }
    public int Slot { get => _slot; set => Set(ref _slot, value); }
    public string EquipoCodigo { get => _equipoCodigo; set => Set(ref _equipoCodigo, value); }
    public string Fecha { get => _fecha; set => Set(ref _fecha, value); }
    public string Notas { get => _notas; set => Set(ref _notas, value); }

    public string SlotTexto => Slot > 0 ? $"Equipo {Slot}" : "Equipo";
    public string EquipoCodigoVisible => LicenseService.FormatearEquipo(EquipoCodigo);
}

/// <summary>Activación verificada que existe en este PC (se guarda en licencia.json).</summary>
public class LicenciaLocal
{
    public string LicenciaId { get; init; } = "";
    public string Cliente { get; init; } = "";
    public string EquipoCodigo { get; init; } = "";
    public int Slot { get; init; }
    public int MaxEquipos { get; init; }
    public string FechaEmision { get; init; } = "";
    public string Token { get; set; } = "";

    public string UsoEquipo => MaxEquipos > 0 ? $"Equipo {Slot} de {MaxEquipos}" : "";
}
