using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using PresuElec.Data;
using PresuElec.Models;

namespace PresuElec.Services;

/// <summary>
/// Licencias de activación sin conexión.
///
/// El cliente ve un código de equipo. El vendedor registra ese equipo en su
/// licencia (máximo de equipos configurado, 2 por defecto) y genera una clave
/// firmada con ECDSA P-256. La edición cliente solo funciona si la clave es
/// válida y fue emitida para el código de ese mismo equipo.
/// </summary>
public static class LicenseService
{
    private const string ArchivoLicencia = "licencia.json";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    private static readonly Lazy<string> CodigoEquipoCache = new(CalcularCodigoEquipo);

    // ---------------- Código de equipo ----------------

    /// <summary>Código estable de este PC, con formato XXXX-XXXX-XXXX-XXXX.</summary>
    public static string CodigoEquipo() => CodigoEquipoCache.Value;

    public static bool EsCodigoEquipoValido(string? codigo)
    {
        var n = SoloHex(codigo);
        return n.Length == 16;
    }

    /// <summary>Deja solo los 16 caracteres hexadecimales, en mayúsculas.</summary>
    public static string NormalizarEquipo(string? codigo) => SoloHex(codigo);

    /// <summary>Devuelve el código con el formato visible XXXX-XXXX-XXXX-XXXX.</summary>
    public static string FormatearEquipo(string? codigo)
    {
        var n = SoloHex(codigo);
        if (n.Length != 16) return n;
        return $"{n[..4]}-{n[4..8]}-{n[8..12]}-{n[12..16]}";
    }

    private static string SoloHex(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder(16);
        foreach (var c in s)
        {
            if (c is >= '0' and <= '9') sb.Append(c);
            else if (c is >= 'a' and <= 'f') sb.Append(char.ToUpperInvariant(c));
            else if (c is >= 'A' and <= 'F') sb.Append(c);
        }
        return sb.ToString();
    }

    private static string CalcularCodigoEquipo()
    {
        string? guid = null;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            guid = key?.GetValue("MachineGuid") as string;
        }
        catch
        {
            // Sin acceso al registro usamos un identificador local persistente.
        }

        if (string.IsNullOrWhiteSpace(guid))
        {
            var archivo = Path.Combine(AppPaths.DataDir, "equipo.id");
            if (File.Exists(archivo))
            {
                guid = File.ReadAllText(archivo).Trim();
            }
            if (string.IsNullOrWhiteSpace(guid))
            {
                guid = Guid.NewGuid().ToString("N");
                File.WriteAllText(archivo, guid);
            }
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("PresuElec-v1|" + guid));
        var hex = Convert.ToHexString(hash, 0, 8);
        return $"{hex[..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
    }

    // ---------------- Activación local ----------------

    public static string RutaArchivoLicencia => Path.Combine(AppPaths.DataDir, ArchivoLicencia);

    /// <summary>Licencia válida guardada en este PC, o null si no hay activación.</summary>
    public static LicenciaLocal? LicenciaActual()
    {
        try
        {
            if (!File.Exists(RutaArchivoLicencia)) return null;
            var guardada = JsonSerializer.Deserialize<LicenciaGuardada>(
                File.ReadAllText(RutaArchivoLicencia), JsonOpts);
            if (string.IsNullOrWhiteSpace(guardada?.Token)) return null;

            var local = VerificarToken(guardada.Token);
            if (local is null) return null;
            if (!MismoEquipo(local.EquipoCodigo, CodigoEquipo())) return null;
            local.Token = guardada.Token;
            return local;
        }
        catch
        {
            return null;
        }
    }

    public static bool EstaActivado() => LicenciaActual() is not null;

    /// <summary>Verifica la clave y la guarda para este equipo.</summary>
    public static LicenciaLocal GuardarActivacion(string token)
    {
        token = (token ?? "").Trim();
        if (token.Length == 0)
            throw new InvalidOperationException("Pega la clave de activación que te entregó el proveedor.");

        var local = VerificarToken(token)
            ?? throw new InvalidOperationException(
                "La clave de activación no es válida o está incompleta. " +
                "Copia la clave completa, sin espacios ni saltos de línea adicionales.");

        if (!MismoEquipo(local.EquipoCodigo, CodigoEquipo()))
            throw new InvalidOperationException(
                $"Esta clave fue generada para el equipo {FormatearEquipo(local.EquipoCodigo)}, " +
                $"pero este PC tiene el código {CodigoEquipo()}. " +
                "Pide al proveedor una clave para este equipo.");

        var json = JsonSerializer.Serialize(new LicenciaGuardada { Token = token }, JsonOpts);
        File.WriteAllText(RutaArchivoLicencia, json);
        local.Token = token;
        return local;
    }

    public static void BorrarActivacionLocal()
    {
        if (File.Exists(RutaArchivoLicencia)) File.Delete(RutaArchivoLicencia);
    }

    // ---------------- Firma (solo edición vendedor) ----------------

    public static bool HayClaveVendedor => RutaClavePrivada() is not null;

    public static string GenerarClaveActivacion(Licencia licencia, string equipoCodigo, int slot)
    {
        var codigo = FormatearEquipo(equipoCodigo);
        if (!EsCodigoEquipoValido(codigo))
            throw new InvalidOperationException("El código de equipo no es válido.");

        var payload = new ActivacionPayload
        {
            V = 1,
            Lic = licencia.Codigo,
            Cli = licencia.Cliente,
            Eq = codigo,
            Slot = slot,
            Max = licencia.MaxEquipos,
            Fec = DateTime.Now.ToString("yyyy-MM-dd")
        };

        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOpts);

        using var ecdsa = CargarClavePrivada();
        var firma = ecdsa.SignData(bytes, HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return Base64Url(bytes) + "." + Base64Url(firma);
    }

    /// <summary>Verifica la firma y devuelve el contenido de la clave, sin comprobar el equipo.</summary>
    public static LicenciaLocal? VerificarToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var partes = token.Trim().Split('.');
        if (partes.Length != 2) return null;

        byte[] payload;
        byte[] firma;
        try
        {
            payload = DesdeBase64Url(partes[0]);
            firma = DesdeBase64Url(partes[1]);
        }
        catch
        {
            return null;
        }

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(LicenseKeys.PublicKeyBase64), out _);

            if (!ecdsa.VerifyData(payload, firma, HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                return null;

            var p = JsonSerializer.Deserialize<ActivacionPayload>(payload, JsonOpts);
            if (p is null || p.V != 1 || string.IsNullOrWhiteSpace(p.Lic) || string.IsNullOrWhiteSpace(p.Eq))
                return null;

            return new LicenciaLocal
            {
                LicenciaId = p.Lic,
                Cliente = p.Cli,
                EquipoCodigo = FormatearEquipo(p.Eq),
                Slot = p.Slot,
                MaxEquipos = p.Max,
                FechaEmision = p.Fec,
                Token = token.Trim()
            };
        }
        catch
        {
            return null;
        }
    }

    private static bool MismoEquipo(string a, string b)
        => NormalizarEquipo(a) == NormalizarEquipo(b);

    private static ECDsa CargarClavePrivada()
    {
        var ruta = RutaClavePrivada()
            ?? throw new InvalidOperationException(
                "No se encontró la clave privada del vendedor (vendedor.key). " +
                "Esta función solo está disponible en la edición Vendedor.");

        var base64 = File.ReadAllText(ruta).Trim();
        var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(base64), out _);
        return ecdsa;
    }

    private static string? RutaClavePrivada()
    {
        // Solo junto al ejecutable. La compilación Vendedor copia tools\vendedor.key
        // a la carpeta de salida; la compilación Cliente nunca la incluye.
        var junto = Path.Combine(AppContext.BaseDirectory, "vendedor.key");
        return File.Exists(junto) ? junto : null;
    }

    // ---------------- Utilidades Base64Url ----------------

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] DesdeBase64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
            case 1: throw new FormatException("Base64Url inválido.");
        }
        return Convert.FromBase64String(s);
    }

    // ---------------- Formatos internos ----------------

    private sealed class ActivacionPayload
    {
        [JsonPropertyName("v")] public int V { get; set; }
        [JsonPropertyName("lic")] public string Lic { get; set; } = "";
        [JsonPropertyName("cli")] public string Cli { get; set; } = "";
        [JsonPropertyName("eq")] public string Eq { get; set; } = "";
        [JsonPropertyName("slot")] public int Slot { get; set; }
        [JsonPropertyName("max")] public int Max { get; set; }
        [JsonPropertyName("fec")] public string Fec { get; set; } = "";
    }

    private sealed class LicenciaGuardada
    {
        [JsonPropertyName("token")] public string Token { get; set; } = "";
    }
}
