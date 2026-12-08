# Política de Privacidad — LumiSound

*Última actualización: Diciembre 2026*

**LumiSound** (fork comunitario de FluentFlyout mantenido por Alan Vázquez Cruz / `ISaicargI`) está diseñado bajo el principio de privacidad local y transparencia total.

## 1. Datos personales y telemetría
- **Cero recolección de datos personales:** LumiSound no solicita cuentas, correos, nombres ni identificadores de usuario.
- **Cero telemetría ni analíticas:** se desactivaron las llamadas a servidores de experimentos/telemetría. La aplicación no envía estadísticas de uso ni diagnósticos a terceros.

## 2. Conexiones de red realizadas por la aplicación
LumiSound solo realiza conexiones en los siguientes casos concretos:
1. **Conexiones locales (`127.0.0.1`):**
   - **YouTube Music Desktop API (`http://127.0.0.1:26538`)**: para leer/controlar la cola, modo repetición y aleatorio cuando el usuario usa YTM Desktop localmente.
   - **SteelSeries GG / Sonar (`https://127.0.0.1:<puerto>` / `http://127.0.0.1:<puerto>`)**: únicamente si SteelSeries GG está instalado en el equipo, para consultar y cambiar la salida física de los canales Sonar.
2. **Búsquedas iniciadas manualmente por el usuario:**
   - Al escribir una consulta y presionar Enter en el buscador de la Central de Audio, se envía únicamente el texto buscado a YouTube Music (`music.youtube.com/youtubei/v1/search`) o al catálogo público de iTunes (`itunes.apple.com/search`) según el modo elegido.
3. **Comprobación de actualizaciones (GitHub Releases):**
   - Consulta pública en modo lectura a `https://api.github.com/repos/ISaicargI/LumiSound/releases/latest` para avisar si existe una versión nueva.

## 3. Almacenamiento local
- Todas las preferencias (tema, color de Lumi, fuente fijada, filtros de apps) y registros de errores (`NLog`) se guardan exclusivamente en tu computadora.

## 4. Código abierto verificable
Todo el comportamiento de red descrito arriba puede auditarse directamente en el código fuente público bajo licencia **GNU GPL v3**: https://github.com/ISaicargI/LumiSound.
