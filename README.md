# VM Electric — Presupuestos de instalaciones eléctricas (Chile)

Aplicación de escritorio para Windows que permite crear presupuestos de instalaciones
eléctricas usando una base local de precios y análisis de precios unitarios (APU).
Todo funciona sin internet y los datos quedan únicamente en el computador del usuario.

> **Nombre interno:** el ejecutable y los archivos conservan el identificador histórico
> `PresuElec` (`PresuElec.exe`, `%LOCALAPPDATA%\PresuElec`, extensión `.presuelec`).
> El nombre visible en la interfaz, la barra de tareas y los documentos es **VM Electric**.

- **Moneda:** peso chileno (CLP), formato `es-CL`.
- **Impuesto:** IVA 19 % configurable por presupuesto.
- **Interfaz:** español.
- **Datos:** 100 % locales, sin cuentas, sin telemetría y sin llamadas de red.

---

## 1. Características

| Módulo | Qué permite hacer |
|---|---|
| **Inicio** | Ver totales del sistema, precios, APUs, clientes y presupuestos. Cargar datos de ejemplo y respaldar la base. |
| **Presupuestos** | Crear presupuestos por cliente, agregar partidas desde APUs, desde el catálogo de precios (materiales, mano de obra o equipos) o manualmente, definir GG, utilidad e IVA, indicar quién lo elaboró y exportar a PDF, Excel o CSV. Al entrar, el formulario queda en blanco para un presupuesto nuevo y los botones **PDF**, **Excel** y **CSV** se destacan con color. |
| **Análisis de precios (APU)** | Armar el costo unitario de una partida con materiales, mano de obra y equipos, incluyendo % de desperdicio y % de herramienta. |
| **Materiales / Mano de obra / Equipos** | Catálogo de precios con búsqueda, filtro por categoría, edición en línea, importación y exportación CSV. |
| **Clientes** | Registrar datos de contacto de clientes. Nunca se incluyen en catálogos exportados. |
| **Catálogos y licencias** | Importar catálogos de precios comprados (`.presuelec`) y, en la edición vendedor, crear paquetes cifrados para vender. |
| **Mi licencia / Licencias de clientes** | En la edición cliente, ver el estado de activación y pegar la clave. En la edición vendedor, crear licencias y generar claves para un máximo de equipos. |
| **Configuración** | Datos de la empresa para el encabezado de los presupuestos (nombre, giro, RUT, dirección y contacto), logo, validez, respaldo y restauración. |

### Cálculos

- **APU:** costo directo = materiales (con % desperdicio) + mano de obra (con % herramienta)
  + equipos.
- **Presupuesto:** costo directo → gastos generales (%) → utilidad (%) → subtotal →
  IVA (%) → total.
- Los importes se muestran en CLP sin decimales.

### Exportación

- **PDF:** documento con estilo de formulario técnico: encabezado con folio, secciones
  numeradas con barra celeste, datos del cliente y la obra, detalle de partidas,
  resumen de totales con el total destacado en amarillo, observaciones/condiciones y
  firmas. El logo configurado se usa como marca de agua tenue en cada hoja y los
  datos de la empresa aparecen en un pie fijo.
- **Excel (`.xlsx`):** planilla con el detalle y los totales del presupuesto, con la
  misma paleta de encabezados y total destacado.
- **CSV:** útil para respaldos o para editar precios en otra herramienta.

---

## 2. Requisitos

- Windows 10 u 11, 64 bits.
- Para la versión publicada **no se necesita instalar .NET**: incluye el runtime.
- Para compilar desde el código: SDK de .NET 8.

---

## 3. Instalación y uso

1. Copia la carpeta publicada (por ejemplo `PresuElec-Cliente-win-x64` o
   `PresuElec-Vendedor-win-x64`) a una ubicación fija, por ejemplo
   `C:\Program Files\PresuElec` o una carpeta personal.
2. Ejecuta `PresuElec.exe`.
   - Si es la edición **cliente** y es la primera vez, se abrirá la ventana
     **Activar VM Electric**: muestra el código de este equipo y pide la clave de
     activación. Pídesela al vendedor (ver 5.4) y pégala ahí.
3. La primera vez la base está vacía. Puedes:
   - Crear tus precios y APUs manualmente, o
   - Ir a **Inicio → Cargar datos de ejemplo** para partir con un catálogo y APUs de
     demostración (puedes borrarlos después).
4. En **Configuración** completa los datos de tu empresa; se usan en el encabezado del
   PDF y del Excel.

> La aplicación no requiere instalador. Si quieres, crea un acceso directo a
> `PresuElec.exe` en el escritorio.

### Datos de ejemplo

El botón **Cargar datos de ejemplo** agrega materiales, mano de obra, equipos, APUs y un
catálogo de prueba. No se ejecuta automáticamente: la app nunca mezcla datos de ejemplo
con una base real sin que tú lo pidas.

### Ediciones: vendedor y cliente

La aplicación se compila en dos ediciones:

| Edición | Para quién | Importar catálogos | Crear catálogos | Activación |
|---|---|:---:|:---:|---|
| **Vendedor** | Tú, que preparas y vendes catálogos | Sí | Sí | No requiere |
| **Cliente** | Quien compra tus catálogos | Sí | No | Clave por equipo |

La edición **cliente** no muestra la tarjeta “Crear paquete para vender” ni la sección
de venta: solo permite instalar el catálogo con la clave de licencia que tú entregas.
Además exige una **clave de activación** ligada al equipo (ver 5.4). La edición
**vendedor** se genera aparte, no se activa y no debes distribuirla a tus clientes.

> La separación es de funciones, no una protección criptográfica del programa. El
> contenido del catálogo sí va cifrado con AES-256-GCM; la edición vendedor simplemente
> no se entrega a los clientes.

---

## 4. Privacidad y datos locales

- La base de datos se guarda en:

  ```text
  %LOCALAPPDATA%\PresuElec\presuelec.db
  ```

  Normalmente `C:\Users\<usuario>\AppData\Local\PresuElec\presuelec.db`.
- Los respaldos se guardan en `%LOCALAPPDATA%\PresuElec\respaldos\`.
- La aplicación **no** tiene cuentas, inicio de sesión, telemetría, analítica ni
  actualizaciones automáticas. No realiza peticiones de red.
- Para mover los datos a otro computador usa **Configuración → Crear respaldo** y luego
  **Restaurar respaldo** en el equipo destino.
- La variable de entorno `PRESUELEC_DATA_DIR` permite usar una carpeta de datos distinta
  (útil para pruebas o para llevar la base en un pendrive).

---

## 5. Catálogos de precios (comprar y vender)

Los catálogos son archivos `.presuelec`. Contienen **solo precios y APUs**; nunca
clientes, proyectos, datos de la empresa ni configuración.

### 5.1 Importar un catálogo comprado

1. Ve a **Catálogos y licencias**.
2. Pulsa **Seleccionar archivo .presuelec…** y elige el archivo recibido.
3. Escribe la **clave de licencia** que te entregó el vendedor.
4. Pulsa **Importar catálogo**.

Si la clave es incorrecta, la importación se rechaza. Los precios y APUs importados se
marcan con el catálogo de origen.

### 5.2 Crear un catálogo para vender (solo edición vendedor)

Esta opción aparece únicamente en la **edición vendedor**. La edición cliente no incluye
la tarjeta de creación.

1. Ve a **Catálogos y licencias → Crear paquete para vender**.
2. Completa nombre, versión, proveedor y descripción.
3. Elige qué incluir: materiales, mano de obra, equipos y/o APUs.
4. Define una **clave de licencia** y pulsa **Generar**.
5. Entrega al comprador dos cosas:
   - el archivo `.presuelec`;
   - la clave de licencia.

**Importante sobre la clave:** el paquete se cifra con AES-256-GCM y la clave se deriva
de la licencia con PBKDF2-SHA256 (200.000 iteraciones). Quien tenga la clave puede
importar el catálogo; quien no la tenga no puede leer su contenido. La clave no se guarda
dentro del paquete.

### 5.3 Quitar un catálogo

La tabla **Catálogos instalados** permite eliminar un catálogo importado. Los precios y
APUs que ya estaban en tu base no se borran automáticamente; puedes administrarlos desde
sus módulos.

### 5.4 Licencias de activación (máximo de equipos)

La edición cliente exige una activación para funcionar. Todo el control es **sin
conexión**: no hay servidor, cuenta ni llamadas a internet.

**Flujo para el vendedor**

1. El cliente abre su VM Electric Cliente. Si no está activado, verá su **código de equipo**
   (formato `XXXX-XXXX-XXXX-XXXX`) y un campo para pegar la clave.
2. En tu edición vendedor ve a **Licencias de clientes → Nueva licencia**. Escribe el
   nombre del cliente y el máximo de equipos (por defecto **2**).
3. Selecciona la licencia y pulsa **Activar equipo**. Pega el código que te envió el
   cliente, pulsa **Generar clave de activación** y envíale la clave (puedes copiarla o
   guardarla en un archivo `.txt`).
4. El cliente pega la clave en la ventana de activación. VM Electric verifica la firma y
   que la clave corresponda a ese equipo, y guarda la activación en
   `%LOCALAPPDATA%\PresuElec\licencia.json`.

**Reglas y límites**

- Cada licencia permite como máximo el número de equipos configurado (2 por defecto).
  El registro del vendedor rechaza activar un equipo adicional.
- Si el cliente cambia de PC, selecciona su equipo en la lista y pulsa **Liberar equipo**.
  Eso habilita un cupo para el equipo nuevo. La clave anterior sigue funcionando en el
  equipo original: al ser sin conexión, no se puede revocar a distancia.
- Copiar la carpeta del programa o el archivo `licencia.json` a otro PC **no** transfiere
  la activación: la clave está firmada para el código del equipo original, y el equipo
  nuevo pide su propia clave. Cada PC necesita una clave emitida por ti.
- La clave es un token firmado con ECDSA P-256. La clave privada vive solo en
  `tools\vendedor.key` y se copia únicamente a la edición Vendedor. **Respáldala**: si la
  pierdes, las copias ya publicadas no podrán aceptar activaciones nuevas.
- El registro de licencias está en la base local del vendedor. Respáldalo desde
  **Configuración → Crear respaldo**.
- En la edición cliente, **Mi licencia** muestra el estado, el cliente, el código y el
  equipo. También permite pegar una clave nueva o quitar la activación de ese PC.

---

## 6. Respaldos

- **Crear respaldo:** copia consistente de la base (usa `VACUUM INTO`) en
  `%LOCALAPPDATA%\PresuElec\respaldos\`.
- **Restaurar respaldo:** reemplaza la base actual por el archivo elegido. La app pide
  confirmación.
- **Abrir carpeta:** abre la carpeta de datos en el Explorador de Windows.

Recomendación: crea un respaldo antes de actualizar la aplicación o de importar catálogos
grandes.

---

## 7. Compilar desde el código

Requisitos: SDK de .NET 8 y Windows.

```powershell
dotnet build
```

Ejecutar en desarrollo:

```powershell
dotnet run --project src\PresuElec
```

También puedes abrir `PresuElec.sln` en Visual Studio 2022.

### Estructura del proyecto

```text
src/PresuElec/
  App.xaml, App.xaml.cs        Inicio, cultura es-CL, licencia QuestPDF
  MainWindow.xaml(.cs)         Navegación lateral
  Models/Models.cs             Modelos y cálculos (APU, presupuesto, totales)
  Data/Db.cs                   Rutas, esquema SQLite y conexión
  Data/Repo.cs                 CRUD, respaldo, restauración y limpieza
  Services/ExportService.cs    PDF (QuestPDF), Excel (ClosedXML) y CSV
  Services/CatalogPackService.cs  Paquetes .presuelec cifrados
  Services/LicenseService.cs   Código de equipo, firma y verificación de activaciones
  Services/LicenseKeys.cs      Clave pública ECDSA incluida en la app
  Services/Edicion.cs          Edición compilada (Cliente / Vendedor)
  Services/DemoDataService.cs  Datos de ejemplo chilenos
  Services/SelfTest.cs         Pruebas automáticas (--selftest)
  Views/                       Pantallas de la aplicación
  Dialogs/                     Selectores, activación y licencias
  Themes/Styles.xaml           Sistema de diseño
  Assets/                      Icono (.ico/.png) y logos de marca VM Electric
tools/capture.ps1              Captura de pantalla para QA visual
tools/publicar.ps1             Publicación genérica con -Edicion
tools/publicar-cliente.ps1     Build para entregar a clientes
tools/publicar-vendedor.ps1    Build personal del vendedor
tools/vendedor.key             Clave privada de firma (NO distribuir, respaldar)
```

---

## 8. Publicar una versión para distribuir

La edición se elige al compilar. Hay dos scripts listos:

```powershell
# Tu copia personal: incluye la creación de catálogos.
powershell -ExecutionPolicy Bypass -File tools\publicar-vendedor.ps1

# La copia que entregas a tus clientes: solo importar catálogos.
powershell -ExecutionPolicy Bypass -File tools\publicar-cliente.ps1
```

Resultados:

```text
dist\PresuElec-Vendedor-win-x64\   ← úsala tú, no la distribuyas
dist\PresuElec-Cliente-win-x64\    ← entrégala a tus clientes
dist\PresuElec-Vendedor-win-x64.zip
dist\PresuElec-Cliente-win-x64.zip
```

También puedes publicar manualmente:

```powershell
# Edición cliente (por defecto)
dotnet publish src\PresuElec\PresuElec.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:Edicion=Cliente -o dist\PresuElec-Cliente-win-x64

# Edición vendedor
dotnet publish src\PresuElec\PresuElec.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:Edicion=Vendedor -o dist\PresuElec-Vendedor-win-x64
```

El usuario final solo ejecuta `PresuElec.exe`.

Notas:

- `--self-contained true` incluye .NET 8; no hace falta instalarlo en el equipo destino.
- La edición por defecto es **Cliente**. Si compilas sin `-p:Edicion=Vendedor`, la
  pantalla de creación de catálogos no estará disponible.
- La edición vendedor muestra “Edición vendedor” en el título de la ventana para que
  puedas distinguirla.
- La clave privada `tools\vendedor.key` se copia **solo** a la carpeta de la edición
  Vendedor. Nunca la incluyas en el ZIP que entregas a tus clientes. Si la pierdes, no
  podrás emitir activaciones nuevas para las copias ya publicadas: guárdala en un lugar
  seguro y respáldala.
- No se requiere firma de código para uso interno, aunque Windows SmartScreen puede
  advertir la primera vez si el ejecutable no está firmado.
- La base de datos **no** se incluye en la carpeta publicada: se crea en
  `%LOCALAPPDATA%\PresuElec` al primer inicio.

---

## 9. Pruebas y control de calidad

La aplicación incluye una verificación automática del backend y de las pantallas:

```powershell
cd src\PresuElec\bin\Debug\net8.0-windows
dotnet PresuElec.dll --selftest
```

El resultado se escribe en `%TEMP%\presuelec_selftest.log` y termina con
`RESULTADO: TODO OK` cuando todo pasa. La prueba usa una carpeta temporal y no toca tus
datos reales.

Para abrir directamente una pantalla (útil para QA visual):

```powershell
PresuElec.exe --view=presupuestos
```

Claves disponibles: `inicio`, `presupuestos`, `apu`, `materiales`, `mano_obra`,
`equipos`, `clientes`, `catalogos`, `licencia`, `config`.

En la edición cliente, `--view` solo omite la ventana de activación en compilaciones
Debug; las versiones publicadas siempre piden activación.

Para capturar una pantalla durante QA:

```powershell
powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -View presupuestos -Out "$env:TEMP\qa.png"
```

---

## 10. Licencias de terceros

- **QuestPDF** se usa con licencia **Community**, gratuita para empresas con ingresos
  anuales bajo USD 1 millón. Si tu empresa supera ese umbral, debes adquirir una licencia
  comercial de QuestPDF antes de distribuir la aplicación.
- **ClosedXML** (MIT) para exportación a Excel.
- **Microsoft.Data.Sqlite** (MIT) para la base local.

---

## 11. Preguntas frecuentes

**¿Necesito internet?**
No. La aplicación funciona completamente sin conexión.

**¿Dónde quedan mis datos si desinstalo la app?**
En `%LOCALAPPDATA%\PresuElec`. Borrar la carpeta elimina la base; por eso conviene crear
respaldos.

**¿Puedo usar la misma base en dos computadores?**
Sí, mediante respaldo/restauración. No está pensada para edición simultánea.

**¿Los catálogos que vendo incluyen mis clientes o presupuestos?**
No. Solo incluyen precios y APUs.

**¿Cómo evito que mis clientes creen sus propios catálogos?**
Entrégales la edición Cliente (`dist\PresuElec-Cliente-win-x64`). Esa edición solo permite
importar catálogos: la tarjeta de creación no está disponible. Conserva la edición
Vendedor (`dist\PresuElec-Vendedor-win-x64`) solo para ti.

**¿La edición cliente puede modificar los precios importados?**
Sí. Puede usar y ajustar los precios y APUs para armar sus presupuestos. Lo que no puede
hacer es generar paquetes `.presuelec` para vender.

**¿Qué pasa si olvido la clave de un catálogo que creé?**
El paquete no se puede descifrar. Guarda la clave en un lugar seguro antes de venderlo.

**El PDF no se genera.**
Verifica que la carpeta de destino tenga permisos de escritura y que el archivo no esté
abierto en otro programa.

---

## 12. Estado del proyecto

MVP funcional para Windows con base local, APUs, presupuestos, exportación PDF/Excel/CSV,
clientes y catálogos cifrados, en dos ediciones: vendedor (crea catálogos) y cliente
(solo importa catálogos). Proyecto sin repositorio Git; no hay historial de versiones.
