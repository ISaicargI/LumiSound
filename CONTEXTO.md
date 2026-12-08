# Contexto del Proyecto — LumiSound

## 1. Identidad y Entorno (Anfitrión Windows)
- **Ruta del repositorio**: `C:\Proyectos\LumiSound`
- **Proyecto principal**: `FluentFlyoutWPF\FluentFlyout.csproj`
- **Stack**: C# / WPF / `.NET 10` (`net10.0-windows10.0.22000.0`), compilación `Release x64`.
- **Equipo objetivo**: ASUS TUF Gaming A15 (`FA506QM`), AMD Radeon + NVIDIA RTX 3060 Laptop GPU, audio físico `Headphones (Realtek(R) Audio)` + canales virtuales **SteelSeries Sonar** (`Media`, `Gaming`, `Aux`, `Chat`).
- **Estética**: Tema **Obsidian** (`#161618`) con acento **Cyan** (`#22D3EE`).

## 2. Reglas Críticas de Compilación y Ejecución
1. **NUNCA ejecutar `FluentFlyout.exe` desde terminal automatizada (`run_command`)**: se queda atrapado en un escritorio oculto reteniendo el mutex global `FluentFlyout` y bloquea el lanzamiento en el escritorio real.
2. **Flujo obligatorio tras editar código**:
   - Cerrar procesos previos de `FluentFlyout`.
   - Compilar:
     ```powershell
     dotnet build "C:\Proyectos\LumiSound\FluentFlyoutWPF\FluentFlyout.csproj" -c Release -p:Platform=x64 --no-restore --nologo -v minimal
     ```
     *(si falla `NETSDK1112` tras actualización de SDK, quitar `--no-restore` una vez)*.
   - Verificar `0 Errores` y `0` procesos `FluentFlyout` activos.
   - Alan lo abre manualmente en su escritorio con **Flow Launcher (`Alt + Espacio`)** → `LumiSound` o Menú Inicio.
3. **Limpieza**: cero archivos temporales residuales.

## 3. Arquitectura y Archivos Clave
- `FluentFlyoutWPF\Windows\SourcesHubWindow.cs`: **Central de Audio** (`438px` de ancho), pestañas **Multimedia | Mezclador**, buscador en vivo, agrupación por canales Sonar y multi-video Chrome, menú `[⋯]` en tarjetas y pie con salida activa.
- `FluentFlyoutWPF\Classes\Utils\AudioMixerHelper.cs`: Mezclador de audio tipo **EarTrumpet** (enumeración de dispositivos `DataFlow.Render` con `NAudio.CoreAudioApi`, cambio de salida predeterminada vía COM `IPolicyConfig` para `eConsole`/`eMultimedia`/`eCommunications`, volumen/mute maestro y por app agrupado por proceso).
- `FluentFlyoutWPF\Classes\Utils\YtMusicApiBridge.cs`: Integración con **YouTube Music Desktop** (arranque en frío en `watch?v=<id>&list=RDAMVM<id>`, búsqueda pública Innertube cuando está cerrado, cambio rápido de canción priorizando `INSERT_AFTER_CURRENT_VIDEO` cuando ya está abierto).
- `FluentFlyoutWPF\Controls\AmongUsWalkerControl.cs` + `Resources\AmongUs\amongus_sheet.png`: Tripulante oficial de Among Us (5 frames de Innersloth, 12 colores con shader en vivo, audífonos activables, velocidad calibrada a `135ms`/paso ≈ `1.0x` Unity en ciclo `[1, 3, 2, 4]`, detención inmediata al pausar).
- `FluentFlyoutWPF\Classes\Visualizer.cs`: Visualizador de audio; prioriza la salida física maestra (`Headphones (Realtek)`) para evitar bloqueos con canales Sonar y expone `Visualizer.IsAudioAudible` (`200ms` de hold).
- `FluentFlyoutWPF\MainWindow.xaml.cs`: Gestión de `MediaManager` (`Dubya.WindowsMediaController 2.5.6`) con autorrecuperación de sesiones SMTC.
- `FluentFlyoutWPF\Controls\TaskbarWidgetControl.xaml.cs`, `Windows\TaskbarWindow.xaml.cs`, `ViewModels\UserSettings.cs`: Widget de barra de tareas y configuración persistente.

## 4. Funcionalidades Ya Implementadas
1. **Central de Audio (Pestaña Multimedia)**:
   - Agrupación por canal SteelSeries Sonar (`SONAR • MEDIOS/JUEGOS/AUX/CHAT`) y sesiones múltiples de Chrome.
   - Búsqueda en vivo en **YTM / Spotify / Amazon** con botón `+` para añadir a la cola.
   - Botones de tarjeta simplificados: `[↗]` (*Traer aplicación al frente*) visible y `[⋯]` con popup oscuro Obsidian (*Fijar / Quitar fijado*, *Prioridad Auto*, *Silenciar / Activar sonido*, *Abrir en Mezclador*).
   - Pill compacto `Fijado ×` en encabezado (solo visible cuando hay fuente fijada).
2. **Mezclador Integrado (Reemplazo de EarTrumpet)**:
   - Pestaña **Mezclador** (también accesible haciendo clic en la salida del footer).
   - Tarjetas por dispositivo activo (predeterminado + dispositivos con apps sonando): botón `Predeterminado` / `Usar salida`, volumen/mute maestro y controles por app (ícono, nombre, mute, slider, `%`).
   - Sección compacta `OTRAS SALIDAS DE AUDIO` para cambio rápido.
   - Actualización eficiente cada `1s` con snapshot único (`Dictionary<string, MixerDeviceSnapshot>`).
3. **Correcciones de Estabilidad**:
   - **Bug `0 fuentes` (desincronización SMTC)**: `EnsureMediaSessionsSyncedAsync()` compara `CurrentMediaSessions` contra WinRT `GlobalSystemMediaTransportControlsSessionManager.GetSessions()`, ejecuta `ForceUpdate()` y recrea `MediaManager` si persiste. Se dispara cada `3s` solo si hay audio audible sin sesiones, al desbloquear/reanudar Windows y al abrir la Central vacía.
   - **Toggle del widget en barra de tareas**: guardia de `320ms` (`_lastClosedByDeactivateUtc`) para que hacer clic en el widget con la Central abierta la cierre en lugar de reabrirla.
   - **Inicio instantáneo**: tarea programada `FluentFlyoutOxfordInstant` (apuntando a `C:\Proyectos\LumiSound\...`).

## 5. Respaldo Automático en OneDrive
- **Tarea programada**: `AlanProyectosSync` (cada 15 minutos y al iniciar sesión con `pythonw.exe`, completamente silenciosa sin ventanas).
- **Script**: `C:\Proyectos\_sync_onedrive.py`
- **Origen → Destino**: `C:\Proyectos\<proyecto>` → `C:\Users\Alan Vazquez Cruz\OneDrive\Proyectos\<proyecto>` (respalda cada carpeta individualmente sin tocar otros proyectos de OneDrive como `A.M.E.I` o `ARQRO`).
- **Exclusiones**: `bin`, `obj`, `.vs`, `node_modules`, `__pycache__`, `.venv`, `*.user`, `*.suo`, `*.tmp`, `.last_sync.log`.
- **Log de estado**: `C:\Proyectos\.last_sync.log`

## 6. Pendientes de Prueba y Limpieza de Apps
- **Validar en escritorio real la compilación actual** (`Release x64`):
  - Pestaña **Mezclador** (cambio de salida predeterminada, sliders por app en Sonar/Realtek).
  - Menú `[⋯]` en tarjetas y botón `[↗]` visible.
  - Cierre con clic en el mismo widget de la barra de tareas.
  - Que no vuelva a ocurrir el bug de `0 fuentes` con videos en Chrome.
- **Limpieza de apps de personalización redundantes** *(NO desinstalar hasta que Alan confirme tras probar el Mezclador)*:
  - **EarTrumpet** (`40459File-New-Project.EarTrumpet`) → listo para desinstalar si el Mezclador convence.
  - **TranslucentTB** (`28017CharlesMilette.TranslucentTB`) → opcional (posible redundancia con mod `windows-11-taskbar-styler` de Windhawk).
  - **Zebar** (`C:\Program Files\glzr.io\Zebar`, inactivo) → opcional.
  - **Conservar**: Windhawk (6 mods activos), Wallpaper Engine, Flow Launcher, PowerToys, QuickLook, Everything, Starship, SteelSeries GG/Sonar.
- **Mejora pendiente por revisar si aplica**: latencia restante al cambiar canción desde búsqueda en YouTube Music Desktop cuando ya está abierto.
