using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;

namespace PresuElec.Data;

public static class AppPaths
{
    public static string DataDir
    {
        get
        {
            var custom = Environment.GetEnvironmentVariable("PRESUELEC_DATA_DIR");
            var dir = string.IsNullOrWhiteSpace(custom)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PresuElec")
                : custom;
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string DbPath => Path.Combine(DataDir, "presuelec.db");

    public static string BackupsDir
    {
        get
        {
            var dir = Path.Combine(DataDir, "respaldos");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}

public static class Db
{
    private static string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = AppPaths.DbPath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Cache = SqliteCacheMode.Shared
    }.ToString();

    public static SqliteConnection Open()
    {
        var cn = new SqliteConnection(ConnectionString);
        cn.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL;";
        cmd.ExecuteNonQuery();
        return cn;
    }

    public static void Initialize()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS precios (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                tipo TEXT NOT NULL DEFAULT 'material',
                codigo TEXT NOT NULL DEFAULT '',
                nombre TEXT NOT NULL DEFAULT '',
                categoria TEXT NOT NULL DEFAULT '',
                unidad TEXT NOT NULL DEFAULT 'UN',
                precio REAL NOT NULL DEFAULT 0,
                notas TEXT NOT NULL DEFAULT '',
                actualizado TEXT NOT NULL DEFAULT '',
                origen_catalogo_id INTEGER
            );
            CREATE INDEX IF NOT EXISTS ix_precios_tipo ON precios(tipo);
            CREATE INDEX IF NOT EXISTS ix_precios_codigo ON precios(tipo, codigo);

            CREATE TABLE IF NOT EXISTS apus (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                codigo TEXT NOT NULL DEFAULT '',
                nombre TEXT NOT NULL DEFAULT '',
                unidad TEXT NOT NULL DEFAULT 'UN',
                descripcion TEXT NOT NULL DEFAULT '',
                pct_herramienta REAL NOT NULL DEFAULT 0,
                pct_desperdicio REAL NOT NULL DEFAULT 0,
                notas TEXT NOT NULL DEFAULT '',
                actualizado TEXT NOT NULL DEFAULT '',
                origen_catalogo_id INTEGER
            );

            CREATE TABLE IF NOT EXISTS apu_detalle (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                apu_id INTEGER NOT NULL,
                tipo TEXT NOT NULL DEFAULT 'material',
                precio_id INTEGER,
                codigo TEXT NOT NULL DEFAULT '',
                nombre TEXT NOT NULL DEFAULT '',
                unidad TEXT NOT NULL DEFAULT 'UN',
                cantidad REAL NOT NULL DEFAULT 0,
                precio_unitario REAL NOT NULL DEFAULT 0,
                FOREIGN KEY(apu_id) REFERENCES apus(id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_apu_detalle_apu ON apu_detalle(apu_id);

            CREATE TABLE IF NOT EXISTS clientes (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                nombre TEXT NOT NULL DEFAULT '',
                telefono TEXT NOT NULL DEFAULT '',
                email TEXT NOT NULL DEFAULT '',
                direccion TEXT NOT NULL DEFAULT '',
                comuna TEXT NOT NULL DEFAULT '',
                notas TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS proyectos (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                nombre TEXT NOT NULL DEFAULT '',
                cliente_id INTEGER,
                direccion TEXT NOT NULL DEFAULT '',
                comuna TEXT NOT NULL DEFAULT '',
                fecha TEXT NOT NULL DEFAULT '',
                estado TEXT NOT NULL DEFAULT 'Borrador',
                pct_gg REAL NOT NULL DEFAULT 0,
                pct_utilidad REAL NOT NULL DEFAULT 0,
                pct_iva REAL NOT NULL DEFAULT 19,
                notas TEXT NOT NULL DEFAULT '',
                elaborado_por TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS proyecto_items (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                proyecto_id INTEGER NOT NULL,
                orden INTEGER NOT NULL DEFAULT 0,
                codigo TEXT NOT NULL DEFAULT '',
                descripcion TEXT NOT NULL DEFAULT '',
                unidad TEXT NOT NULL DEFAULT 'UN',
                cantidad REAL NOT NULL DEFAULT 0,
                precio_unitario REAL NOT NULL DEFAULT 0,
                apu_id INTEGER,
                FOREIGN KEY(proyecto_id) REFERENCES proyectos(id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_proyecto_items_proyecto ON proyecto_items(proyecto_id);

            CREATE TABLE IF NOT EXISTS catalogos (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                nombre TEXT NOT NULL DEFAULT '',
                version TEXT NOT NULL DEFAULT '',
                proveedor TEXT NOT NULL DEFAULT '',
                descripcion TEXT NOT NULL DEFAULT '',
                licencia TEXT NOT NULL DEFAULT '',
                fecha_instalacion TEXT NOT NULL DEFAULT '',
                precios_importados INTEGER NOT NULL DEFAULT 0,
                apus_importados INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS config (
                clave TEXT PRIMARY KEY,
                valor TEXT NOT NULL DEFAULT ''
            );

            -- Registro de licencias del vendedor (no se usa en la edición cliente).
            CREATE TABLE IF NOT EXISTS licencias (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                codigo TEXT NOT NULL DEFAULT '',
                cliente TEXT NOT NULL DEFAULT '',
                contacto TEXT NOT NULL DEFAULT '',
                max_equipos INTEGER NOT NULL DEFAULT 2,
                fecha_creacion TEXT NOT NULL DEFAULT '',
                notas TEXT NOT NULL DEFAULT ''
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ix_licencias_codigo ON licencias(codigo);

            CREATE TABLE IF NOT EXISTS activaciones (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                licencia_id INTEGER NOT NULL,
                slot INTEGER NOT NULL DEFAULT 0,
                equipo_codigo TEXT NOT NULL DEFAULT '',
                fecha TEXT NOT NULL DEFAULT '',
                notas TEXT NOT NULL DEFAULT '',
                FOREIGN KEY(licencia_id) REFERENCES licencias(id) ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ix_activaciones_equipo ON activaciones(licencia_id, equipo_codigo);
            """;
        cmd.ExecuteNonQuery();

        // Migraciones aditivas para bases creadas con versiones anteriores.
        EnsureColumn(cn, "proyectos", "elaborado_por", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureColumn(SqliteConnection cn, string tabla, string columna, string definicion)
    {
        var existe = false;
        using (var check = cn.CreateCommand())
        {
            check.CommandText = $"PRAGMA table_info({tabla});";
            using var r = check.ExecuteReader();
            while (r.Read())
            {
                if (string.Equals(r.GetString(1), columna, StringComparison.OrdinalIgnoreCase))
                {
                    existe = true;
                    break;
                }
            }
        }

        if (existe) return;

        using var alter = cn.CreateCommand();
        alter.CommandText = $"ALTER TABLE {tabla} ADD COLUMN {columna} {definicion};";
        alter.ExecuteNonQuery();
    }

    public static string Hoy() => DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}

internal static class Sql
{
    public static decimal Dec(SqliteDataReader r, string col)
    {
        var i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetDouble(i));
    }

    public static int Int(SqliteDataReader r, string col)
    {
        var i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0 : r.GetInt32(i);
    }

    public static int? IntN(SqliteDataReader r, string col)
    {
        var i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetInt32(i);
    }

    public static string Str(SqliteDataReader r, string col)
    {
        var i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? "" : r.GetString(i);
    }

    public static object Val(object? v) => v ?? DBNull.Value;

    public static void Add(SqliteCommand cmd, string name, object? value)
        => cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
}
