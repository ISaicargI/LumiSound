<p align="center">
  <img src="docs/lumisound-banner.png" alt="LumiSound" width="760" />
</p>

# LumiSound

**Central de Audio, Mezclador por App y Control Multimedia para Windows 11**  
*Desarrollado por **Alan Vázquez Cruz (`ISaicargI`)** — Fork comunitario independiente basado en [FluentFlyout](https://github.com/unchihugo/FluentFlyout) por Hugo Li (`unchihugo`), bajo licencia **GNU GPL v3**.*

---

## ¿Qué es LumiSound?

**LumiSound** toma la base abierta de FluentFlyout y la amplía con una **Central de Audio todo-en-uno** de estética oscura (**Obsidian + Cyan**), diseñada para controlar múltiples fuentes multimedia, el mezclador de volumen por aplicación, el micrófono y el ruteo de salidas de audio desde la barra de tareas sin cambiar de ventana.

### Novedades de LumiSound frente a FluentFlyout base
- **Central de Audio (Multimedia | Mezclador):** panel unificado sobre el widget de la barra de tareas con diseño Obsidian (`#161618`) y acento Cyan (`#22D3EE`).
- **Mezclador de audio integrado (reemplazo ligero de EarTrumpet):**
  - Control de volumen maestro y por aplicación agrupado por proceso, sin sesiones fantasma duplicadas.
  - Botón **`[⇄]`** para mover cualquier aplicación a otro canal o salida de audio usando el ruteo persistente nativo de Windows.
  - Cambio rápido de dispositivo de salida predeterminado en 1 clic.
- **Control rápido de micrófono (`DataFlow.Capture`):** botón de silencio rápido en el footer (indicador rojo cuando está muteado) + control de ganancia y selector de micrófono en el Mezclador.
- **Búsqueda y cola rápida de YouTube Music Desktop:** búsqueda en vivo (YTM / Spotify / Amazon), botón `+` para añadir a la fila y vista desplegable de la cola para saltar o quitar canciones.
- **Integración opcional automática con SteelSeries Sonar:** si SteelSeries GG/Sonar está instalado y activo, permite cambiar la salida física (`Headphones`, monitor, bocinas) de cada canal (`MEDIOS`, `JUEGOS`, `AUX`, `CHAT`) directamente desde LumiSound. En equipos sin Sonar, la app funciona de forma 100% universal sin mostrar controles innecesarios.
- **Lumi (mascota Kitsune chibi original):** zorrito chibi anime 100% vectorial, reactivo al audio WASAPI, con 12 colores y audífonos opcionales.
- **Cero telemetría:** no contacta servidores privados ni recopila analíticas. Consulta [PRIVACY-POLICY.md](PRIVACY-POLICY.md).

---

## Descarga e instalación

Ve a la sección de **[Releases](https://github.com/ISaicargI/LumiSound/releases)** y elige tu formato favorito:

### Opción 1: Instalador de Windows *(recomendado)*
1. Descarga **`LumiSound-vX.Y.Z-win-x64-Setup.exe`**.
2. Ejecútalo y sigue el asistente (*crea accesos directos en Menú Inicio, opcionalmente en el Escritorio e inicio automático con Windows*).

### Opción 2: Versión portable (`.zip`)
1. Descarga **`LumiSound-vX.Y.Z-win-x64-portable.zip`**.
2. Extrae la carpeta **`LumiSound`** en la ubicación que prefieras (ya viene todo organizado dentro de esa carpeta).
3. Abre la carpeta `LumiSound` y ejecuta **`LumiSound.exe`**.

> *(Opcional)* Verifica la integridad con `SHA256SUMS.txt`:
> ```powershell
> Get-FileHash .\LumiSound-v1.1.0-lumisound-win-x64-Setup.exe -Algorithm SHA256
> ```

> **Nota sobre Windows SmartScreen:** Al ser un proyecto independiente de código abierto sin certificado comercial de pago, Windows puede mostrar una advertencia inicial (*"Windows protegió su PC"*). Todos los binarios oficiales se compilan directamente desde este repositorio público mediante **GitHub Actions** ([`.github/workflows/release.yml`](.github/workflows/release.yml)) para total transparencia.

---

## Compilar desde el código fuente

Requisitos: **Windows 11 (x64)** y **.NET 10 SDK**.

```powershell
dotnet build ".\FluentFlyoutWPF\FluentFlyout.csproj" -c Release -p:Platform=x64
```

---

## Apoya el proyecto (Donaciones voluntarias)

**LumiSound es 100% gratuito, de código abierto (GPL v3) y sin funciones bloqueadas tras pagos.**  
Si te ahorra tiempo o te gusta el proyecto, puedes apoyar su mantenimiento de forma totalmente voluntaria:

- **GitHub Sponsors:** https://github.com/sponsors/ISaicargI
- **Ko-fi:** https://ko-fi.com/saicarg

> Las donaciones apoyan únicamente el desarrollo y mantenimiento de este fork por **Alan Vázquez Cruz (`ISaicargI`)**. También te invitamos a conocer y apoyar el proyecto original **[FluentFlyout](https://github.com/unchihugo/FluentFlyout)** de Hugo Li (`unchihugo`).

---

## Licencia y créditos

- **Licencia:** [GNU General Public License v3.0 (GPL-3.0-or-later)](LICENSE).
- **Proyecto base:** [FluentFlyout](https://github.com/unchihugo/FluentFlyout) — Copyright (C) 2024–2026 Hugo Li y colaboradores de FluentFlyout.
- **Fork LumiSound:** Copyright (C) 2026 Alan Vázquez Cruz (`ISaicargI`).

### Aviso de marcas de terceros
LumiSound es un proyecto independiente de código abierto. No está afiliado, patrocinado ni respaldado por el proyecto oficial FluentFlyout, Microsoft, Google / YouTube Music, Spotify, Amazon ni SteelSeries. Todas las marcas mencionadas pertenecen a sus respectivos propietarios y se citan únicamente con fines de compatibilidad.
