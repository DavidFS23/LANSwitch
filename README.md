<p align="center">
  <img src="docs/assets/icon.png" width="136" height="136" alt="LANSwitch icon" />
</p>

<h1 align="center">LANSwitch</h1>

<p align="center">
  <strong>Conmutador ultraligero en la bandeja de Windows para alternar entre Ethernet y Wi-Fi con 1 solo clic.</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Versión-1.1.1-38bdf8?style=flat-square" alt="Versión 1.1.1" />
  <img src="https://img.shields.io/badge/Plataforma-Windows%2010%20%2F%2011%20(x64)-0078D4?style=flat-square" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/Idiomas-ES%20%7C%20EN%20(extensible)-a78bfa?style=flat-square" alt="Español e Inglés extensibles" />
  <img src="https://img.shields.io/badge/Runtime-Autónomo%20(.NET%208)-4ade80?style=flat-square" alt="Self-contained .NET 8" />
  <img src="https://img.shields.io/badge/Licencia-MIT-94a3b8?style=flat-square" alt="Licencia MIT" />
</p>

---

## ¿Qué hace LANSwitch?

**LANSwitch** vive discretamente en el área de notificación de Windows y te permite pasar del **cable (Ethernet)** al **Wi-Fi** —o entre cualquier par de adaptadores de red que configures— **deshabilitando por completo** el adaptador opuesto y **habilitando** el destino, sin tocar el resto de tus tarjetas (VPN, máquinas virtuales, Bluetooth, adaptadores secundarios).

- **1 clic para conmutar**: clic izquierdo en el icono de la bandeja cambia al instante entre tus dos redes.
- **Corte limpio y seguro**: deshabilita la tarjeta contraria y habilita la elegida usando APIs nativas de Windows (`MSFT_NetAdapter`, sin procesos PowerShell); si algo falla al activar la tarjeta destino, **revierte automáticamente** a la anterior.
- **Tus otros adaptadores intactos**: VPN, VirtualBox, redes virtuales y Bluetooth quedan aislados en una lista desplegable de solo lectura.
- **Ultraligero**: aplicación nativa WinForms / GDI+ con **`~15–18 MB` de memoria privada** y **`0 %` de CPU en reposo** (reactiva por eventos de red, sin bucles de sondeo).
- **Sin avisos UAC repetidos**: tras aceptar permisos una única vez en el instalador, la app arranca elevada automáticamente tanto al iniciar Windows como al abrirla manualmente.
- **Multilenguaje extensible**: incluye **Español** e **Inglés** de serie, detecta automáticamente el idioma de Windows durante la instalación y permite añadir nuevos idiomas dejando un único archivo `.json` (sin recompilar).
- **Instalador todo incluido**: empaquetado autónomo con Inno Setup (`x64`) que no requiere descargar `.NET` ni dependencias externas; al instalar una versión nueva se actualiza encima sin desinstalar la anterior.

---

## Capturas

<p align="center">
  <img src="docs/assets/popup-dark-eth.png" width="46%" alt="Ventana principal en tema oscuro (Ethernet activo)" />
  &nbsp;&nbsp;
  <img src="docs/assets/popup-light-wifi.png" width="46%" alt="Ventana principal en tema claro (Wi-Fi activo)" />
</p>

<p align="center">
  <img src="docs/assets/popup-dark-drawer.png" width="46%" alt="Desplegable de adaptadores protegidos" />
  &nbsp;&nbsp;
  <img src="docs/assets/settings-dark.png" width="46%" alt="Ventana de Configuración en tema oscuro (Español)" />
</p>

<p align="center">
  <img src="docs/assets/popup-en-dark.png" width="46%" alt="Main popup in English with authorization banner" />
  &nbsp;&nbsp;
  <img src="docs/assets/settings-en.png" width="46%" alt="Settings window in English" />
</p>

### Estados del icono en la barra de tareas

<p align="center">
  <img src="docs/assets/tray-states.png" width="760" alt="Estados del icono de bandeja de LANSwitch en barra oscura y clara" />
</p>

---

## Uso rápido

1. Ejecuta el instalador `LANSwitch-Setup-1.1.1.exe` (se instala en `C:\Program Files\LANSwitch` y detecta el idioma del sistema operativo).
2. **Clic izquierdo** en el icono **Y** de la bandeja → conmuta directamente entre tus dos adaptadores configurados.
3. **Clic derecho** en el icono **Y** → abre o cierra la ventana principal:
   - Pulsa una tarjeta o **`⇄`** para conmutar.
   - Pulsa **`Otros adaptadores`** para consultar el estado de las tarjetas protegidas.
   - Pulsa **`⚙`** para elegir el par de adaptadores, el tema (`Auto | Oscuro | Claro`), el **idioma** y el inicio con Windows.
   - Pulsa **`⏻`** para cerrar completamente LANSwitch (`Esc` o clicar fuera solo oculta la ventana).

> 📘 **¿Quieres conocer todas las opciones, permisos, solución de problemas y detalles técnicos?**  
> Consulta el **[Manual de usuario completo](docs/MANUAL.md)**.

---

## Compilar desde el código fuente

Requisitos para compilar en Windows:
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`x64`)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php)

```powershell
# Genera el instalador autónomo en dist\LANSwitch-Setup-1.1.1.exe
.\build.ps1

# Opcional: versión ligera dependiente del runtime .NET 8 instalado en el equipo
.\build.ps1 -FrameworkDependent

# Opcional: regenerar los archivos .ico multi-resolución desde el script vectorial
.\build.ps1 -RegenerateIcons
```

---

## Integraciones

- **Elgato Stream Deck** *(requiere LANSwitch `1.1.1+`)*: plugin oficial en TypeScript/Node.js con una única acción de conmutación e icono de estado en vivo, ubicado en [`integrations/streamdeck/`](integrations/streamdeck/README.md) (con versionado independiente). Se empaqueta como `.streamDeckPlugin` ejecutando `.\integrations\streamdeck\build.ps1`; para instalarlo, basta con hacer doble clic sobre `dist\LANSwitch-StreamDeck-<version>.streamDeckPlugin`.

---

## Licencia

Distribuido bajo licencia [MIT](LICENSE).
