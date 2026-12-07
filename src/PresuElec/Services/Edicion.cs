namespace PresuElec.Services;

/// <summary>
/// Edición con la que se compiló la aplicación.
///
/// - <b>Cliente</b> (por defecto): puede importar catálogos de precios y usar
///   todo el software de presupuestos, pero no puede crear paquetes para vender.
/// - <b>Vendedor</b>: además de lo anterior, puede crear paquetes .presuelec
///   cifrados para vender a sus clientes.
///
/// La edición se elige al compilar con <c>-p:Edicion=Vendedor</c>. Así el
/// binario que recibe el cliente no incluye la pantalla de creación de catálogos.
/// </summary>
public static class Edicion
{
#if EDICION_VENDEDOR
    public static readonly bool EsVendedor = true;
    public const string Nombre = "Vendedor";
#else
    public static readonly bool EsVendedor = false;
    public const string Nombre = "Cliente";
#endif
}
