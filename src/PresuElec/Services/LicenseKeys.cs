namespace PresuElec.Services;

/// <summary>
/// Clave pública usada para verificar las activaciones firmadas por el vendedor.
///
/// La clave privada correspondiente vive únicamente en <c>tools\vendedor.key</c>
/// y se copia solo a la compilación de la edición Vendedor. Si se pierde esa
/// clave privada, las copias ya publicadas no podrán aceptar activaciones nuevas.
/// </summary>
public static class LicenseKeys
{
    /// <summary>Clave pública ECDSA P-256 en formato SubjectPublicKeyInfo (Base64).</summary>
    public const string PublicKeyBase64 =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEj/yUW8/NJ6bP06etlPtWwMu3Mi55UdMzURiH+fZ9JDxhxJ0+YYwxDXslfRIq9zbVDUulTXUsKIkJLPA5omGWfA==";
}
