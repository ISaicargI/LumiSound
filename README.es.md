<p align="center">
  <img src="docs/lumisound-banner.png" alt="LumiSound Banner" width="760" />
</p>

<h1 align="center">LumiSound</h1>

<p align="center">
  <strong>Central de Audio, Mezclador por App y Control Multimedia para Windows 11</strong><br />
  <sub>Est&eacute;tica Obsidian + Cyan en la barra de tareas &middot; Desarrollado por <strong>Alan V&aacute;zquez Cruz (<code>ISaicargI</code>)</strong> &middot; Fork independiente GPL v3 basado en <a href="https://github.com/unchihugo/FluentFlyout">FluentFlyout</a></sub>
</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9N47FVS5KG0S"><img src="https://img.shields.io/badge/Microsoft%20Store-Disponible-0078D4?style=flat-square&logo=microsoft&logoColor=white" alt="Disponible en Microsoft Store" /></a>
  <a href="https://github.com/ISaicargI/LumiSound/releases/latest"><img src="https://img.shields.io/github/v/release/ISaicargI/LumiSound?style=flat-square&color=22d3ee&label=Release" alt="Latest Release" /></a>
  <a href="https://github.com/ISaicargI/LumiSound/releases"><img src="https://img.shields.io/github/downloads/ISaicargI/LumiSound/total?style=flat-square&color=0891b2&label=Descargas" alt="Descargas" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/Licencia-GPL%20v3-blue?style=flat-square" alt="Licencia GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows%2011-x64%20%7C%20.NET%2010-161618?style=flat-square&logo=windows11&logoColor=22d3ee" alt="Windows 11 x64 .NET 10" />
  <a href="https://github.com/sponsors/ISaicargI"><img src="https://img.shields.io/badge/Sponsor-GitHub%20Sponsors-ea4aaa?style=flat-square&logo=githubsponsors" alt="GitHub Sponsors" /></a>
  <a href="https://ko-fi.com/saicarg"><img src="https://img.shields.io/badge/Ko--fi-Apoyar-ff5e5b?style=flat-square&logo=kofi&logoColor=white" alt="Ko-fi" /></a>
</p>

<p align="center">
  <a href="README.md">English</a> &middot; <strong>Espa&ntilde;ol</strong> &middot; <a href="https://isaicargi.github.io/LumiSound/">Sitio Web</a> &middot; <a href="https://apps.microsoft.com/detail/9N47FVS5KG0S">Microsoft Store</a> &middot; <a href="https://github.com/ISaicargI/LumiSound/releases/latest">GitHub Releases</a>
</p>

---

## Demostraci&oacute;n r&aacute;pida

Mira **LumiSound** en acci&oacute;n desde el [sitio web oficial](https://isaicargi.github.io/LumiSound/#demo) o abre directamente [`docs/demo/lumisound.mov`](docs/demo/lumisound.mov):

- Abre la **Central de Audio Obsidian + Cyan** desde la barra de tareas de Windows 11
- Cambia la salida de cualquier aplicaci&oacute;n en 1 clic con `[⇄]` y ajusta vol&uacute;menes individuales en **Mezclador**
- Silencia el micr&oacute;fono al instante, agrega canciones a **YouTube Music Desktop** y observa a **Lumi** reaccionar al audio en vivo

---

## &iquest;Por qu&eacute; LumiSound?

**LumiSound** toma la base abierta de [FluentFlyout](https://github.com/unchihugo/FluentFlyout) y la convierte en una **Central de Audio todo-en-uno** con est&eacute;tica oscura (**Obsidian `#161618` + Cyan `#22D3EE`**) anclada a la barra de tareas de Windows 11, evitando abrir m&uacute;ltiples ventanas o utilidades separadas.

| Caracter&iacute;stica | Windows 11 nativo | EarTrumpet | **LumiSound** |
|---|:---:|:---:|:---:|
| Mezclador por app desde barra de tareas | Lento (2+ clics) | S&iacute; | **S&iacute; (agrupado por proceso)** |
| Ruteo persistente por app `[⇄]` en 1 clic | Oculto en Configuraci&oacute;n | Clic derecho | **S&iacute; (`IPolicyConfig` persistente)** |
| Mute r&aacute;pido de micr&oacute;fono y ganancia | Configuraci&oacute;n aparte | No | **S&iacute; (footer + selector en Mezclador)** |
| Central multimedia multi-fuente y b&uacute;squeda | Configuraci&oacute;n r&aacute;pida b&aacute;sica | No | **S&iacute; (YTM / Spotify / Amazon)** |
| Cola en vivo para YouTube Music Desktop | No | No | **S&iacute; (a&ntilde;adir `+` / saltar / quitar)** |
| Salida f&iacute;sica autom&aacute;tica SteelSeries Sonar | No | No | **S&iacute; (solo si Sonar est&aacute; activo)** |
| Mascota reactiva al audio (**Lumi**) | No | No | **S&iacute; (12 colores, vector WASAPI)** |
| 100% gratis, abierto y sin telemetr&iacute;a | Cerrado | Gratis | **GPL v3 &middot; Cero telemetr&iacute;a** |

---

## Novedades de LumiSound

- **Central de Audio (`Multimedia | Mezclador`):** panel unificado sobre el widget de la barra de tareas con b&uacute;squeda en vivo, fijado de fuentes y bot&oacute;n `[↗]` para traer la aplicaci&oacute;n al frente.
- **Mezclador integrado (reemplazo ligero de EarTrumpet):**
  - Control de volumen maestro y por aplicaci&oacute;n agrupado por proceso, sin sesiones fantasma duplicadas.
  - Bot&oacute;n **`[⇄]`** para mover cualquier aplicaci&oacute;n a otro canal o salida de audio usando el ruteo persistente nativo de Windows.
  - Cambio r&aacute;pido de dispositivo de salida predeterminado en 1 clic.
- **Control r&aacute;pido de micr&oacute;fono (`DataFlow.Capture`):** bot&oacute;n de silencio r&aacute;pido en el footer (indicador rojo al mutear) + control de ganancia y selector de micr&oacute;fono en el Mezclador.
- **B&uacute;squeda y cola r&aacute;pida de YouTube Music Desktop:** b&uacute;squeda en vivo (YTM / Spotify / Amazon), bot&oacute;n `+` para a&ntilde;adir a la fila y vista desplegable de la cola para saltar o quitar canciones.
- **Integraci&oacute;n opcional autom&aacute;tica con SteelSeries Sonar:** si SteelSeries GG/Sonar est&aacute; activo, permite cambiar la salida f&iacute;sica (`Headphones`, monitor, bocinas) de cada canal (`MEDIOS`, `JUEGOS`, `AUX`, `CHAT`) directo desde LumiSound. En equipos sin Sonar funciona 100% universal sin mostrar controles extra.
- **Lumi (mascota Kitsune chibi original):** zorrito chibi anime 100% vectorial, reactivo al audio WASAPI, con 12 colores y aud&iacute;fonos opcionales.
- **Cero telemetr&iacute;a:** no contacta servidores privados ni recopila anal&iacute;ticas. Consulta [PRIVACY-POLICY.md](PRIVACY-POLICY.md).

---

## Descarga e instalaci&oacute;n

Instala directamente desde **[Microsoft Store](https://apps.microsoft.com/detail/9N47FVS5KG0S)** o descarga los binarios en **[GitHub Releases](https://github.com/ISaicargI/LumiSound/releases/latest)**:

### Opci&oacute;n 1: Microsoft Store *(recomendado)*
1. Abre **[LumiSound en Microsoft Store](https://apps.microsoft.com/detail/9N47FVS5KG0S)**.
2. Haz clic en **Obtener / Instalar** para instalaci&oacute;n en 1 clic, actualizaciones autom&aacute;ticas y sin avisos de SmartScreen.

### Opci&oacute;n 2: Instalador de Windows (`.exe`)
1. Descarga **[`LumiSound-v1.1.1-lumisound-win-x64-Setup.exe`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-Setup.exe)**.
2. Ejec&uacute;talo y sigue el asistente (instalaci&oacute;n a nivel usuario sin permisos de administrador; accesos directos opcionales e inicio con Windows).

### Opci&oacute;n 3: Versi&oacute;n portable (`.zip`)
1. Descarga **[`LumiSound-v1.1.1-lumisound-win-x64-portable.zip`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-portable.zip)**.
2. Extrae la carpeta **`LumiSound`** en la ubicaci&oacute;n que prefieras.
3. Abre la carpeta `LumiSound` y ejecuta **`LumiSound.exe`**.

### Opci&oacute;n 4: WinGet *(Manifiestos listos en `packaging/winget/`)*
Una vez aprobado el PR en `microsoft/winget-pkgs`, podr&aacute;s instalarlo con:
```powershell
winget install ISaicargI.LumiSound
```

### Verificar integridad (`v1.1.1-lumisound`)
Comprueba contra [`SHA256SUMS.txt`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/SHA256SUMS.txt) en PowerShell:
```powershell
Get-FileHash .\LumiSound-v1.1.1-lumisound-win-x64-Setup.exe -Algorithm SHA256
# Esperado: 97ECDAF3C4BA09CD4ED550DBD5587C986C42496A0D2F4BA157827B89D5B784ED
```
- SHA-256 del ZIP portable: `25D640CF53983FF2A8A8FD2ADD9D6E0B3CBDEE52D94D7C00AC9EE468F67A8552`

> **Nota sobre Windows SmartScreen:** Al ser un proyecto independiente de c&oacute;digo abierto sin certificado comercial EV de pago, Windows puede mostrar una advertencia inicial (*"Windows protegi&oacute; su PC"* &rarr; *M&aacute;s informaci&oacute;n &rarr; Ejecutar de todas formas*). Todos los binarios oficiales se compilan p&uacute;blicamente mediante **GitHub Actions** ([`.github/workflows/release.yml`](.github/workflows/release.yml)) con sumas SHA-256 verificables.

---

## Compilar desde el c&oacute;digo fuente

Requisitos: **Windows 11 (x64)** y **.NET 10 SDK**.

```powershell
git clone https://github.com/ISaicargI/LumiSound.git
cd LumiSound
dotnet build ".\FluentFlyoutWPF\FluentFlyout.csproj" -c Release -p:Platform=x64
```

---

## Apoya el proyecto (Donaciones voluntarias)

**LumiSound es 100% gratuito, de c&oacute;digo abierto (GPL v3) y sin funciones bloqueadas tras pagos.**  
Si te ahorra tiempo o te gusta el proyecto, puedes apoyar su mantenimiento de forma voluntaria (pago con tarjeta/Stripe compatible v&iacute;a Sponsors y Ko-fi):

- **GitHub Sponsors:** [github.com/sponsors/ISaicargI](https://github.com/sponsors/ISaicargI)
- **Ko-fi:** [ko-fi.com/saicarg](https://ko-fi.com/saicarg)
<!-- Enlace directo opcional de Stripe Payment Link: descomenta y pega tu URL https://buy.stripe.com/... abajo
- **Stripe (Tarjeta directa):** [Apoyar con Stripe](https://buy.stripe.com/TU_ENLACE_DE_PAGO)
-->

> Las donaciones apoyan &uacute;nicamente el desarrollo y mantenimiento de este fork por **Alan V&aacute;zquez Cruz (`ISaicargI`)**. Tambi&eacute;n te invitamos a conocer y apoyar el proyecto original **[FluentFlyout](https://github.com/unchihugo/FluentFlyout)** de Hugo Li (`unchihugo`).

---

## Licencia y cr&eacute;ditos

- **Licencia:** [GNU General Public License v3.0 (`GPL-3.0-or-later`)](LICENSE).
- **Proyecto base:** [FluentFlyout](https://github.com/unchihugo/FluentFlyout) &mdash; Copyright (C) 2024&ndash;2026 Hugo Li y colaboradores de FluentFlyout.
- **Fork LumiSound:** Copyright (C) 2026 Alan V&aacute;zquez Cruz (`ISaicargI`).

### Aviso de marcas de terceros
LumiSound es un proyecto independiente de c&oacute;digo abierto. No est&aacute; afiliado, patrocinado ni respaldado por el proyecto oficial FluentFlyout, Microsoft, Google / YouTube Music, Spotify, Amazon ni SteelSeries. Todas las marcas mencionadas pertenecen a sus respectivos propietarios y se citan &uacute;nicamente con fines de compatibilidad.
