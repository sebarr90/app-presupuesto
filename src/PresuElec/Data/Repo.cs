using Microsoft.Data.Sqlite;
using System.IO;
using PresuElec.Models;
using PresuElec.Services;

namespace PresuElec.Data;

public static class Repo
{
    // ---------------- Precios (materiales / mano de obra / equipos) ----------------

    public static List<PrecioItem> GetPrecios(string? tipo = null)
    {
        var list = new List<PrecioItem>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM precios" + (tipo is null ? "" : " WHERE tipo = $tipo") + " ORDER BY tipo, categoria, nombre";
        if (tipo is not null) Sql.Add(cmd, "$tipo", tipo);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(MapPrecio(r));
        return list;
    }

    public static PrecioItem? GetPrecio(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM precios WHERE id = $id";
        Sql.Add(cmd, "$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapPrecio(r) : null;
    }

    public static PrecioItem? FindPrecioByCodigo(string tipo, string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return null;
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM precios WHERE tipo = $tipo AND codigo = $codigo LIMIT 1";
        Sql.Add(cmd, "$tipo", tipo);
        Sql.Add(cmd, "$codigo", codigo.Trim());
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapPrecio(r) : null;
    }

    public static int SavePrecio(PrecioItem p)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (p.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO precios (tipo, codigo, nombre, categoria, unidad, precio, notas, actualizado, origen_catalogo_id)
                VALUES ($tipo, $codigo, $nombre, $categoria, $unidad, $precio, $notas, $actualizado, $origen);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE precios SET tipo=$tipo, codigo=$codigo, nombre=$nombre, categoria=$categoria,
                    unidad=$unidad, precio=$precio, notas=$notas, actualizado=$actualizado, origen_catalogo_id=$origen
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", p.Id);
        }
        Sql.Add(cmd, "$tipo", p.Tipo);
        Sql.Add(cmd, "$codigo", p.Codigo.Trim());
        Sql.Add(cmd, "$nombre", p.Nombre.Trim());
        Sql.Add(cmd, "$categoria", p.Categoria.Trim());
        Sql.Add(cmd, "$unidad", string.IsNullOrWhiteSpace(p.Unidad) ? "UN" : p.Unidad.Trim());
        Sql.Add(cmd, "$precio", (double)p.Precio);
        Sql.Add(cmd, "$notas", p.Notas);
        Sql.Add(cmd, "$actualizado", Db.Hoy());
        Sql.Add(cmd, "$origen", Sql.Val(p.OrigenCatalogoId));
        var id = EjecutarGuardado(cn, cmd);
        p.Id = id;
        p.Actualizado = Db.Hoy();
        return id;
    }

    public static void DeletePrecio(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM precios WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    public static List<string> GetCategorias(string tipo)
    {
        var list = new List<string>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT categoria FROM precios WHERE tipo=$tipo AND categoria <> '' ORDER BY categoria";
        Sql.Add(cmd, "$tipo", tipo);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    // ---------------- APUs ----------------

    public static List<Apu> GetApus()
    {
        var list = new List<Apu>();
        using var cn = Db.Open();

        using (var cmd = cn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM apus ORDER BY codigo, nombre";
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(MapApu(r));
        }

        if (list.Count == 0) return list;

        // Hidratar todos los detalles en una sola consulta para que la lista
        // muestre el costo directo real y el editor no aparezca vacío.
        var porId = list.ToDictionary(a => a.Id);
        using (var cmd = cn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM apu_detalle ORDER BY tipo, nombre";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var d = MapApuDetalle(r);
                if (porId.TryGetValue(d.ApuId, out var a))
                {
                    a.Detalles.Add(d);
                    a.AttachDetalle(d);
                }
            }
        }

        foreach (var a in list) a.Recalcular();
        return list;
    }

    public static Apu? GetApu(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM apus WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        var a = MapApu(r);
        r.Close();
        foreach (var d in GetApuDetalles(id)) { a.Detalles.Add(d); a.AttachDetalle(d); }
        a.Recalcular();
        return a;
    }

    public static List<ApuDetalle> GetApuDetalles(int apuId)
    {
        var list = new List<ApuDetalle>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM apu_detalle WHERE apu_id=$id ORDER BY tipo, nombre";
        Sql.Add(cmd, "$id", apuId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(MapApuDetalle(r));
        return list;
    }

    public static int SaveApu(Apu a)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (a.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO apus (codigo, nombre, unidad, descripcion, pct_herramienta, pct_desperdicio, notas, actualizado, origen_catalogo_id)
                VALUES ($codigo,$nombre,$unidad,$descripcion,$herr,$desp,$notas,$actualizado,$origen);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE apus SET codigo=$codigo, nombre=$nombre, unidad=$unidad, descripcion=$descripcion,
                    pct_herramienta=$herr, pct_desperdicio=$desp, notas=$notas, actualizado=$actualizado,
                    origen_catalogo_id=$origen
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", a.Id);
        }
        Sql.Add(cmd, "$codigo", a.Codigo.Trim());
        Sql.Add(cmd, "$nombre", a.Nombre.Trim());
        Sql.Add(cmd, "$unidad", string.IsNullOrWhiteSpace(a.Unidad) ? "UN" : a.Unidad.Trim());
        Sql.Add(cmd, "$descripcion", a.Descripcion);
        Sql.Add(cmd, "$herr", (double)a.PctHerramienta);
        Sql.Add(cmd, "$desp", (double)a.PctDesperdicio);
        Sql.Add(cmd, "$notas", a.Notas);
        Sql.Add(cmd, "$actualizado", Db.Hoy());
        Sql.Add(cmd, "$origen", Sql.Val(a.OrigenCatalogoId));
        var id = EjecutarGuardado(cn, cmd);
        a.Id = id;
        a.Actualizado = Db.Hoy();
        return id;
    }

    public static int SaveApuDetalle(ApuDetalle d)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (d.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO apu_detalle (apu_id, tipo, precio_id, codigo, nombre, unidad, cantidad, precio_unitario)
                VALUES ($apu,$tipo,$precio,$codigo,$nombre,$unidad,$cantidad,$precio_unitario);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE apu_detalle SET apu_id=$apu, tipo=$tipo, precio_id=$precio, codigo=$codigo,
                    nombre=$nombre, unidad=$unidad, cantidad=$cantidad, precio_unitario=$precio_unitario
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", d.Id);
        }
        Sql.Add(cmd, "$apu", d.ApuId);
        Sql.Add(cmd, "$tipo", d.Tipo);
        Sql.Add(cmd, "$precio", Sql.Val(d.PrecioId));
        Sql.Add(cmd, "$codigo", d.Codigo);
        Sql.Add(cmd, "$nombre", d.Nombre);
        Sql.Add(cmd, "$unidad", d.Unidad);
        Sql.Add(cmd, "$cantidad", (double)d.Cantidad);
        Sql.Add(cmd, "$precio_unitario", (double)d.PrecioUnitario);
        var id = EjecutarGuardado(cn, cmd);
        d.Id = id;
        return id;
    }

    public static void DeleteApuDetalle(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM apu_detalle WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    public static void DeleteApu(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM apus WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Refresca los precios unitarios de los detalles del APU usando el catálogo actual.</summary>
    public static int RefrescarPreciosApu(int apuId)
    {
        var detalles = GetApuDetalles(apuId);
        var actualizados = 0;
        using var cn = Db.Open();
        foreach (var d in detalles)
        {
            if (d.PrecioId is null) continue;
            var p = GetPrecio(d.PrecioId.Value);
            if (p is null) continue;
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "UPDATE apu_detalle SET precio_unitario=$p, nombre=$n, unidad=$u WHERE id=$id";
            Sql.Add(cmd, "$p", (double)p.Precio);
            Sql.Add(cmd, "$n", p.Nombre);
            Sql.Add(cmd, "$u", p.Unidad);
            Sql.Add(cmd, "$id", d.Id);
            actualizados += cmd.ExecuteNonQuery();
        }
        return actualizados;
    }

    // ---------------- Clientes ----------------

    public static List<Cliente> GetClientes()
    {
        var list = new List<Cliente>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM clientes ORDER BY nombre";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Cliente
            {
                Id = Sql.Int(r, "id"),
                Nombre = Sql.Str(r, "nombre"),
                Telefono = Sql.Str(r, "telefono"),
                Email = Sql.Str(r, "email"),
                Direccion = Sql.Str(r, "direccion"),
                Comuna = Sql.Str(r, "comuna"),
                Notas = Sql.Str(r, "notas")
            });
        }
        return list;
    }

    public static int SaveCliente(Cliente c)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (c.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO clientes (nombre, telefono, email, direccion, comuna, notas)
                VALUES ($nombre,$telefono,$email,$direccion,$comuna,$notas);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE clientes SET nombre=$nombre, telefono=$telefono, email=$email,
                    direccion=$direccion, comuna=$comuna, notas=$notas WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", c.Id);
        }
        Sql.Add(cmd, "$nombre", c.Nombre.Trim());
        Sql.Add(cmd, "$telefono", c.Telefono);
        Sql.Add(cmd, "$email", c.Email);
        Sql.Add(cmd, "$direccion", c.Direccion);
        Sql.Add(cmd, "$comuna", c.Comuna);
        Sql.Add(cmd, "$notas", c.Notas);
        var id = EjecutarGuardado(cn, cmd);
        c.Id = id;
        return id;
    }

    public static void DeleteCliente(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM clientes WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    // ---------------- Proyectos ----------------

    public static List<Proyecto> GetProyectos()
    {
        var list = new List<Proyecto>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM proyectos ORDER BY fecha DESC, id DESC";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(MapProyecto(r));
        return list;
    }

    public static List<ProyectoItem> GetProyectoItems(int proyectoId)
    {
        var list = new List<ProyectoItem>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM proyecto_items WHERE proyecto_id=$id ORDER BY orden, id";
        Sql.Add(cmd, "$id", proyectoId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ProyectoItem
            {
                Id = Sql.Int(r, "id"),
                ProyectoId = Sql.Int(r, "proyecto_id"),
                Orden = Sql.Int(r, "orden"),
                Codigo = Sql.Str(r, "codigo"),
                Descripcion = Sql.Str(r, "descripcion"),
                Unidad = Sql.Str(r, "unidad"),
                Cantidad = Sql.Dec(r, "cantidad"),
                PrecioUnitario = Sql.Dec(r, "precio_unitario"),
                ApuId = Sql.IntN(r, "apu_id")
            });
        }
        return list;
    }

    public static int SaveProyecto(Proyecto p)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (p.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO proyectos (nombre, cliente_id, direccion, comuna, fecha, estado, pct_gg, pct_utilidad, pct_iva, notas, elaborado_por)
                VALUES ($nombre,$cliente,$direccion,$comuna,$fecha,$estado,$gg,$util,$iva,$notas,$elaborado);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE proyectos SET nombre=$nombre, cliente_id=$cliente, direccion=$direccion, comuna=$comuna,
                    fecha=$fecha, estado=$estado, pct_gg=$gg, pct_utilidad=$util, pct_iva=$iva, notas=$notas,
                    elaborado_por=$elaborado
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", p.Id);
        }
        Sql.Add(cmd, "$nombre", p.Nombre.Trim());
        Sql.Add(cmd, "$cliente", Sql.Val(p.ClienteId));
        Sql.Add(cmd, "$direccion", p.Direccion);
        Sql.Add(cmd, "$comuna", p.Comuna);
        Sql.Add(cmd, "$fecha", p.Fecha);
        Sql.Add(cmd, "$estado", p.Estado);
        Sql.Add(cmd, "$gg", (double)p.PctGg);
        Sql.Add(cmd, "$util", (double)p.PctUtilidad);
        Sql.Add(cmd, "$iva", (double)p.PctIva);
        Sql.Add(cmd, "$notas", p.Notas);
        Sql.Add(cmd, "$elaborado", (p.ElaboradoPor ?? "").Trim());
        var id = EjecutarGuardado(cn, cmd);
        p.Id = id;
        return id;
    }

    public static void DeleteProyecto(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM proyectos WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    public static int SaveProyectoItem(ProyectoItem i)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (i.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO proyecto_items (proyecto_id, orden, codigo, descripcion, unidad, cantidad, precio_unitario, apu_id)
                VALUES ($proyecto,$orden,$codigo,$descripcion,$unidad,$cantidad,$precio,$apu);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE proyecto_items SET proyecto_id=$proyecto, orden=$orden, codigo=$codigo, descripcion=$descripcion,
                    unidad=$unidad, cantidad=$cantidad, precio_unitario=$precio, apu_id=$apu WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", i.Id);
        }
        Sql.Add(cmd, "$proyecto", i.ProyectoId);
        Sql.Add(cmd, "$orden", i.Orden);
        Sql.Add(cmd, "$codigo", i.Codigo);
        Sql.Add(cmd, "$descripcion", i.Descripcion);
        Sql.Add(cmd, "$unidad", i.Unidad);
        Sql.Add(cmd, "$cantidad", (double)i.Cantidad);
        Sql.Add(cmd, "$precio", (double)i.PrecioUnitario);
        Sql.Add(cmd, "$apu", Sql.Val(i.ApuId));
        var id = EjecutarGuardado(cn, cmd);
        i.Id = id;
        return id;
    }

    public static void DeleteProyectoItem(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM proyecto_items WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    public static string NombreCliente(int? clienteId)
    {
        if (clienteId is null) return "";
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT nombre FROM clientes WHERE id=$id";
        Sql.Add(cmd, "$id", clienteId);
        return cmd.ExecuteScalar() as string ?? "";
    }

    // ---------------- Catálogos ----------------

    public static List<Catalogo> GetCatalogos()
    {
        var list = new List<Catalogo>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM catalogos ORDER BY fecha_instalacion DESC";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Catalogo
            {
                Id = Sql.Int(r, "id"),
                Nombre = Sql.Str(r, "nombre"),
                Version = Sql.Str(r, "version"),
                Proveedor = Sql.Str(r, "proveedor"),
                Descripcion = Sql.Str(r, "descripcion"),
                Licencia = Sql.Str(r, "licencia"),
                FechaInstalacion = Sql.Str(r, "fecha_instalacion"),
                PreciosImportados = Sql.Int(r, "precios_importados"),
                ApusImportados = Sql.Int(r, "apus_importados")
            });
        }
        return list;
    }

    public static int SaveCatalogo(Catalogo c)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (c.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO catalogos (nombre, version, proveedor, descripcion, licencia, fecha_instalacion, precios_importados, apus_importados)
                VALUES ($nombre,$version,$proveedor,$descripcion,$licencia,$fecha,$precios,$apus);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE catalogos SET nombre=$nombre, version=$version, proveedor=$proveedor, descripcion=$descripcion,
                    licencia=$licencia, fecha_instalacion=$fecha, precios_importados=$precios, apus_importados=$apus
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", c.Id);
        }
        Sql.Add(cmd, "$nombre", c.Nombre);
        Sql.Add(cmd, "$version", c.Version);
        Sql.Add(cmd, "$proveedor", c.Proveedor);
        Sql.Add(cmd, "$descripcion", c.Descripcion);
        Sql.Add(cmd, "$licencia", c.Licencia);
        Sql.Add(cmd, "$fecha", c.FechaInstalacion);
        Sql.Add(cmd, "$precios", c.PreciosImportados);
        Sql.Add(cmd, "$apus", c.ApusImportados);
        var id = EjecutarGuardado(cn, cmd);
        c.Id = id;
        return id;
    }

    public static void DeleteCatalogo(int id, bool removeItems)
    {
        using var cn = Db.Open();
        if (removeItems)
        {
            using var del = cn.CreateCommand();
            del.CommandText = """
                DELETE FROM apu_detalle WHERE apu_id IN (SELECT id FROM apus WHERE origen_catalogo_id=$id);
                DELETE FROM apus WHERE origen_catalogo_id=$id;
                DELETE FROM precios WHERE origen_catalogo_id=$id;
                """;
            Sql.Add(del, "$id", id);
            del.ExecuteNonQuery();
        }
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM catalogos WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    // ---------------- Licencias de activación (registro del vendedor) ----------------

    /// <summary>Código interno legible para identificar una licencia. No es la clave de activación.</summary>
    public static string NuevaCodigoLicencia()
    {
        const string abc = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rnd = Random.Shared;
        string Bloque() => new(Enumerable.Range(0, 4).Select(_ => abc[rnd.Next(abc.Length)]).ToArray());
        return $"LIC-{Bloque()}-{Bloque()}";
    }

    public static List<Licencia> GetLicencias()
    {
        var list = new List<Licencia>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT l.*, (SELECT COUNT(*) FROM activaciones a WHERE a.licencia_id = l.id) AS equipos_activos
            FROM licencias l
            ORDER BY l.id DESC;
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(MapLicencia(r));
        return list;
    }

    public static Licencia? GetLicencia(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT l.*, (SELECT COUNT(*) FROM activaciones a WHERE a.licencia_id = l.id) AS equipos_activos
            FROM licencias l WHERE l.id = $id;
            """;
        Sql.Add(cmd, "$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapLicencia(r) : null;
    }

    public static Licencia? GetLicenciaPorCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return null;
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT l.*, (SELECT COUNT(*) FROM activaciones a WHERE a.licencia_id = l.id) AS equipos_activos
            FROM licencias l WHERE l.codigo = $codigo;
            """;
        Sql.Add(cmd, "$codigo", codigo.Trim());
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapLicencia(r) : null;
    }

    public static int SaveLicencia(Licencia l)
    {
        if (string.IsNullOrWhiteSpace(l.Codigo)) l.Codigo = NuevaCodigoLicencia();
        if (l.MaxEquipos <= 0) l.MaxEquipos = 2;
        if (string.IsNullOrWhiteSpace(l.FechaCreacion)) l.FechaCreacion = Db.Hoy();

        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        if (l.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO licencias (codigo, cliente, contacto, max_equipos, fecha_creacion, notas)
                VALUES ($codigo,$cliente,$contacto,$max,$fecha,$notas);
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE licencias SET codigo=$codigo, cliente=$cliente, contacto=$contacto,
                    max_equipos=$max, fecha_creacion=$fecha, notas=$notas
                WHERE id=$id;
                """;
            Sql.Add(cmd, "$id", l.Id);
        }
        Sql.Add(cmd, "$codigo", l.Codigo.Trim());
        Sql.Add(cmd, "$cliente", l.Cliente.Trim());
        Sql.Add(cmd, "$contacto", l.Contacto.Trim());
        Sql.Add(cmd, "$max", l.MaxEquipos);
        Sql.Add(cmd, "$fecha", l.FechaCreacion);
        Sql.Add(cmd, "$notas", l.Notas);
        var id = EjecutarGuardado(cn, cmd);
        l.Id = id;
        return id;
    }

    public static void DeleteLicencia(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM activaciones WHERE licencia_id=$id;
            DELETE FROM licencias WHERE id=$id;
            """;
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    public static List<Activacion> GetActivaciones(int licenciaId)
    {
        var list = new List<Activacion>();
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM activaciones WHERE licencia_id=$id ORDER BY slot, id";
        Sql.Add(cmd, "$id", licenciaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Activacion
            {
                Id = Sql.Int(r, "id"),
                LicenciaId = Sql.Int(r, "licencia_id"),
                Slot = Sql.Int(r, "slot"),
                EquipoCodigo = Sql.Str(r, "equipo_codigo"),
                Fecha = Sql.Str(r, "fecha"),
                Notas = Sql.Str(r, "notas")
            });
        }
        return list;
    }

    public static Activacion? GetActivacionPorEquipo(int licenciaId, string equipoCodigo)
    {
        var codigo = LicenseService.NormalizarEquipo(equipoCodigo);
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT * FROM activaciones WHERE licencia_id=$id";
        Sql.Add(cmd, "$id", licenciaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (LicenseService.NormalizarEquipo(Sql.Str(r, "equipo_codigo")) != codigo) continue;
            return new Activacion
            {
                Id = Sql.Int(r, "id"),
                LicenciaId = Sql.Int(r, "licencia_id"),
                Slot = Sql.Int(r, "slot"),
                EquipoCodigo = Sql.Str(r, "equipo_codigo"),
                Fecha = Sql.Str(r, "fecha"),
                Notas = Sql.Str(r, "notas")
            };
        }
        return null;
    }

    /// <summary>
    /// Registra un equipo dentro de una licencia y devuelve la activación creada.
    /// Lanza <see cref="InvalidOperationException"/> si la licencia está completa o el
    /// equipo ya estaba activado. El máximo de equipos se controla aquí, en el registro
    /// del vendedor.
    /// </summary>
    public static Activacion RegistrarActivacion(int licenciaId, string equipoCodigo, string notas = "")
    {
        var codigo = LicenseService.NormalizarEquipo(equipoCodigo);
        if (!LicenseService.EsCodigoEquipoValido(codigo))
            throw new InvalidOperationException("El código de equipo debe tener 16 caracteres (formato XXXX-XXXX-XXXX-XXXX).");

        using var cn = Db.Open();
        using var tx = cn.BeginTransaction();

        int maxEquipos;
        int usados;
        using (var q = cn.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = """
                SELECT max_equipos,
                       (SELECT COUNT(*) FROM activaciones WHERE licencia_id = $id)
                FROM licencias WHERE id = $id;
                """;
            Sql.Add(q, "$id", licenciaId);
            using var r = q.ExecuteReader();
            if (!r.Read())
                throw new InvalidOperationException("La licencia no existe.");
            maxEquipos = r.GetInt32(0);
            usados = r.GetInt32(1);
        }

        using (var q = cn.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = "SELECT COUNT(*) FROM activaciones WHERE licencia_id=$id AND equipo_codigo=$equipo";
            Sql.Add(q, "$id", licenciaId);
            Sql.Add(q, "$equipo", codigo);
            if (Convert.ToInt32(q.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Ese equipo ya está activado en esta licencia.");
        }

        if (usados >= maxEquipos)
            throw new InvalidOperationException(
                $"La licencia ya tiene {maxEquipos} equipos activos. Libera un equipo antes de activar otro.");

        int slot;
        using (var q = cn.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = "SELECT COALESCE(MAX(slot), 0) + 1 FROM activaciones WHERE licencia_id=$id";
            Sql.Add(q, "$id", licenciaId);
            slot = Convert.ToInt32(q.ExecuteScalar());
        }

        var fecha = Db.Hoy();
        int nuevoId;
        using (var q = cn.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = """
                INSERT INTO activaciones (licencia_id, slot, equipo_codigo, fecha, notas)
                VALUES ($id,$slot,$equipo,$fecha,$notas);
                """;
            Sql.Add(q, "$id", licenciaId);
            Sql.Add(q, "$slot", slot);
            Sql.Add(q, "$equipo", codigo);
            Sql.Add(q, "$fecha", fecha);
            Sql.Add(q, "$notas", notas.Trim());
            q.ExecuteNonQuery();
        }

        using (var q = cn.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = "SELECT last_insert_rowid();";
            nuevoId = Convert.ToInt32(q.ExecuteScalar());
        }

        tx.Commit();

        return new Activacion
        {
            Id = nuevoId,
            LicenciaId = licenciaId,
            Slot = slot,
            EquipoCodigo = codigo,
            Fecha = fecha,
            Notas = notas.Trim()
        };
    }

    public static void DeleteActivacion(int id)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM activaciones WHERE id=$id";
        Sql.Add(cmd, "$id", id);
        cmd.ExecuteNonQuery();
    }

    // ---------------- Config ----------------

    public static string GetConfig(string clave, string porDefecto = "")
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT valor FROM config WHERE clave=$c";
        Sql.Add(cmd, "$c", clave);
        var v = cmd.ExecuteScalar();
        return v is null or DBNull ? porDefecto : (string)v;
    }

    public static void SetConfig(string clave, string valor)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO config (clave, valor) VALUES ($c, $v)
            ON CONFLICT(clave) DO UPDATE SET valor=$v;
            """;
        Sql.Add(cmd, "$c", clave);
        Sql.Add(cmd, "$v", valor);
        cmd.ExecuteNonQuery();
    }

    // ---------------- Estadísticas / mantenimiento ----------------

    public static int Count(string tabla)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {tabla}";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public static int CountPrecios(string tipo)
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM precios WHERE tipo=$t";
        Sql.Add(cmd, "$t", tipo);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public static string BackupDatabase()
    {
        var name = $"presuelec_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var dest = Path.Combine(AppPaths.BackupsDir, name);
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "VACUUM INTO $dest";
        Sql.Add(cmd, "$dest", dest);
        cmd.ExecuteNonQuery();
        return dest;
    }

    public static void BorrarTodo()
    {
        using var cn = Db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM apu_detalle;
            DELETE FROM apus;
            DELETE FROM precios;
            DELETE FROM proyecto_items;
            DELETE FROM proyectos;
            DELETE FROM clientes;
            DELETE FROM catalogos;
            """;
        cmd.ExecuteNonQuery();
    }

    // ---------------- Mapeos ----------------

    /// <summary>Ejecuta un INSERT/UPDATE y devuelve el id resultante.</summary>
    private static int EjecutarGuardado(SqliteConnection cn, SqliteCommand cmd)
    {
        cmd.ExecuteNonQuery();
        if (cmd.CommandText.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
        {
            using var idCmd = cn.CreateCommand();
            idCmd.CommandText = "SELECT last_insert_rowid();";
            return Convert.ToInt32(idCmd.ExecuteScalar());
        }
        if (cmd.Parameters["$id"] is { Value: not null and not DBNull } p)
            return Convert.ToInt32(p.Value);
        return 0;
    }

    private static PrecioItem MapPrecio(SqliteDataReader r) => new()
    {
        Id = Sql.Int(r, "id"),
        Tipo = Sql.Str(r, "tipo"),
        Codigo = Sql.Str(r, "codigo"),
        Nombre = Sql.Str(r, "nombre"),
        Categoria = Sql.Str(r, "categoria"),
        Unidad = Sql.Str(r, "unidad"),
        Precio = Sql.Dec(r, "precio"),
        Notas = Sql.Str(r, "notas"),
        Actualizado = Sql.Str(r, "actualizado"),
        OrigenCatalogoId = Sql.IntN(r, "origen_catalogo_id")
    };

    private static Apu MapApu(SqliteDataReader r) => new()
    {
        Id = Sql.Int(r, "id"),
        Codigo = Sql.Str(r, "codigo"),
        Nombre = Sql.Str(r, "nombre"),
        Unidad = Sql.Str(r, "unidad"),
        Descripcion = Sql.Str(r, "descripcion"),
        PctHerramienta = Sql.Dec(r, "pct_herramienta"),
        PctDesperdicio = Sql.Dec(r, "pct_desperdicio"),
        Notas = Sql.Str(r, "notas"),
        Actualizado = Sql.Str(r, "actualizado"),
        OrigenCatalogoId = Sql.IntN(r, "origen_catalogo_id")
    };

    private static ApuDetalle MapApuDetalle(SqliteDataReader r) => new()
    {
        Id = Sql.Int(r, "id"),
        ApuId = Sql.Int(r, "apu_id"),
        Tipo = Sql.Str(r, "tipo"),
        PrecioId = Sql.IntN(r, "precio_id"),
        Codigo = Sql.Str(r, "codigo"),
        Nombre = Sql.Str(r, "nombre"),
        Unidad = Sql.Str(r, "unidad"),
        Cantidad = Sql.Dec(r, "cantidad"),
        PrecioUnitario = Sql.Dec(r, "precio_unitario")
    };

    private static Licencia MapLicencia(SqliteDataReader r) => new()
    {
        Id = Sql.Int(r, "id"),
        Codigo = Sql.Str(r, "codigo"),
        Cliente = Sql.Str(r, "cliente"),
        Contacto = Sql.Str(r, "contacto"),
        MaxEquipos = Sql.Int(r, "max_equipos"),
        FechaCreacion = Sql.Str(r, "fecha_creacion"),
        Notas = Sql.Str(r, "notas"),
        EquiposActivos = Sql.Int(r, "equipos_activos")
    };

    private static Proyecto MapProyecto(SqliteDataReader r) => new()
    {
        Id = Sql.Int(r, "id"),
        Nombre = Sql.Str(r, "nombre"),
        ClienteId = Sql.IntN(r, "cliente_id"),
        Direccion = Sql.Str(r, "direccion"),
        Comuna = Sql.Str(r, "comuna"),
        Fecha = Sql.Str(r, "fecha"),
        Estado = Sql.Str(r, "estado"),
        PctGg = Sql.Dec(r, "pct_gg"),
        PctUtilidad = Sql.Dec(r, "pct_utilidad"),
        PctIva = Sql.Dec(r, "pct_iva"),
        Notas = Sql.Str(r, "notas"),
        ElaboradoPor = Sql.Str(r, "elaborado_por")
    };
}
