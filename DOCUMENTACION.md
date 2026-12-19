# VM Electric — Documentación técnica

Documento para entender **cómo está construido y cómo funciona el código** de
VM Electric. Complementa al `README.md` (que explica el uso para el usuario final)
y a `AGENTS.md` (que resume las reglas para agentes y colaboradores).

> El nombre visible del producto es **VM Electric**. El código, el ejecutable y las
> rutas de datos conservan el identificador histórico `PresuElec` (`PresuElec.exe`,
> `%LOCALAPPDATA%\PresuElec`, ensamblado y espacio de nombres `PresuElec`).

---

## 1. Resumen

VM Electric es una aplicación de escritorio **Windows / WPF** para elaborar
presupuestos de instalaciones eléctricas en Chile. Todo el trabajo ocurre en el
equipo del usuario:

- Sin cuentas, sin servidor, sin telemetría y sin llamadas de red.
- Datos en una base **SQLite** local.
- Interfaz y mensajes en **español (es-CL)**.
- Importes en **CLP** con `decimal`.
- Exportación a **PDF**, **Excel** y **CSV**.
- Dos ediciones compiladas del mismo código: **Cliente** y **Vendedor**.

La solución tiene un solo proyecto ejecutable:

```text
PresuElec.sln
└── src/PresuElec/PresuElec.csproj
```

---

## 2. Stack tecnológico

| Tecnología | Versión | Para qué se usa |
|---|---|---|
| **.NET 8** | `net8.0-windows` | Plataforma de ejecución y compilación. |
| **WPF** | incluido en .NET 8 | Interfaz gráfica de escritorio (XAML + code-behind). |
| **C#** | 12 | Lenguaje. `Nullable` e `ImplicitUsings` activos. |
| **Microsoft.Data.Sqlite** | `8.0.11` | Acceso a SQLite sin ORM. Incluye el motor SQLite embebido. |
| **QuestPDF** | `2026.9.2` (licencia Community) | Generación de presupuestos en PDF. |
| **ClosedXML** | `0.105.1` | Generación de planillas `.xlsx`. |
| **System.Text.Json** | BCL de .NET 8 | Serialización de licencias y paquetes de catálogo. |
| **System.Security.Cryptography** | BCL de .NET 8 | AES-256-GCM, PBKDF2-SHA256, ECDSA P-256 y SHA-256. |
| **PowerShell** | Windows | Scripts de publicación, captura de pantalla y firma. |
| **SQLite** | motor embebido | Base de datos local en un solo archivo. |

### Lo que **no** se usa

- No hay framework MVVM (Prism, CommunityToolkit, Caliburn…).
- No hay inyección de dependencias.
- No hay ORM (Entity Framework, Dapper…).
- No hay proyecto de pruebas unitarias ni CI.
- No hay repositorio Git en este proyecto.

La arquitectura es deliberadamente simple: **clases estáticas, code-behind y
eventos**. La verificación automática se hace con `--selftest`.

---

## 3. Arquitectura general

```text
┌─────────────────────────────────────────────────────────────┐
│ App.xaml.cs                                                 │
│  cultura es-CL · QuestPDF · --selftest · activación · --view │
└───────────────────────────┬─────────────────────────────────┘
                            │
┌───────────────────────────▼─────────────────────────────────┐
│ MainWindow.xaml(.cs)                                        │
│  barra lateral · caché de vistas · navegación · títulos      │
└───────────────────────────┬─────────────────────────────────┘
                            │ ContentControl
┌───────────────────────────▼─────────────────────────────────┐
│ Views/  (UserControl + code-behind)                         │
│  Presupuestos · APUs · Precios · Clientes · Catálogos …      │
│  Dialogs/ (selección, activación, licencias)                 │
└───────────────────────────┬─────────────────────────────────┘
                            │ modelos y eventos
┌───────────────────────────▼─────────────────────────────────┐
│ Models/Models.cs                                            │
│  ObservableObject · cálculos APU y presupuesto               │
└───────────────────────────┬─────────────────────────────────┘
                            │ llamadas estáticas
┌───────────────────────────▼─────────────────────────────────┐
│ Services/                                                   │
│  ExportService · CatalogPackService · LicenseService …       │
└───────────────────────────┬─────────────────────────────────┘
                            │
┌───────────────────────────▼─────────────────────────────────┐
│ Data/Repo.cs  →  Data/Db.cs  →  SQLite                      │
│  CRUD · esquema · conexión · respaldo/restauración           │
└─────────────────────────────────────────────────────────────┘
```

Regla clave: **las vistas nunca escriben SQL**. Todo el acceso a datos pasa por
`Repo`, y este usa `Db.Open()` para abrir una conexión por operación.

---

## 4. Arranque de la aplicación

El punto de entrada es `src/PresuElec/App.xaml.cs` (`OnStartup`). El orden es:

1. **`ShutdownMode.OnExplicitShutdown`** mientras arranca. Así la ventana de
   activación no se convierte en `MainWindow` y no cierra la app al terminar.
2. **Cultura `es-CL`** para hilos, UI y formato de fechas/números.
3. **Licencia QuestPDF Community** (`QuestPDF.Settings.License`).
4. **Modo `--selftest`** (si viene en los argumentos):
   - Crea una carpeta temporal y define `PRESUELEC_DATA_DIR` para no tocar datos
     reales.
   - Ejecuta `SelfTest.Run(...)`.
   - Escribe el log en `%TEMP%\presuelec_selftest.log`.
   - Cierra con código 0 **aunque haya fallas** (hay que leer el log).
5. **`Db.Initialize()`**: crea tablas, índices y aplica migraciones aditivas. Si
   falla, muestra un mensaje y cierra.
6. **Activación** (solo edición Cliente):
   - En `DEBUG`, `--view=...` omite la activación para poder hacer QA visual.
   - En Release, si `LicenseService.EstaActivado()` es `false`, abre
     `ActivacionWindow`. Si el usuario cancela, la app se cierra.
   - La edición Vendedor nunca se activa.
7. **`new MainWindow()`** y `Show()`.
8. **`--view=<clave>`**: navega a esa pantalla cuando la ventana termina de
   cargar. Claves: `inicio`, `presupuestos`, `apu`, `materiales`, `mano_obra`,
   `equipos`, `clientes`, `catalogos`, `licencia`, `config`.
9. **`ShutdownMode.OnMainWindowClose`** para el comportamiento normal.

También hay manejadores globales de excepciones (`DispatcherUnhandledException`
y `AppDomain.UnhandledException`) que muestran un mensaje amigable.

---

## 5. Navegación y ciclo de vida de las vistas

`MainWindow` mantiene un diccionario `_views` con las pantallas ya creadas:

```csharp
private readonly Dictionary<string, FrameworkElement> _views = new();
```

- `Navigate(key)` guarda cambios pendientes de la vista actual, crea la vista si
  no existe, la asigna a `ContentHost.Content`, actualiza título/subtítulo y
  marca el botón activo.
- Si la vista implementa `IRefreshable`, llama a `RefreshData()` cada vez que se
  entra. Esto recarga datos desde SQLite y evita trabajar con copias viejas.
- `GuardarVistaActual()` solo actúa sobre las pantallas que editan en línea:
  `PresupuestosView.GuardarPendiente()` y `ApusView.GuardarPendiente()`.
- Al cerrar la ventana (`Closing`) también se guardan los borradores pendientes.

Cada pantalla es un `UserControl` con su `.xaml` y `.xaml.cs`. El patrón habitual:

1. `ObservableCollection<T>` con los datos.
2. `ICollectionView` + `Filter` para el buscador.
3. `DataGrid` para edición en línea.
4. `CellEditEnding` o `LostFocus` para persistir el cambio.
5. `MessageBox` para confirmaciones.
6. Diálogos en `Dialogs/` para seleccionar APUs, precios, clientes, etc.

### Vista según edición

En `MainWindow.Navigate`:

```csharp
"licencia" => Edicion.EsVendedor ? new LicenciasView() : new MiLicenciaView()
```

Además, la edición Vendedor cambia el título de la ventana y el texto del menú a
“Licencias de clientes”. `CatalogosView` oculta la tarjeta de creación de
paquetes cuando `Edicion.EsVendedor` es `false`.

---

## 6. Modelo de dominio y cálculos

Todo está en `Models/Models.cs`.

### 6.1 `ObservableObject`

Implementación mínima de `INotifyPropertyChanged`:

- `Set(ref campo, valor)` asigna y notifica solo si el valor cambió.
- `Raise(nombre)` notifica propiedades calculadas.

No se usa `INotifyPropertyChanged` manual en cada clase ni frameworks externos.

### 6.2 Clases principales

| Clase | Representa |
|---|---|
| `PrecioItem` | Material, mano de obra o equipo del catálogo. |
| `Apu` | Análisis de precio unitario, con `Detalles` (insumos). |
| `ApuDetalle` | Insumo dentro de un APU: tipo, cantidad y precio unitario. |
| `Cliente` | Datos de contacto. |
| `Proyecto` | Presupuesto: cliente, ítems, porcentajes y totales. |
| `ProyectoItem` | Partida del presupuesto. |
| `Catalogo` | Registro de un catálogo `.presuelec` instalado. |
| `Licencia` / `Activacion` | Registro del vendedor para activaciones. |
| `LicenciaLocal` | Activación verificada en este PC (`licencia.json`). |

`TiposPrecio` centraliza las constantes `material`, `mano_obra` y `equipo`, y sus
etiquetas en español.

### 6.3 Fórmulas

**APU** (`Apu.Recalcular`):

```text
CostoMaterial   = Σ subtotales de insumos tipo material
CostoManoObra   = Σ subtotales de insumos tipo mano_obra
CostoEquipo     = Σ subtotales de insumos tipo equipo
Desperdicio     = CostoMaterial × PctDesperdicio / 100
Herramienta     = CostoManoObra × PctHerramienta / 100
CostoDirecto    = CostoMaterial + Desperdicio + CostoManoObra
                + Herramienta + CostoEquipo
```

**Presupuesto** (`Proyecto.Recalcular`):

```text
CostoDirecto    = Σ subtotales de las partidas
GastosGenerales = CostoDirecto × PctGg / 100
Utilidad        = (CostoDirecto + GastosGenerales) × PctUtilidad / 100
Subtotal        = CostoDirecto + GastosGenerales + Utilidad
IVA             = Subtotal × PctIva / 100      (19 % por defecto)
Total           = Subtotal + IVA
```

Todos los importes usan `decimal` y `Math.Round(..., 2)`. La UI muestra CLP sin
decimales con `Formato.Moneda`.

**Ejemplo fijado en el selftest:** partida de 2 × $1.000, GG 10 %, utilidad 15 %,
IVA 19 %:

```text
CD = 2.000 · GG = 200 · UT = 330 · Subtotal = 2.530 · IVA = 480,7 · Total = 3.010,7
```

### 6.4 Propagación de cambios

- `Proyecto.AttachItem(item)` escucha cambios de `Cantidad` y `PrecioUnitario`
  y llama a `Recalcular()`.
- `Apu.AttachDetalle(detalle)` hace lo mismo con los insumos.
- Al cargar datos desde la base, `Repo` vuelve a enganchar los eventos y
  recalcula, de modo que la lista y el editor muestran los totales reales.

---

## 7. Persistencia

### 7.1 Rutas

`Data/Db.cs` define `AppPaths`:

```text
%LOCALAPPDATA%\PresuElec\presuelec.db     base de datos
%LOCALAPPDATA%\PresuElec\respaldos\       respaldos
%LOCALAPPDATA%\PresuElec\licencia.json    activación local
%LOCALAPPDATA%\PresuElec\equipo.id        respaldo del identificador de equipo
```

La variable de entorno `PRESUELEC_DATA_DIR` reemplaza la carpeta de datos. Es la
que usa el selftest y también sirve para pruebas o para llevar la base en un
pendrive.

### 7.2 Conexión

`Db.Open()` crea una conexión nueva por operación con:

- `Mode = ReadWriteCreate`
- `Cache = Shared`
- `PRAGMA foreign_keys = ON`
- `PRAGMA journal_mode = WAL`

No hay conexión global ni pool administrado a mano. SQLite y el sistema operativo
se encargan del bloqueo. La app no está pensada para edición simultánea desde dos
equipos.

### 7.3 Esquema

`Db.Initialize()` usa `CREATE TABLE IF NOT EXISTS` y `CREATE INDEX IF NOT EXISTS`:

| Tabla | Contenido |
|---|---|
| `precios` | Materiales, mano de obra y equipos. `tipo` distingue la categoría. |
| `apus` | Cabecera del APU y porcentajes. |
| `apu_detalle` | Insumos del APU. FK a `apus` con `ON DELETE CASCADE`. |
| `clientes` | Datos de contacto. |
| `proyectos` | Presupuesto y porcentajes. |
| `proyecto_items` | Partidas. FK a `proyectos` con `ON DELETE CASCADE`. |
| `catalogos` | Catálogos `.presuelec` instalados. |
| `config` | Pares clave/valor de configuración. |
| `licencias` | Registro de licencias del vendedor. |
| `activaciones` | Equipos activados por licencia. |

Los importes se guardan como `REAL` (limitación de SQLite) y se leen a `decimal`
con `Sql.Dec`. Las fechas se guardan como texto `yyyy-MM-dd HH:mm` con
`Db.Hoy()`.

### 7.4 Migraciones

`EnsureColumn(tabla, columna, definición)` consulta `PRAGMA table_info` y agrega
la columna con `ALTER TABLE` si no existe. Es el mecanismo para bases creadas con
versiones anteriores. Al agregar una columna hay que actualizar **ambos**:
`CREATE TABLE` y `EnsureColumn`.

### 7.5 Respaldos

- **Crear:** `Repo.BackupDatabase()` ejecuta `VACUUM INTO` y deja el archivo en
  `respaldos\presuelec_yyyyMMdd_HHmmss.db`. Es una copia consistente incluso con
  WAL activo.
- **Restaurar:** `ConfigView` copia el archivo elegido sobre `presuelec.db` y
  elimina `-wal` y `-shm`. Pide confirmación y avisa que hay que reiniciar.
- **Borrar todo:** `Repo.BorrarTodo()` vacía precios, APUs, partidas, proyectos,
  clientes y catálogos (no toca configuración ni licencias).

### 7.6 Configuración

`Repo.GetConfig` / `Repo.SetConfig` leen y escriben la tabla `config`. Las claves
de empresa se exponen a través de `Services/ExportService.cs` (`Empresa`), por
ejemplo `empresa_nombre`, `empresa_rut`, `empresa_logo` o
`presupuesto_validez`.

---

## 8. Servicios

### 8.1 `ExportService`

Genera los tres formatos del presupuesto y los CSV de precios.

| Método | Detalle |
|---|---|
| `ExportPdf` | QuestPDF, A4, márgenes de 1,2 cm. Diseño de formulario: cabecera con título, folio, badge `ORIGINAL`; logo de la empresa como marca de agua tenue en cada página; secciones numeradas con barra celeste; datos del cliente/obra con líneas punteadas; tabla compacta con encabezado repetido y filas que no se cortan entre páginas; resumen de totales en cajas con el total en amarillo; observaciones/condiciones; firmas (elaborado por / cliente). Pie con datos de la empresa y paginación. |
| `ExportExcel` | ClosedXML. Encabezado y tabla con la misma paleta celeste, fórmula `=E*F` por fila, totales con fila final amarilla, observaciones y fila congelada. |
| `ExportCsv` | CSV con `sep=;`, encabezados en español y totales al final. UTF-8 con BOM. |
| `ExportPreciosCsv` | Lista de precios de un tipo (`material`, `mano_obra`, `equipo`). |
| `ImportPreciosCsv` | Importa precios aceptando `;` o `,` y montos en formato chileno o internacional. |

`Formato` centraliza la cultura `es-CL` y los formatos de moneda, número y
cantidad.

### 8.2 `CatalogPackService` — catálogos `.presuelec`

Un catálogo contiene **solo precios y APUs**; nunca clientes, proyectos,
configuración ni datos de empresa.

Formato del archivo (JSON):

```json
{
  "Format": "presuelec-catalog",
  "FormatVersion": 1,
  "Meta": { "Nombre": "...", "Version": "...", "Proveedor": "...",
            "Descripcion": "...", "Creado": "...", "RequiereLicencia": true,
            "Precios": 0, "Apus": 0 },
  "Crypto": { "Alg": "AES-256-GCM", "Kdf": "PBKDF2-SHA256",
              "Iterations": 200000, "Salt": "...", "Nonce": "...", "Tag": "..." },
  "Payload": "<base64 del JSON cifrado>"
}
```

Cifrado:

1. La clave de licencia se deriva con **PBKDF2-SHA256**, 200.000 iteraciones y
   `salt` aleatorio de 16 bytes, produciendo una clave de 32 bytes.
2. El contenido se cifra con **AES-256-GCM** usando `nonce` de 12 bytes y `tag`
   de 16 bytes.
3. La clave de licencia **no se guarda** dentro del paquete.

Importación (`ImportPack`):

- Verifica el campo `Format`.
- Descifra; si la clave es incorrecta lanza un mensaje claro.
- Crea el registro en `catalogos`.
- **No sobrescribe**: omite precios con el mismo `tipo` + `codigo` y APUs con el
  mismo `codigo`.
- Los APUs importados conservan sus insumos y se enlazan a los precios por
  `tipo|codigo` cuando es posible.
- Marca el origen con `origen_catalogo_id`.

`GenerarClave()` produce claves con formato `PRE-XXXX-XXXX-XXXX-XXXX`.

### 8.3 `LicenseService` — activación sin conexión

**Código de equipo**

1. Lee `MachineGuid` desde
   `HKLM\SOFTWARE\Microsoft\Cryptography` (vista 64 bits).
2. Si no puede, usa o crea `equipo.id` en la carpeta de datos.
3. Calcula `SHA-256("PresuElec-v1|" + guid)` y toma los primeros 8 bytes en
   hexadecimal.
4. Los muestra como `XXXX-XXXX-XXXX-XXXX`.

**Token de activación**

```text
base64url(payload JSON) + "." + base64url(firma ECDSA P-256)
```

Payload firmado:

```json
{ "v": 1, "lic": "LIC-...", "cli": "Cliente", "eq": "XXXX-XXXX-XXXX-XXXX",
  "slot": 1, "max": 2, "fec": "yyyy-MM-dd" }
```

- La firma es **ECDSA P-256 con SHA-256** en formato IEEE P1363.
- La clave **pública** está incluida en la app (`Services/LicenseKeys.cs`).
- La clave **privada** vive en `tools/vendedor.key` y solo se copia a la
  compilación Vendedor.
- El token **no está cifrado**: el payload se puede leer, pero no modificar sin
  invalidar la firma.

**Verificación local**

- `LicenciaActual()` lee `licencia.json`, verifica la firma y comprueba que el
  equipo del token coincida con el código de este PC.
- `GuardarActivacion(token)` valida, compara el equipo y guarda el token.
- `BorrarActivacionLocal()` elimina `licencia.json`.

**Límite de equipos**

El máximo de equipos (`max_equipos`, 2 por defecto) se controla en el registro
del vendedor, en `Repo.RegistrarActivacion`, dentro de una transacción:

- rechaza equipos duplicados,
- rechaza si la licencia ya está completa,
- asigna el siguiente `slot`.

Al ser un esquema sin conexión, una clave ya emitida no se puede revocar a
distancia. “Liberar equipo” solo habilita un cupo nuevo en el registro del
vendedor.

### 8.4 `Edicion`

La edición se decide **al compilar**, no en tiempo de ejecución:

```xml
<Edicion Condition="'$(Edicion)' == ''">Cliente</Edicion>
<DefineConstants Condition="'$(Edicion)' == 'Vendedor'">$(DefineConstants);EDICION_VENDEDOR</DefineConstants>
```

```csharp
#if EDICION_VENDEDOR
    public static readonly bool EsVendedor = true;
#else
    public static readonly bool EsVendedor = false;
#endif
```

Consecuencias:

- La edición Cliente **no incluye** la clave privada ni la UI de creación de
  catálogos.
- La edición Vendedor copia `tools/vendedor.key` a la carpeta de salida.
- El `.csproj` tiene targets que borran `vendedor.key` al compilar/publicar
  Cliente, incluso si antes se compiló Vendedor en la misma carpeta.

### 8.5 `DemoDataService`

Carga datos de ejemplo chilenos: materiales, mano de obra, equipos, APUs y un
catálogo de prueba. Es idempotente por código: si un precio o APU ya existe, no
lo duplica. Solo se ejecuta cuando el usuario pulsa **Cargar datos de ejemplo**.

### 8.6 `SelfTest`

Se ejecuta con `--selftest`. Cubre:

1. Carga de datos de ejemplo y configuración de empresa.
2. Cálculo de APU.
3. Cálculo de presupuesto con valores exactos.
4. Exportación PDF, Excel y CSV (existencia y tamaño).
5. Paquete de catálogo: crear, leer metadatos, rechazar clave incorrecta,
   importar, comprobar que no incluye clientes/proyectos y que los APUs conservan
   insumos.
6. Actualización de registros.
7. Respaldo de base.
8. Construcción de `MainWindow` y navegación por todas las vistas.
9. Licencias: cupos, duplicados, liberar equipo, firma, token alterado y
   rechazo de una clave de otro equipo.

En la edición Cliente comprueba que **no** exista la clave privada; en Vendedor
prueba la firma y la activación local.

---

## 9. Flujos funcionales paso a paso

### 9.1 Crear un presupuesto

1. Al entrar a **Presupuestos**, `PresupuestosView.RefreshData()` carga la lista y
   llama a `NuevoBorrador()`: el editor queda en blanco (fecha de hoy, estado
   `Borrador`, IVA 19 %) sin precargar el último presupuesto editado.
2. `MainWindow.AbrirNuevoPresupuesto()` (o el botón **+ Nuevo presupuesto**)
   navega a `presupuestos` y llama a `PresupuestosView.NuevoProyecto()`.
3. `NuevoProyecto()` crea un `Proyecto` con nombre `Nuevo presupuesto`, fecha de
   hoy, estado `Borrador` e IVA 19 %, y lo guarda con `Repo.SaveProyecto`.
4. Se agrega a la colección en memoria, se selecciona y se abre el editor.
   El borrador en blanco del punto 1 no se guarda hasta que el usuario escribe
   datos, agrega una partida o pulsa **Guardar**; así navegar no crea registros
   vacíos.
5. El usuario elige cliente, completa datos y agrega partidas:
   - **Desde APU:** `SeleccionarApuDialog` → se copia código, descripción, unidad
     y costo directo del APU como precio unitario.
   - **Desde catálogo:** `SeleccionarPrecioDialog` con selector de tipo
     (materiales / mano de obra / equipos) → se copia código, nombre, unidad y
     precio del insumo como `ProyectoItem` independiente. Sirve para presupuestar
     materiales y mano de obra por separado cuando el APU no acomoda.
   - **Manual:** se crea un `ProyectoItem` vacío.
6. Cada cambio de cantidad o precio recalcula totales vía `AttachItem`.
7. Al guardar o cambiar de pantalla, `GuardarPendiente()` persiste el proyecto y
   todas sus partidas.
8. Al eliminar un presupuesto, `EliminarProyecto_Click` borra el registro y
   selecciona automáticamente el siguiente de la lista (o el anterior si era el
   último) para poder seguir eliminando sin volver a hacer clic. El borrador que
   todavía no está en la base solo se descarta; si tiene datos sin guardar, pide
   confirmación.
9. Los botones **PDF**, **Excel** y **CSV** del editor exportan el presupuesto
   con `ExportService` (recibe el `Proyecto` y el nombre del cliente).

### 9.2 Editar un APU

1. `ApusView.RefreshData()` carga `Repo.GetApus()`; `Repo` hidrata todos los
   detalles y recalcula.
2. Al seleccionar un APU se muestra el editor con sus insumos.
3. Agregar un insumo abre `SeleccionarPrecioDialog`, copia precio y unidad, y
   crea un `ApuDetalle`.
4. Cambiar cantidad/precio recalcula el APU.
5. `Actualizar precios` usa `Repo.RefrescarPreciosApu` para volver a leer del
   catálogo los precios enlazados.
6. `GuardarPendiente()` guarda cabecera y detalles antes de navegar o cerrar.

### 9.3 Importar un catálogo

1. `CatalogosView.Seleccionar_Click` abre el archivo y muestra sus metadatos con
   `CatalogPackService.ReadMeta`.
2. El usuario escribe la clave de licencia.
3. `Importar_Click` llama a `ImportPack`.
4. Se descifra, se crea el catálogo y se insertan precios/APUs omitiendo
   duplicados.
5. La tabla de catálogos instalados se refresca.

### 9.4 Emitir y usar una activación

**Vendedor**

1. Crea una `Licencia` con cliente y máximo de equipos.
2. Pega el código de equipo del cliente en `ActivarEquipoDialog`.
3. `Repo.RegistrarActivacion` valida cupo y duplicados.
4. `LicenseService.GenerarClaveActivacion` firma el payload y devuelve el token.
5. El vendedor copia o guarda la clave y la entrega al cliente.

**Cliente**

1. Al abrir la app sin activación, ve su código de equipo.
2. Pega la clave en `ActivacionWindow`.
3. `LicenseService.GuardarActivacion` verifica firma y equipo, y escribe
   `licencia.json`.
4. En arranques posteriores, `EstaActivado()` vuelve a verificar el token.

### 9.5 Respaldo y restauración

- **Respaldo:** `Repo.BackupDatabase()` con `VACUUM INTO`.
- **Restauración:** `ConfigView.Restaurar_Click` copia el `.db`, borra `-wal` y
  `-shm`, y pide reiniciar la aplicación.

---

## 10. Ediciones y publicación

| Edición | Se compila con | Puede importar catálogos | Puede crear catálogos | Requiere activación |
|---|---|:---:|:---:|:---:|
| **Cliente** (por defecto) | `dotnet build` | Sí | No | Sí |
| **Vendedor** | `-p:Edicion=Vendedor` | Sí | Sí | No |

Scripts:

```powershell
# Copia personal del vendedor (no distribuir)
powershell -ExecutionPolicy Bypass -File tools\publicar-vendedor.ps1

# Copia para clientes
powershell -ExecutionPolicy Bypass -File tools\publicar-cliente.ps1
```

`tools/publicar.ps1` ejecuta `dotnet publish` en Release, `win-x64`,
`--self-contained true`, `PublishSingleFile=false`, copia el `README.md` y, si la
edición no es Vendedor, elimina `vendedor.key` de la salida. Con `-Zip` genera el
comprimido.

> **Seguridad:** `tools/vendedor.key` es la clave privada de firma. No debe
> distribuirse ni incluirse en el ZIP de Cliente. Si se pierde, las copias ya
> publicadas no podrán aceptar activaciones nuevas.

---

## 11. Pruebas y QA

```powershell
# Compilar
dotnet build

# Selftest (leer el log, no el código de salida)
cd src\PresuElec\bin\Debug\net8.0-windows
dotnet PresuElec.dll --selftest
# Log: %TEMP%\presuelec_selftest.log → debe decir "RESULTADO: TODO OK"

# Selftest de la edición vendedor
dotnet build -p:Edicion=Vendedor
cd src\PresuElec\bin\Debug\net8.0-windows
dotnet PresuElec.dll --selftest

# Volver a Cliente antes de publicar o capturar
dotnet build
```

Consideraciones:

- `--selftest` **siempre termina con código 0**, incluso con FAIL.
- `bin/` y `obj/` se comparten entre ediciones. Tras compilar Vendedor hay que
  recompilar Cliente antes de publicar o capturar.
- El selftest usa una carpeta temporal y no toca la base real.

QA visual:

```powershell
powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -View presupuestos -Out "$env:TEMP\qa.png"
```

El script usa `PRESUELEC_DATA_DIR=%TEMP%\presuelec_qa`, abre la app con
`--view=...`, espera la ventana y captura con `PrintWindow`.

---

## 12. Mapa de archivos: dónde tocar cada cosa

| Quiero cambiar… | Archivo |
|---|---|
| Arranque, cultura, `--selftest`, `--view`, activación inicial | `App.xaml.cs` |
| Menú lateral, navegación, caché de vistas | `MainWindow.xaml`, `MainWindow.xaml.cs` |
| Fórmulas de APU o presupuesto | `Models/Models.cs` + `Services/SelfTest.cs` |
| Columnas o tablas de la base | `Data/Db.cs` (`CREATE TABLE` + `EnsureColumn`) |
| CRUD, respaldo, restauración, conteos | `Data/Repo.cs` |
| PDF, Excel, CSV | `Services/ExportService.cs` |
| Catálogos `.presuelec` y cifrado | `Services/CatalogPackService.cs` |
| Código de equipo, firma y activación | `Services/LicenseService.cs` |
| Clave pública ECDSA | `Services/LicenseKeys.cs` |
| Diferencia Cliente / Vendedor | `Services/Edicion.cs`, `PresuElec.csproj` |
| Datos de ejemplo | `Services/DemoDataService.cs` |
| Pruebas automáticas | `Services/SelfTest.cs` |
| Paleta, estilos, botones, tarjetas | `Themes/Styles.xaml` |
| Icono del ejecutable y logos de marca | `Assets/` + `PresuElec.csproj` (`ApplicationIcon`, `Resource`) |
| Pantallas y diálogos | `Views/`, `Dialogs/` |
| Publicación y capturas | `tools/*.ps1` |

### Agregar una vista nueva

1. Crear `Views/MiVista.xaml` y `Views/MiVista.xaml.cs` (idealmente
   `IRefreshable`).
2. Registrarla en el `switch` de `MainWindow.Navigate`.
3. Agregar su entrada en `_meta`.
4. Agregar el botón en `MainWindow.xaml` y en el arreglo `botones` de
   `MainWindow.Navigate`.
5. Agregar la clave a la lista de vistas de `SelfTest`.
6. Si edita en línea, implementar `GuardarPendiente()` y llamarla desde
   `MainWindow.GuardarVistaActual()`.

### Agregar una columna

1. Agregar la columna al `CREATE TABLE` en `Db.Initialize`.
2. Agregar `EnsureColumn(...)` para bases existentes.
3. Mapearla en `Repo` (lectura y escritura).
4. Agregarla al modelo si corresponde.
5. Actualizar el selftest si afecta cálculos o exportaciones.

---

## 13. Convenciones y decisiones de diseño

- **Idioma:** dominio, UI, mensajes y comentarios en español
  (`PrecioItem`, `Apu`, `Proyecto`, `Recalcular`, `GuardarPendiente`).
- **Nombres:** clases, métodos y propiedades en `PascalCase`; campos privados
  con `_`.
- **Dinero:** siempre `decimal` y `Math.Round(..., 2)`. Nunca `double` para
  importes.
- **Datos:** toda consulta pasa por `Repo` y `Db`/`AppPaths`.
- **Modelos:** heredan de `ObservableObject` y usan `Set`/`Raise`.
- **Estilos:** usar claves de `Themes/Styles.xaml` (`Primary`, `CardBrush`,
  `MutedBrush`, `H1`, `H2`, etc.). Evitar colores y fuentes hardcodeadas en XAML.
  El estilo implícito de `TextBlock` no fija `Foreground`: el color se hereda de
  la ventana y de las plantillas. Fijarlo ahí oculta el texto de los botones
  sobre fondos de color.
- **Sin red:** no agregar llamadas HTTP, telemetría ni actualizaciones
  automáticas.
- **Sin ORM ni MVVM framework:** se prioriza simplicidad y bajo acoplamiento.
- **Una conexión por operación:** evita estado compartido y problemas de hilos.
- **Migraciones aditivas:** nunca se eliminan columnas automáticamente.

---

## 14. Seguridad y límites del modelo

- **Catálogos:** el contenido está cifrado con AES-256-GCM; sin la clave no se
  puede leer. La clave se guarda en la tabla `catalogos` y se muestra enmascarada
  en la UI.
- **Activaciones:** el token está firmado, no cifrado. El payload es legible,
  pero cualquier alteración invalida la firma.
- **Ediciones:** la separación Cliente/Vendedor es de **funciones**, no una
  protección criptográfica del programa. La edición Vendedor simplemente no se
  distribuye.
- **Límite de equipos:** se controla en el registro del vendedor. Sin conexión no
  existe revocación remota.
- **Datos locales:** la base no está cifrada; la privacidad depende de la
  seguridad de la sesión de Windows del usuario.
- **Respaldos:** son copias completas de la base; conviene guardarlos en un lugar
  seguro.

---

## 15. Comandos de referencia rápida

```powershell
# Desarrollo
dotnet build
dotnet run --project src\PresuElec
dotnet run --project src\PresuElec -- --view=presupuestos

# Edición vendedor
dotnet build -p:Edicion=Vendedor

# Selftest
dotnet build
cd src\PresuElec\bin\Debug\net8.0-windows
dotnet PresuElec.dll --selftest
# Revisar: %TEMP%\presuelec_selftest.log

# Publicar
powershell -ExecutionPolicy Bypass -File tools\publicar-vendedor.ps1
powershell -ExecutionPolicy Bypass -File tools\publicar-cliente.ps1

# QA visual
powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -View presupuestos -Out "$env:TEMP\qa.png"
```
