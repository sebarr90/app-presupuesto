using System.Security.Cryptography;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Services;

public class PackMeta
{
    public string Nombre { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Proveedor { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Creado { get; set; } = "";
    public bool RequiereLicencia { get; set; } = true;
    public int Precios { get; set; }
    public int Apus { get; set; }
}

public class PackCrypto
{
    public string Alg { get; set; } = "AES-256-GCM";
    public string Kdf { get; set; } = "PBKDF2-SHA256";
    public int Iterations { get; set; } = 200_000;
    public string Salt { get; set; } = "";
    public string Nonce { get; set; } = "";
    public string Tag { get; set; } = "";
}

public class PackContainer
{
    public string Format { get; set; } = "presuelec-catalog";
    public int FormatVersion { get; set; } = 1;
    public PackMeta Meta { get; set; } = new();
    public PackCrypto Crypto { get; set; } = new();
    public string Payload { get; set; } = "";
}

public class PackPrecio
{
    public string Tipo { get; set; } = TiposPrecio.Material;
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Unidad { get; set; } = "UN";
    public decimal Precio { get; set; }
    public string Notas { get; set; } = "";
}

public class PackDetalle
{
    public string Tipo { get; set; } = TiposPrecio.Material;
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Unidad { get; set; } = "UN";
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
}

public class PackApu
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Unidad { get; set; } = "UN";
    public string Descripcion { get; set; } = "";
    public decimal PctHerramienta { get; set; }
    public decimal PctDesperdicio { get; set; }
    public string Notas { get; set; } = "";
    public List<PackDetalle> Detalles { get; set; } = new();
}

public class PackPayload
{
    public List<PackPrecio> Precios { get; set; } = new();
    public List<PackApu> Apus { get; set; } = new();
}

public class ImportResult
{
    public int PreciosImportados { get; set; }
    public int PreciosOmitidos { get; set; }
    public int ApusImportados { get; set; }
    public int ApusOmitidos { get; set; }
    public int CatalogoId { get; set; }
}

/// <summary>
/// Paquetes de catálogo (.presuelec). El contenido se cifra con AES-256-GCM usando
/// una clave derivada (PBKDF2) de la clave de licencia que entrega el vendedor.
/// El paquete nunca incluye clientes ni proyectos: solo precios y APUs.
/// </summary>
public static class CatalogPackService
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static void CreatePack(
        string path,
        PackMeta meta,
        string licenseKey,
        bool incluirMateriales,
        bool incluirManoObra,
        bool incluirEquipos,
        bool incluirApus)
    {
        if (string.IsNullOrWhiteSpace(licenseKey) || licenseKey.Trim().Length < 4)
            throw new InvalidOperationException("La clave de licencia debe tener al menos 4 caracteres.");

        var payload = new PackPayload();

        if (incluirMateriales)
            payload.Precios.AddRange(Repo.GetPrecios(TiposPrecio.Material).Select(ToPack));
        if (incluirManoObra)
            payload.Precios.AddRange(Repo.GetPrecios(TiposPrecio.ManoObra).Select(ToPack));
        if (incluirEquipos)
            payload.Precios.AddRange(Repo.GetPrecios(TiposPrecio.Equipo).Select(ToPack));

        if (incluirApus)
        {
            foreach (var apu in Repo.GetApus())
            {
                var full = Repo.GetApu(apu.Id);
                if (full is null) continue;
                payload.Apus.Add(new PackApu
                {
                    Codigo = full.Codigo,
                    Nombre = full.Nombre,
                    Unidad = full.Unidad,
                    Descripcion = full.Descripcion,
                    PctHerramienta = full.PctHerramienta,
                    PctDesperdicio = full.PctDesperdicio,
                    Notas = full.Notas,
                    Detalles = full.Detalles.Select(d => new PackDetalle
                    {
                        Tipo = d.Tipo,
                        Codigo = d.Codigo,
                        Nombre = d.Nombre,
                        Unidad = d.Unidad,
                        Cantidad = d.Cantidad,
                        PrecioUnitario = d.PrecioUnitario
                    }).ToList()
                });
            }
        }

        meta.Creado = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        meta.Precios = payload.Precios.Count;
        meta.Apus = payload.Apus.Count;
        meta.RequiereLicencia = true;

        var plain = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(licenseKey.Trim()),
            salt, 200_000, HashAlgorithmName.SHA256, 32);

        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16))
            aes.Encrypt(nonce, plain, cipher, tag);

        var container = new PackContainer
        {
            Meta = meta,
            Crypto = new PackCrypto
            {
                Salt = Convert.ToBase64String(salt),
                Nonce = Convert.ToBase64String(nonce),
                Tag = Convert.ToBase64String(tag)
            },
            Payload = Convert.ToBase64String(cipher)
        };

        var json = JsonSerializer.Serialize(container, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json, new UTF8Encoding(false));
    }

    public static PackMeta ReadMeta(string path)
    {
        var container = ReadContainer(path);
        return container.Meta;
    }

    public static ImportResult ImportPack(string path, string licenseKey)
    {
        var container = ReadContainer(path);
        if (container.Format != "presuelec-catalog")
            throw new InvalidOperationException("El archivo no es un catálogo de VM Electric válido.");

        byte[] plain;
        try
        {
            var salt = Convert.FromBase64String(container.Crypto.Salt);
            var nonce = Convert.FromBase64String(container.Crypto.Nonce);
            var tag = Convert.FromBase64String(container.Crypto.Tag);
            var cipher = Convert.FromBase64String(container.Payload);
            var key = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(licenseKey.Trim()),
                salt, container.Crypto.Iterations, HashAlgorithmName.SHA256, 32);
            plain = new byte[cipher.Length];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("La clave de licencia no es correcta para este catálogo.");
        }

        var payload = JsonSerializer.Deserialize<PackPayload>(plain, Json)
                      ?? throw new InvalidOperationException("El contenido del catálogo está dañado.");

        var catalogo = new Catalogo
        {
            Nombre = container.Meta.Nombre,
            Version = container.Meta.Version,
            Proveedor = container.Meta.Proveedor,
            Descripcion = container.Meta.Descripcion,
            Licencia = licenseKey.Trim(),
            FechaInstalacion = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        Repo.SaveCatalogo(catalogo);

        var result = new ImportResult { CatalogoId = catalogo.Id };
        var mapaCodigos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in payload.Precios)
        {
            var existente = Repo.FindPrecioByCodigo(p.Tipo, p.Codigo);
            if (existente is not null)
            {
                result.PreciosOmitidos++;
                if (!string.IsNullOrWhiteSpace(p.Codigo))
                    mapaCodigos[Clave(p.Tipo, p.Codigo)] = existente.Id;
                continue;
            }

            var item = new PrecioItem
            {
                Tipo = p.Tipo,
                Codigo = p.Codigo,
                Nombre = p.Nombre,
                Categoria = p.Categoria,
                Unidad = p.Unidad,
                Precio = p.Precio,
                Notas = p.Notas,
                OrigenCatalogoId = catalogo.Id
            };
            Repo.SavePrecio(item);
            result.PreciosImportados++;
            if (!string.IsNullOrWhiteSpace(p.Codigo))
                mapaCodigos[Clave(p.Tipo, p.Codigo)] = item.Id;
        }

        foreach (var a in payload.Apus)
        {
            if (!string.IsNullOrWhiteSpace(a.Codigo))
            {
                var yaExiste = Repo.GetApus().Any(x =>
                    !string.IsNullOrWhiteSpace(x.Codigo) &&
                    string.Equals(x.Codigo, a.Codigo, StringComparison.OrdinalIgnoreCase));
                if (yaExiste)
                {
                    result.ApusOmitidos++;
                    continue;
                }
            }

            var apu = new Apu
            {
                Codigo = a.Codigo,
                Nombre = a.Nombre,
                Unidad = a.Unidad,
                Descripcion = a.Descripcion,
                PctHerramienta = a.PctHerramienta,
                PctDesperdicio = a.PctDesperdicio,
                Notas = a.Notas,
                OrigenCatalogoId = catalogo.Id
            };
            Repo.SaveApu(apu);

            foreach (var d in a.Detalles)
            {
                int? precioId = null;
                if (!string.IsNullOrWhiteSpace(d.Codigo) &&
                    mapaCodigos.TryGetValue(Clave(d.Tipo, d.Codigo), out var pid))
                    precioId = pid;

                Repo.SaveApuDetalle(new ApuDetalle
                {
                    ApuId = apu.Id,
                    Tipo = d.Tipo,
                    PrecioId = precioId,
                    Codigo = d.Codigo,
                    Nombre = d.Nombre,
                    Unidad = d.Unidad,
                    Cantidad = d.Cantidad,
                    PrecioUnitario = d.PrecioUnitario
                });
            }

            result.ApusImportados++;
        }

        catalogo.PreciosImportados = result.PreciosImportados;
        catalogo.ApusImportados = result.ApusImportados;
        Repo.SaveCatalogo(catalogo);
        return result;
    }

    private static string Clave(string tipo, string codigo) => tipo + "|" + codigo.Trim().ToUpperInvariant();

    private static PackContainer ReadContainer(string path)
    {
        var json = File.ReadAllText(path);
        var container = JsonSerializer.Deserialize<PackContainer>(json, Json);
        if (container is null)
            throw new InvalidOperationException("No se pudo leer el archivo del catálogo.");
        return container;
    }

    private static PackPrecio ToPack(PrecioItem p) => new()
    {
        Tipo = p.Tipo,
        Codigo = p.Codigo,
        Nombre = p.Nombre,
        Categoria = p.Categoria,
        Unidad = p.Unidad,
        Precio = p.Precio,
        Notas = p.Notas
    };

    public static string GenerarClave()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rnd = RandomNumberGenerator.GetBytes(16);
        var sb = new StringBuilder("PRE-");
        for (int i = 0; i < 16; i++)
        {
            if (i > 0 && i % 4 == 0) sb.Append('-');
            sb.Append(chars[rnd[i] % chars.Length]);
        }
        return sb.ToString();
    }
}
