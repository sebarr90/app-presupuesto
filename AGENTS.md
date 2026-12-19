# VM Electric — Guía para agentes

Aplicación de escritorio **Windows / WPF** para presupuestos de instalaciones
eléctricas en Chile. El nombre visible es **VM Electric**; el ejecutable, las rutas
de datos y el espacio de nombres conservan el identificador histórico `PresuElec`.
Todo es local: sin cuentas, sin telemetría y sin llamadas de red. La interfaz y los
mensajes van en **español (es-CL)** y la moneda es **CLP**.

Documentación de detalle: `README.md` (uso) y `DOCUMENTACION.md` (arquitectura y
flujos). Este archivo es el resumen operativo para agentes.

## Stack

- **.NET 8** (`net8.0-windows`), WPF, C# con `Nullable` e `ImplicitUsings` activos.
- **SQLite** con `Microsoft.Data.Sqlite` (una base local, sin ORM).
- **QuestPDF** (licencia Community) para PDF y **ClosedXML** para Excel.
- Sin frameworks MVVM: se usa code-behind, eventos y `ObservableObject` propio.
- No hay proyecto de pruebas, CI, linter ni formatter configurados; la
  verificación es `--selftest` (ver abajo).
- Sin repositorio Git: no hay ramas, PR ni historial que consultar.

## Comandos

```powershell
# Compilar / ejecutar en desarrollo (edición Cliente por defecto)
dotnet build
dotnet run --project src\PresuElec

# Abrir una pantalla concreta en desarrollo (solo Debug; ver claves abajo)
dotnet run --project src\PresuElec -- --view=presupuestos

# Edición vendedor (crea catálogos y firma activaciones)
dotnet build -p:Edicion=Vendedor

# Pruebas automáticas: compila primero y ejecuta el binario de Debug
dotnet build
cd src\PresuElec\bin\Debug\net8.0-windows
dotnet PresuElec.dll --selftest
# Log: %TEMP%\presuelec_selftest.log — debe decir "RESULTADO: TODO OK"

# Publicar para distribuir
powershell -ExecutionPolicy Bypass -File tools\publicar-vendedor.ps1
powershell -ExecutionPolicy Bypass -File tools\publicar-cliente.ps1
# Sin interacción (las anteriores terminan con Read-Host):
powershell -ExecutionPolicy Bypass -File tools\publicar.ps1 -Edicion Cliente -Zip

# QA visual (no compila: usa el EXE Debug existente; datos en %TEMP%\presuelec_qa)
powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -View presupuestos -Out "$env:TEMP\qa.png"
```

- `--selftest` **siempre termina con código 0**, incluso con FAIL: hay que leer el
  log y buscar `RESULTADO: TODO OK` (se sobrescribe en cada corrida). No existe
  filtro para correr una sola prueba; `dotnet test` no aplica. La prueba también
  construye `MainWindow` y navega todas las vistas, así que los errores de XAML
  aparecen ahí.
- Con `-p:Edicion=Vendedor` el selftest añade las pruebas de firma/activación; con
  Cliente comprueba que no se incluya la clave privada. Si tocas licencias, corre ambos.
- `bin/` y `obj/` se comparten entre ediciones: tras compilar Vendedor, recompila
  Cliente antes de capturar o publicar. El target solo borra `vendedor.key`; el
  binario sigue siendo Vendedor hasta recompilar.
- `publicar-cliente.ps1` y `publicar-vendedor.ps1` terminan con `Read-Host`: en un
  shell automatizado usa `tools\publicar.ps1 -Edicion Cliente -Zip` (o `-Edicion
  Vendedor`). Los artefactos van a `dist\PresuElec-Cliente-win-x64` o
  `dist\PresuElec-Vendedor-win-x64` (y su `.zip`).

Claves de `--view`: `inicio`, `presupuestos`, `apu`, `materiales`, `mano_obra`,
`equipos`, `clientes`, `catalogos`, `licencia`, `config`.
`--view` solo omite la ventana de activación en compilaciones **Debug**.

## Mapa del proyecto

```text
src/PresuElec/
  App.xaml(.cs)                 Arranque, cultura es-CL, --selftest, --view
  MainWindow.xaml(.cs)          Navegación lateral y registro de vistas
  Models/Models.cs              Modelos y cálculos (APU, presupuesto, totales)
  Data/Db.cs                    Rutas (AppPaths), esquema SQLite y conexión
  Data/Repo.cs                  Todo el CRUD, respaldo/restauración y conteos
  Services/ExportService.cs     PDF (QuestPDF), Excel (ClosedXML) y CSV
  Services/CatalogPackService.cs Paquetes .presuelec cifrados
  Services/LicenseService.cs    Código de equipo, firma/verificación de claves
  Services/LicenseKeys.cs       Clave pública ECDSA incluida en la app
  Services/Edicion.cs           Edición compilada (Cliente / Vendedor)
  Services/DemoDataService.cs   Datos de ejemplo chilenos
  Services/SelfTest.cs          Pruebas automáticas (--selftest)
  Views/                        Pantallas (cada una con .xaml y .xaml.cs)
  Dialogs/                      Selectores, activación y licencias
  Themes/Styles.xaml            Paleta y estilos de diseño
  Assets/                       Icono del ejecutable y logos de marca (VM Electric)
tools/                          Scripts de publicación/captura y clave privada
```

Notas que no se ven en los nombres:

- En la UI se habla de “presupuesto”; en el código y la BD es `Proyecto` (tabla
  `proyectos`).
- Materiales, mano de obra y equipos son filas de `precios` con `Tipo`
  (`TiposPrecio`); las tres pantallas reutilizan `PreciosView`.
- La clave `licencia` abre `LicenciasView` en la edición Vendedor y
  `MiLicenciaView` en Cliente.

## Convenciones de código

- **Idioma:** UI, mensajes, comentarios y nombres de dominio en español
  (`PrecioItem`, `Apu`, `Proyecto`, `Cliente`, `Recalcular`, `GuardarPendiente`).
- **Dinero:** siempre `decimal` y `Math.Round(..., 2)`. En pantalla se muestra CLP
  sin decimales. No introduzcas `double` para importes. SQLite guarda los importes
  como `REAL`; se leen a `decimal` con `Sql.Dec`.
- **Datos:** nunca escribas SQL en una vista. Todo acceso pasa por `Repo` (estático)
  y `Db`/`AppPaths`. Respeta `PRESUELEC_DATA_DIR` para datos alternativos.
- **Respaldos:** usa `Repo.BackupDatabase()` (`VACUUM INTO`); no copies el `.db`
  directamente mientras el WAL está activo.
- **Esquema:** `Db.Initialize` usa `CREATE TABLE IF NOT EXISTS` y migra columnas
  con `EnsureColumn`. Al agregar una columna, actualiza ambos para bases existentes.
- **Modelos:** heredan de `ObservableObject` y usan `Set(ref campo, valor)`; los
  cálculos se disparan en `Recalcular()` / `AttachItem` / `AttachDetalle`.
- **Navegación:** una vista nueva se registra en `MainWindow.Navigate` (switch,
  `_meta` y el arreglo `botones` para el estado activo), en su botón de
  `MainWindow.xaml` y en la lista de vistas de `SelfTest`. `MainWindow` cachea las
  vistas en `_views`: implementa `IRefreshable` para recargar al entrar y guarda
  borradores en `GuardarPendiente` si la pantalla edita en línea (hoy Presupuestos y APUs).
- **Arranque:** `App.OnStartup` mantiene `ShutdownMode.OnExplicitShutdown` hasta
  crear `MainWindow`; es intencional para que la ventana de activación no cierre
  la aplicación.
- **Estilos:** usa las claves de `Themes/Styles.xaml` (`Primary`, `CardBrush`,
  `MutedBrush`, `H1`, `H2`, …). Evita colores y fuentes hardcodeadas en XAML.
  Los `TextBox` usan `Tag` como texto de ayuda (marca de agua); no lo uses para
  otra cosa. Para acciones destructivas usa `BtnDanger` (borde rojo), no rosa.
  El estilo implícito de `TextBlock` **no** fija `Foreground`: el color se hereda
  de la ventana y de las plantillas (botones, chips, celdas). Si se fija ahí, el
  texto de los botones se pierde sobre fondos de color.
- **Archivos generados:** no edites `obj/`, `bin/`, `dist/` ni los `*.g.cs`.

## Reglas de negocio (no romper)

- **APU:** costo directo = materiales + % desperdicio sobre materiales + mano de
  obra + % herramienta sobre mano de obra + equipos.
- **Presupuesto:** costo directo → gastos generales (%) → utilidad (%) → subtotal →
  IVA (%) → total. La utilidad se calcula sobre costo directo + gastos generales;
  el IVA, sobre el subtotal. IVA por defecto 19 %.
- Al cambiar cualquiera de estas fórmulas, actualiza `Services/SelfTest.cs` (sus
  valores esperados están fijados) y ejecuta el selftest.

## Ediciones y seguridad

- La edición se elige **al compilar** con `-p:Edicion=Vendedor`; define
  `EDICION_VENDEDOR` y `Edicion.EsVendedor`. No hay flag en tiempo de ejecución.
  Por defecto es **Cliente**.
- La edición **Cliente** solo importa catálogos; nunca debe mostrar la creación de
  paquetes `.presuelec`.
- **`tools/vendedor.key` es la clave privada de firma:** no versionarla, no
  incluirla en builds ni ZIP de Cliente, y respaldarla. Ya está en `.gitignore`.
  En runtime se busca junto al ejecutable
  (`Path.Combine(AppContext.BaseDirectory, "vendedor.key")`); solo el build
  Vendedor la copia.
- Los catálogos `.presuelec` contienen solo precios y APUs (nunca clientes ni
  configuración), cifrados con AES-256-GCM y clave derivada por PBKDF2-SHA256
  (200.000 iteraciones).
- Importar un catálogo no sobrescribe: omite precios con el mismo `tipo`+`codigo` y
  APUs con el mismo `codigo`; los APUs importados conservan sus insumos.
- La activación local (`licencia.json`) y el identificador de respaldo (`equipo.id`)
  viven en `AppPaths.DataDir`; `PRESUELEC_DATA_DIR` también los aísla en pruebas.
- No agregues llamadas de red, telemetría ni actualizaciones automáticas.

## Verificación antes de terminar

1. `dotnet build` sin errores ni warnings nuevos.
2. `--selftest` termina con `RESULTADO: TODO OK` en el log.
3. Si tocas licencias o catálogos, repite el selftest con `-p:Edicion=Vendedor`.
4. Pruebas manuales con `--view=<clave>` / `tools\capture.ps1` cuando cambie UI.
5. Nunca uses la base real (`%LOCALAPPDATA%\PresuElec`); apunta
   `PRESUELEC_DATA_DIR` a una carpeta temporal en pruebas (el selftest ya lo hace).
6. Si cambia un flujo o comportamiento visible, actualiza `README.md` y
   `DOCUMENTACION.md`.
