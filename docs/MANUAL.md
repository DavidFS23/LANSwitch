<p align="center">
  <img src="assets/icon.png" width="96" height="96" alt="LANSwitch" />
</p>

# Manual de usuario de LANSwitch v1.1.1

Guía completa de instalación, configuración y uso diario de **LANSwitch**.

## Índice

1. [¿Qué es LANSwitch?](#1-qué-es-lanswitch)
2. [Requisitos y características](#2-requisitos-y-características)
3. [Instalación y actualización](#3-instalación-y-actualización)
4. [Uso diario desde la bandeja de Windows](#4-uso-diario-desde-la-bandeja-de-windows)
5. [La ventana principal](#5-la-ventana-principal)
6. [Adaptadores protegidos](#6-adaptadores-protegidos)
7. [Configuración](#7-configuración)
8. [Permisos de administrador y arranque sin UAC](#8-permisos-de-administrador-y-arranque-sin-uac)
9. [Atajos de teclado](#9-atajos-de-teclado)
10. [Integración con Elgato Stream Deck](#10-integración-con-elgato-stream-deck)
11. [Desinstalación](#11-desinstalación)
12. [Solución de problemas frecuentes](#12-solución-de-problemas-frecuentes)
13. [Compilación para desarrolladores](#13-compilación-para-desarrolladores)

---

## 1. ¿Qué es LANSwitch?

**LANSwitch** es una utilidad de escritorio para **Windows 10 y Windows 11 (x64)** diseñada para quienes tienen varios adaptadores de red (por ejemplo, cable Ethernet + Wi-Fi, además de VPN, Bluetooth o tarjetas de máquinas virtuales) y necesitan **alternar de forma limpia y rápida entre solo dos de ellos**.

Cuando conmutas con LANSwitch:
- **Deshabilita por completo** el adaptador opuesto.
- **Habilita** el adaptador seleccionado.
- **No modifica** en ningún momento el resto de tarjetas de red del equipo.
- Si Windows falla al habilitar el adaptador destino, **revierte automáticamente** y vuelve a habilitar el anterior para evitar dejarte sin conexión.

---

## 2. Requisitos y características

| Aspecto | Detalle |
| --- | --- |
| Sistema operativo | Windows 10 / Windows 11 (64 bits) |
| Dependencias externas | **Ninguna** (el instalador estándar incluye `.NET 8 Desktop Runtime`) |
| Ruta de instalación | `C:\Program Files\LANSwitch` |
| Ubicación de ajustes | `%LocalAppData%\LANSwitch\config.json` |
| Consumo en reposo | `~15–18 MB` de memoria privada y `0 %` de CPU (basado en eventos, sin sondeo) |
| Escalado DPI | Compatible con `PerMonitorV2` (pantallas 100 %, 125 %, 150 %, 200 % y multimonitor) |

---

## 3. Instalación y actualización

### Primera instalación
1. Ejecuta **`LANSwitch-Setup-1.1.1.exe`**.
2. El instalador detecta automáticamente el idioma de Windows (Español o Inglés) y lo deja configurado por defecto en LANSwitch la primera vez que se instala.
3. Acepta el único aviso de Control de cuentas de usuario (UAC) de Windows.
4. En el asistente, elige las opciones adicionales que desees:
   - **Iniciar automáticamente con Windows (con permisos elevados, sin avisos UAC)** *(activada por defecto)*.
   - **Crear acceso directo en el escritorio** *(opcional)*.
5. Al finalizar, puedes dejar marcada **Iniciar LANSwitch** para abrirla al momento.

> **Consejo para Windows 11:** si el icono no aparece directamente junto al reloj, pulsa la flecha **`⌃`** (*Mostrar iconos ocultos*) y arrastra el icono **Y** de LANSwitch hacia la barra principal para tenerlo siempre visible a 1 clic.

### Actualizar a una versión nueva
No necesitas desinstalar la versión anterior. Al ejecutar el instalador de una versión más reciente:
- Se cierra automáticamente la instancia de LANSwitch que estuviera abierta.
- Se sobrescriben los archivos en `C:\Program Files\LANSwitch`.
- Se mantiene tu archivo de configuración (`%LocalAppData%\LANSwitch\config.json`) intacto.
- Se actualiza la tarea programada `\LANSwitch` con la nueva configuración.

### Primer arranque y autodetección genérica
Cuando LANSwitch se ejecuta por primera vez (sin `config.json`), realiza una autodetección genérica sobre los adaptadores disponibles en tu equipo:
- **Adaptador A**: el primer adaptador **Ethernet físico** (priorizando los que estén conectados o habilitados).
- **Adaptador B**: el primer adaptador **Wi-Fi físico** (priorizando los que estén conectados o habilitados).

Puedes cambiar ambos adaptadores en cualquier momento desde el menú **Configuración** (`⚙`).

---

## 4. Uso diario desde la bandeja de Windows

El icono de LANSwitch (**Conmutador en Y**) cambia automáticamente de color y forma según el estado de tu par configurado y el tema de tu barra de tareas de Windows (oscura o clara).

<p align="center">
  <img src="assets/tray-states.png" width="760" alt="Estados del icono de bandeja en barra oscura y clara" />
</p>

### Acciones sobre el icono

| Acción | Resultado |
| --- | --- |
| **Clic izquierdo** | **Conmuta directamente** entre el Adaptador A y el Adaptador B en 1 solo clic (sin abrir ninguna ventana). |
| **Clic derecho** | **Abre o cierra la ventana principal** de LANSwitch. |
| **Pasar el ratón** | Muestra un texto emergente con el adaptador activo y su velocidad de enlace (p. ej. `LANSwitch — Ethernet (2,5 Gbps)`). |

### Significado de los 4 estados del icono
- **Rama izquierda cian**: el adaptador izquierdo (por defecto Ethernet) está activo.
- **Rama derecha verde**: el adaptador derecho (por defecto Wi-Fi) está activo.
- **Núcleo ámbar (ambas ramas encendidas)**: la conmutación está en curso.
- **Barra roja diagonal**: ninguno de los dos adaptadores del par está habilitado o no hay conexión del par.

---

## 5. La ventana principal

Se abre al hacer **clic derecho** sobre el icono de la bandeja. Se adapta automáticamente al tema configurado (*Automático según Windows*, *Oscuro* o *Claro*).

<p align="center">
  <img src="assets/popup-dark-eth.png" width="46%" alt="Ventana principal en modo oscuro con Ethernet activo" />
  &nbsp;&nbsp;
  <img src="assets/popup-light-wifi.png" width="46%" alt="Ventana principal en modo claro con Wi-Fi activo" />
</p>

### Elementos de la ventana
1. **Cabecera**:
   - Logo **Y** y nombre **LANSwitch**.
   - **`⚙` (Configuración)**: abre la ventana de ajustes.
   - **`⏻` (Cerrar LANSwitch)**: cierra por completo la aplicación y la retira de la bandeja. *(Pulsar `Esc` o clicar fuera únicamente oculta la ventana; la app sigue activa en segundo plano.)*
2. **Tarjetas del par (Adaptador A y Adaptador B)**:
   - Icono de tipo de conexión (Ethernet, Wi-Fi, Bluetooth o adaptador virtual).
   - Punto de estado: **verde** (conectado), **ámbar** (habilitado sin enlace o conmutando) o **gris** (deshabilitado).
   - Nombre del adaptador en Windows (por ejemplo, `Ethernet` o `Wi-Fi 2`).
   - Nombre del perfil de red conectado (o modelo del adaptador si está deshabilitado).
   - Velocidad de enlace actual (`2,5 Gbps`, `2,4 Gbps`, `Sin enlace` o `Deshabilitado`).
   - **Al pulsar una tarjeta**, LANSwitch habilita esa tarjeta y deshabilita la opuesta. *(Si ya está activa de forma exclusiva, evita cortar tu conexión innecesariamente.)*
3. **Botón central `⇄`**: alterna entre el adaptador A y el B.
4. **Línea de estado** *(solo visible durante el cambio o si ocurre un error)*: informa del paso actual (*«Deshabilitando…»*, *«Habilitando…»*) y desaparece automáticamente en cuanto termina la conmutación.

---

## 6. Adaptadores protegidos

Si tu equipo tiene más tarjetas de red (VPN, VirtualBox, VMware, Bluetooth PAN, un segundo puerto Ethernet, etc.), LANSwitch las aísla debajo del divisor **`Otros adaptadores (N protegidos)`**.

<p align="center">
  <img src="assets/popup-dark-drawer.png" width="420" alt="Desplegable de adaptadores protegidos abierto" />
</p>

- Haz clic en la fila **`Otros adaptadores`** para desplegar u ocultar la lista (crece hacia arriba desde la barra de tareas sin taparla).
- Si tienes más de 6 adaptadores adicionales, puedes desplazarte con la rueda del ratón.
- Son **de solo lectura**: nunca se activarán ni desactivarán al conmutar tu par principal.
- Cada fila muestra su tipo (icono), su nombre y su estado (`Activo`, `Sin enlace` u `Off`).

---

## 7. Configuración

Pulsa el icono **`⚙`** en la cabecera de la ventana principal para abrir **Configuración**. Puedes arrastrar la ventana desde su cabecera y cerrarla con **`×`** o **`Esc`**.

<p align="center">
  <img src="assets/settings-dark.png" width="46%" alt="Ventana de Configuración en tema oscuro (Español)" />
  &nbsp;&nbsp;
  <img src="assets/settings-light.png" width="46%" alt="Ventana de Configuración en tema claro (Español)" />
</p>

<p align="center">
  <img src="assets/settings-en.png" width="46%" alt="Settings window in English" />
  &nbsp;&nbsp;
  <img src="assets/popup-en-dark.png" width="46%" alt="Main popup in English" />
</p>

### Opciones disponibles
- **Par de conmutación**:
  - **Adaptador A (izquierdo)**: elige en el desplegable qué tarjeta ocupará la tarjeta izquierda.
  - **Adaptador B (derecho)**: elige en el desplegable qué tarjeta ocupará la tarjeta derecha.
  - Si eliges el mismo adaptador en ambos lados, la app mostrará un aviso al pulsar **Guardar**.
- **Preferencias**:
  - **Tema de la ventana**: selector segmentado **`Auto | Oscuro | Claro`**. Incluye vista previa en vivo al instante; si pulsas **Cancelar**, se descarta el cambio.
  - **Idioma**: desplegable con **`Auto (Windows)`**, **`English`**, **`Español`** y cualquier idioma adicional que añadas. También muestra vista previa en vivo (y se revierte si pulsas **Cancelar**).
  - **Iniciar con Windows (sin avisos UAC)**: habilita o deshabilita el arranque automático al iniciar sesión usando la tarea programada `\LANSwitch`.
    - Incluso si desactivas el inicio automático, las aperturas manuales desde el menú Inicio o el escritorio seguirán arrancando sin avisos UAC.
- **Botones inferiores**:
  - **`Cancelar`**: cierra sin guardar cambios.
  - **`Guardar`**: aplica y guarda tu configuración en `%LocalAppData%\LANSwitch\config.json`.
  - A la izquierda se muestra discretamente la versión instalada (`LANSwitch v1.1.1`).

### Añadir un nuevo idioma (extensible sin recompilar)
Los textos de la aplicación se cargan desde archivos JSON con esta estructura:

```json
{
  "meta": { "code": "fr", "nativeName": "Français" },
  "strings": {
    "settings.title": "Paramètres",
    ...
  }
}
```

Puedes añadir un idioma nuevo copiando `src/LANSwitch/Resources/lang/en.json` y traduciendo los valores de `strings`:
- **Sin recompilar (local)**: coloca el archivo `<codigo>.json` en `C:\Program Files\LANSwitch\lang\` o en `%LocalAppData%\LANSwitch\lang\` y aparecerá automáticamente en el desplegable **Idioma**.
- **Integrado en el binario (contribución)**: añádelo a `src/LANSwitch/Resources/lang/<codigo>.json`; el `.csproj` lo embebe automáticamente al compilar. Cualquier clave que falte usa inglés (`en`) como respaldo.

---

## 8. Permisos de administrador y arranque sin UAC

Modificar el estado de un adaptador de red en Windows requiere privilegios de administrador. Para que no tengas que confirmar un aviso UAC en cada cambio ni cada vez que abres la app:

1. Al ejecutar el instalador (una sola vez), se registra una tarea programada llamada **`\LANSwitch`** con tu usuario actual (`InteractiveToken` + `HighestAvailable`).
2. La tarea incluye dos ajustes clave para estabilidad:
   - **`ExecutionTimeLimit = PT0S`**: Windows no cierra nunca la aplicación aunque el PC lleve más de 72 horas encendido.
   - **Sin restricción de batería**: no se detiene al desconectar el cargador en portátiles.
3. Cuando abres `C:\Program Files\LANSwitch\LANSwitch.exe` manualmente (menú Inicio o escritorio), la app detecta la tarea `\LANSwitch` y le delega el arranque automáticamente: **se inicia elevada sin mostrar UAC**.

### ¿Cuándo aparece el banner amarillo?
Si alguna vez ejecutas una copia portátil desde otra carpeta o se borró la tarea programada `\LANSwitch`, la ventana mostrará este aviso:

<p align="center">
  <img src="assets/popup-admin-banner.png" width="420" alt="Banner de permisos de administrador" />
</p>

Basta con pulsar **`Autorizar`** para reiniciar esa sesión con permisos de administrador.

---

## 9. Atajos de teclado

| Ventana | Tecla | Acción |
| --- | --- | --- |
| Ventana principal | `Esc` | Oculta la ventana (la app sigue en la bandeja) |
| Ventana principal | `Enter` / `Espacio` | Conmuta entre Adaptador A y Adaptador B |
| Configuración | `Esc` | Cancela y cierra sin guardar |
| Configuración | `Enter` | Valida y guarda los cambios |

---

## 10. Integración con Elgato Stream Deck

A partir de **LANSwitch v1.1.1**, la aplicación expone un canal local seguro (Named Pipe restringida a tu usuario) para que el plugin oficial de Stream Deck conmute tu par de adaptadores y muestre el icono de estado en vivo.

### Requisitos e instalación
1. Instala o actualiza **LANSwitch v1.1.1+** y mantenla ejecutándose (elevada, sin avisos UAC tras el instalador).
2. Haz doble clic en **`LANSwitch-StreamDeck-<version>.streamDeckPlugin`** para instalarlo en Elgato Stream Deck (`7.1+`).
3. En la aplicación Stream Deck, busca la categoría **LANSwitch** y arrastra la acción **`Conmutar red`** (`Switch Network`) a una tecla.

### Estados del icono en la tecla
- **Azul**: adaptador Ethernet activo.
- **Verde**: adaptador Wi-Fi activo.
- **Ámbar**: conmutación en curso.
- **Rojo tachado**: ningún adaptador del par activo.
- **Gris tenue**: LANSwitch no está abierto (o tienes instalada una versión anterior a `1.1.1`).

Si pulsas la tecla y aparece el triángulo de alerta, comprueba que LANSwitch esté abierta, con el par configurado y con permisos de administrador. Tienes todos los detalles técnicos, compilación y versionado independiente en [`integrations/streamdeck/README.md`](../integrations/streamdeck/README.md).

---

## 11. Desinstalación

1. Abre **Configuración de Windows → Aplicaciones → Aplicaciones instaladas** (o *Panel de control → Desinstalar un programa*).
2. Busca **LANSwitch** y pulsa **Desinstalar**.
3. El desinstalador:
   - Cierra automáticamente LANSwitch si está en ejecución.
   - Elimina la tarea programada **`\LANSwitch`**.
   - Borra los archivos de `C:\Program Files\LANSwitch` y los accesos directos.

*(Si además quieres borrar tus preferencias locales, puedes eliminar la carpeta `%LocalAppData%\LANSwitch`.)*

---

## 12. Solución de problemas frecuentes

- **No veo el icono en la barra de tareas**: pulsa `⌃` (área de iconos ocultos junto al reloj) y arrástralo fuera para fijarlo.
- **Al abrir la app me vuelve a pedir permisos de administrador**: asegúrate de estar ejecutando la copia instalada en `C:\Program Files\LANSwitch\LANSwitch.exe` y de no haber eliminado la tarea `\LANSwitch` en el Programador de tareas. Reinstalar la última versión vuelve a crear la tarea limpia.
- **Al conmutar, una tarjeta no obtiene internet de inmediato**: tras habilitar un adaptador Wi-Fi, Windows puede tardar 1–3 segundos en negociar DHCP y actualizar la velocidad de enlace; LANSwitch se actualiza automáticamente en cuanto Windows notifica el cambio de red.
- **He cambiado de adaptador USB o de tarjeta de red**: abre **Configuración** (`⚙`), selecciona los nuevos adaptadores A y B y pulsa **Guardar**.
- **Quiero restablecer la configuración a cero**: cierra LANSwitch con `⏻`, elimina `%LocalAppData%\LANSwitch\config.json` y vuelve a abrir la app.

---

## 13. Compilación para desarrolladores

Requisitos: **.NET 8 SDK (`x64`)** e **Inno Setup 6**.

```powershell
# Compila Release win-x64 (autónomo) y genera dist\LANSwitch-Setup-1.1.1.exe
.\build.ps1

# Compila versión ligera dependiente de .NET 8 Desktop Runtime
.\build.ps1 -FrameworkDependent

# Regenera los iconos .ico de src\LANSwitch\Assets\
.\build.ps1 -RegenerateIcons
```

*(Para compilar y empaquetar el plugin de Stream Deck de forma independiente, consulta [`integrations/streamdeck/README.md`](../integrations/streamdeck/README.md).)*

Estructura principal del repositorio:
- `src/LANSwitch/Program.cs`: punto de entrada, mutex de instancia única y delegación a la tarea elevada.
- `src/LANSwitch/Services/NetworkService.cs`: lectura CIM nativa (`Win32_NetworkAdapter`, `MSFT_NetAdapter`, `MSFT_NetConnectionProfile`) y conmutación exclusiva con reversión automática.
- `src/LANSwitch/Services/IpcServer.cs`: servidor Named Pipe local (JSON por líneas) para integraciones como Stream Deck.
- `src/LANSwitch/Services/ElevationHelper.cs`: comprobación de privilegios y gestión del XML de la tarea programada `\LANSwitch`.
- `src/LANSwitch/UI/DuoPopupForm.cs`: ventana principal pintada con GDI+ de doble búfer.
- `src/LANSwitch/UI/SettingsForm.cs`: diálogo de configuración con el mismo sistema visual.
- `src/LANSwitch/UI/TrayAppContext.cs`: ciclo de vida del icono de bandeja, eventos de red, publicación IPC y protección frente a callbacks tardíos.
- `src/LANSwitch/Services/LocalizationService.cs`: carga de packs de idioma embebidos y externos (`*.json`) con respaldo automático a inglés.
- `src/LANSwitch/Resources/lang/`: archivos de idioma (`en.json`, `es.json`, extensible con nuevos `*.json`).
- `scripts/generate-icons.ps1`: generador vectorial de iconos `.ico` multi-resolución.
- `installer/LANSwitch.iss`: script de Inno Setup 6 (instalación en `Program Files`, actualización sin desinstalar y tarea programada).
- `integrations/streamdeck/`: plugin oficial de Elgato Stream Deck en TypeScript/Node.js con versionado independiente.
