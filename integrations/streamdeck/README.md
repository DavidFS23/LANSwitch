# LANSwitch — Plugin para Elgato Stream Deck

Plugin oficial en **TypeScript / Node.js** (`@elgato/streamdeck` + `SDKVersion: 3`) para controlar **LANSwitch** desde un Elgato Stream Deck.

- **Una única acción (`Switch Network` / `Conmutar red`)**: pulsa la tecla para alternar entre tu par de adaptadores configurado en LANSwitch.
- **Icono de estado en vivo** (sin bucles de sondeo, conectado por Named Pipe local a `LANSwitch.exe`):
  - **Azul** (`eth`): Ethernet activo
  - **Verde** (`wifi`): Wi-Fi activo
  - **Ámbar** (`switching`): conmutación en curso
  - **Rojo tachado** (`off`): ningún adaptador del par activo
  - **Gris tenue** (`disconnected`): LANSwitch no está en ejecución
- **Idiomas**: Español e Inglés automáticos según el idioma de la app Stream Deck (`es.json` / `en.json`).
- **Versionado independiente**: la versión del plugin vive en `package.json` y `io.github.davidfs23.lanswitch.sdPlugin/manifest.json` (desacoplada de `Directory.Build.props`).

---

## Requisitos

- Windows 10 / 11 (`x64`)
- Elgato Stream Deck `7.1+`
- [**LANSwitch `1.1.1+`**](../../README.md) ejecutándose (incluye el servidor IPC local corregido para procesos elevados y requiere permisos de administrador para conmutar)
- Solo para compilar el plugin: [Node.js](https://nodejs.org/) 20+ (recomendado 24+)

---

## Instalación y uso

1. Instala o actualiza **LANSwitch** a la versión **`1.1.1+`** ejecutando `dist\LANSwitch-Setup-1.1.1.exe` (o desde GitHub Releases).
2. Haz doble clic en `dist\LANSwitch-StreamDeck-<version>.streamDeckPlugin` para instalar el plugin en Stream Deck.
3. En la app de Stream Deck, abre la categoría **LANSwitch** y arrastra la acción **Conmutar red** (*Switch Network*) a una tecla.
4. Asegúrate de que `LANSwitch.exe` esté abierta (en la bandeja de Windows): el icono cambiará automáticamente del gris tenue al color del adaptador activo.

### Solución de problemas

- **La tecla se queda en gris (`disconnected`)**: LANSwitch no está en ejecución o tienes instalada una versión anterior a `1.1.1` (que no creaba la Named Pipe al ejecutarse elevada).
- **Al pulsar aparece el triángulo de alerta**: LANSwitch está cerrada, el par A/B no está configurado, falta autorización de administrador o la conmutación falló.

---

## Compilar, validar y empaquetar

Desde la raíz del repositorio:

```powershell
.\integrations\streamdeck\build.ps1
```

Esto genera el paquete instalable en:

```text
dist\LANSwitch-StreamDeck-<version>.streamDeckPlugin
```

Opciones:
- `-RegenerateIcons`: regenera los PNGs desde `scripts/generate-icons.ps1`.
- `-SkipInstall`: omite `npm ci` si ya tienes `node_modules/`.

También puedes usar los scripts de npm dentro de `integrations/streamdeck/`:

```powershell
npm.cmd run typecheck
npm.cmd run build
npm.cmd run validate
npm.cmd run pack
```

---

## Publicar una nueva versión

- **Solo cambia el plugin**:
  1. Actualiza `version` en `package.json` (SemVer `X.Y.Z`) y `Version` en `io.github.davidfs23.lanswitch.sdPlugin/manifest.json` (formato `X.Y.Z.0` requerido por Stream Deck).
  2. Ejecuta `.\integrations\streamdeck\build.ps1`.
  3. Publica `dist\LANSwitch-StreamDeck-<version>.streamDeckPlugin` en **GitHub Releases** (por ejemplo, con tag independiente `streamdeck-v<version>`) y/o súbelo al **Elgato Marketplace** desde el Maker Console.
- **También cambia el servidor IPC (`src/LANSwitch/Services/IpcServer.cs`) o la app**:
  1. Actualiza la versión en `Directory.Build.props`, `installer/LANSwitch.iss`, `README.md` y `docs/MANUAL.md`.
  2. Recompila el instalador ejecutando `.\build.ps1` desde la raíz para generar `dist\LANSwitch-Setup-<version>.exe`.
  3. Instala/publica el nuevo instalador junto al `.streamDeckPlugin`.

---

## Comunicación IPC con LANSwitch

El plugin se conecta a la Named Pipe local `\\.\pipe\LANSwitch_IPC_<usuario>` (UTF-8, JSON delimitado por `\n`).

- La pipe está restringida mediante ACL al mismo usuario de Windows (incluyendo procesos no elevados / Medium IL cuando `LANSwitch.exe` corre elevado), `Administrators` y `SYSTEM`.
- Mensajes cliente → servidor: `{"type":"getState"}`, `{"type":"swap"}`.
- Mensajes servidor → cliente: `{"type":"state",...}` (push inmediato en cada cambio) y `{"type":"error","code":"...","message":"..."}`.
