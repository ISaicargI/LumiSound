(() => {
  const FALLBACK_TAG = "v1.1.1-lumisound";
  const FALLBACK_SETUP =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-Setup.exe";
  const FALLBACK_PORTABLE =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-portable.zip";
  const FALLBACK_SHA =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/SHA256SUMS.txt";

  const i18n = {
    en: {
      "nav.features": "Features",
      "nav.compare": "Compare",
      "nav.install": "Install",
      "nav.support": "Support",
      "nav.download": "Download",
      "hero.badge": "Windows 11 x64 · .NET 10 · GPL v3",
      "hero.title": "Your Windows 11 taskbar audio hub, rebuilt in Obsidian & Cyan.",
      "hero.subtitle":
        "Control per-app volume, route apps across outputs in 1 click, mute your microphone, queue YouTube Music tracks, and switch SteelSeries Sonar devices—all from one lightweight flyout with zero telemetry.",
      "hero.ctaSetup": "Download Setup (.exe)",
      "hero.ctaPortable": "Portable (.zip)",
      "hero.ctaStar": "★ Star on GitHub",
      "hero.meta":
        "100% Free & Open Source · Independent community fork of FluentFlyout · Built by Alan Vázquez Cruz (ISaicargI)",
      "features.eyebrow": "WHY LUMISOUND",
      "features.title": "One flyout instead of four separate apps.",
      "features.subtitle":
        "Designed to feel instantaneous on Windows 11 while giving power users complete control over playback, capture, and media queues.",
      "f1.title": "Per-App Mixer",
      "f1.desc":
        "Master and per-application sliders grouped cleanly by process, eliminating duplicate phantom sessions and replacing EarTrumpet natively.",
      "f2.title": "1-Click [⇄] App Routing",
      "f2.desc":
        "Move any running app to headphones, speakers, or virtual channels instantly using Windows persistent per-app output routing.",
      "f3.title": "Quick Mic Control",
      "f3.desc":
        "Mute your active microphone from the persistent footer with a clear red indicator, plus capture gain and input device switching in Mixer.",
      "f4.title": "YTM Search & Queue",
      "f4.desc":
        "Search live across YouTube Music, Spotify, or Amazon, queue songs with +, and inspect or skip tracks in the expandable YouTube Music Desktop queue.",
      "f5.title": "Auto SteelSeries Sonar",
      "f5.desc":
        "Detects Sonar automatically when active to group Media, Gaming, Aux, and Chat and switch physical outputs—staying clean on non-Sonar PCs.",
      "f6.title": "Lumi Mascot & Zero Telemetry",
      "f6.desc":
        "Includes Lumi, a 100% vector WASAPI audio-reactive Kitsune mascot with 12 colors and headphones—all with zero analytics or tracking.",
      "compare.eyebrow": "COMPARISON",
      "compare.title": "How LumiSound stacks up",
      "tbl.feature": "Capability",
      "tbl.win11": "Windows 11 Native",
      "tbl.r1": "Process-grouped taskbar mixer",
      "tbl.r2": "Persistent per-app output routing",
      "tbl.r3": "Quick mic mute & gain",
      "tbl.r4": "Multi-source SMTC hub & YTM queue",
      "tbl.r5": "SteelSeries Sonar physical switching",
      "tbl.r6": "Audio-reactive vector mascot",
      "tbl.r7": "License & Telemetry",
      "tbl.slow": "Slow (2+ clicks)",
      "tbl.yes": "Yes",
      "tbl.yesFast": "Yes (1-click Obsidian UI)",
      "tbl.buried": "Buried in Settings",
      "tbl.rightClick": "Right-click menu",
      "tbl.yesRoute": "Yes ([⇄] button)",
      "tbl.noSeparate": "Separate settings",
      "tbl.no": "No",
      "tbl.yesMic": "Yes (Footer + Mixer)",
      "tbl.basic": "Basic Quick Settings",
      "tbl.yesSonar": "Yes (Auto-detected)",
      "tbl.yesLumi": "Lumi (12 colors)",
      "tbl.closed": "Proprietary",
      "tbl.free": "Freeware",
      "tbl.open": "GPL v3 · Zero Telemetry",
      "install.eyebrow": "GET STARTED",
      "install.title": "Install in seconds, verify every byte.",
      "install.subtitle":
        "All binaries are built transparently via GitHub Actions with published SHA-256 checksums.",
      "inst.setupTitle": "Windows Installer (.exe)",
      "inst.setupDesc":
        "User-scope Inno Setup installer (no admin required). Optional desktop shortcut and autostart.",
      "inst.setupBtn": "Download Setup.exe",
      "inst.portTitle": "Portable Archive (.zip)",
      "inst.portDesc":
        "Self-contained .NET 10 win-x64 folder. Extract anywhere and launch LumiSound.exe directly.",
      "inst.portBtn": "Download Portable.zip",
      "inst.wingetTitle": "WinGet (Pending PR)",
      "inst.wingetDesc":
        "Manifests are ready in packaging/winget/. Once merged in winget-pkgs, install via terminal:",
      "inst.copy": "Copy",
      "inst.copied": "Copied",
      "trust.title": "Windows SmartScreen & Integrity Verification",
      "trust.desc":
        "Because LumiSound is an independent open-source release without a paid commercial EV certificate, Windows SmartScreen may show a first-run prompt (More info → Run anyway). Verify your download anytime using SHA256SUMS.txt or inspect the public GitHub Actions workflow.",
      "trust.workflow": "GitHub Actions Build →",
      "trust.privacy": "Privacy Policy →",
      "support.eyebrow": "SUPPORT DEVELOPMENT",
      "support.title": "100% Free Forever. Supported by You.",
      "support.subtitle":
        "No paywalls, no locked features, no ads. If LumiSound improves your daily workflow, voluntary tips help keep updates coming (cards/Stripe supported via Sponsors & Ko-fi).",
      "support.ghDesc":
        "One-time or monthly sponsorship directly on GitHub with zero platform fees for developers.",
      "support.ghBtn": "Sponsor on GitHub →",
      "support.kofiDesc":
        "Buy a coffee in seconds without creating an account. Supports cards via Stripe and PayPal.",
      "support.kofiBtn": "Support on Ko-fi →",
      "footer.credits":
        '<strong>LumiSound</strong> &copy; 2026 Alan Vázquez Cruz (<code>ISaicargI</code>) &middot; Licensed under <a href="https://github.com/ISaicargI/LumiSound/blob/master/LICENSE" target="_blank" rel="noopener noreferrer">GNU GPL v3</a> &middot; Independent fork of <a href="https://github.com/unchihugo/FluentFlyout" target="_blank" rel="noopener noreferrer">FluentFlyout</a> by Hugo Li (<code>unchihugo</code>).',
      "footer.disclaimer":
        "Not affiliated with Microsoft, Google / YouTube Music, Spotify, Amazon, or SteelSeries. All trademarks belong to their respective owners."
    },
    es: {
      "nav.features": "Funciones",
      "nav.compare": "Comparativa",
      "nav.install": "Instalar",
      "nav.support": "Apoyar",
      "nav.download": "Descargar",
      "hero.badge": "Windows 11 x64 · .NET 10 · GPL v3",
      "hero.title": "Tu central de audio para Windows 11, en estética Obsidian & Cyan.",
      "hero.subtitle":
        "Controla el volumen por app, cambia salidas en 1 clic, silencia tu micrófono, encola canciones en YouTube Music y gestiona SteelSeries Sonar desde un solo flyout ligero sin telemetría.",
      "hero.ctaSetup": "Descargar Instalador (.exe)",
      "hero.ctaPortable": "Versión Portable (.zip)",
      "hero.ctaStar": "★ Dar Star en GitHub",
      "hero.meta":
        "100% Gratis y Open Source · Fork comunitario independiente de FluentFlyout · Por Alan Vázquez Cruz (ISaicargI)",
      "features.eyebrow": "POR QUÉ LUMISOUND",
      "features.title": "Un solo flyout en lugar de cuatro apps separadas.",
      "features.subtitle":
        "Diseñado para sentirse instantáneo en Windows 11 y dar control total sobre reproducción, micrófono y colas multimedia.",
      "f1.title": "Mezclador por App",
      "f1.desc":
        "Controles maestro y por aplicación agrupados limpiamente por proceso, eliminando sesiones fantasma duplicadas y reemplazando a EarTrumpet.",
      "f2.title": "Ruteo [⇄] en 1 Clic",
      "f2.desc":
        "Mueve cualquier app activa a audífonos, bocinas o canales virtuales al instante usando el ruteo persistente nativo de Windows.",
      "f3.title": "Control Rápido de Micrófono",
      "f3.desc":
        "Silencia tu micrófono desde el footer persistente con indicador rojo claro, además de ganancia y selector de entrada en el Mezclador.",
      "f4.title": "Búsqueda y Cola YTM",
      "f4.desc":
        "Busca en vivo en YouTube Music, Spotify o Amazon, añade canciones con + y administra la cola desplegable de YouTube Music Desktop.",
      "f5.title": "SteelSeries Sonar Automático",
      "f5.desc":
        "Detecta Sonar automáticamente si está activo para agrupar Medios, Juegos, Aux y Chat y cambiar salidas físicas, sin estorbar en otros equipos.",
      "f6.title": "Mascota Lumi y Cero Telemetría",
      "f6.desc":
        "Incluye a Lumi, una mascota Kitsune 100% vectorial reactiva al audio WASAPI con 12 colores y audífonos opcionales, sin rastreo ni analíticas.",
      "compare.eyebrow": "COMPARATIVA",
      "compare.title": "LumiSound frente a las alternativas",
      "tbl.feature": "Capacidad",
      "tbl.win11": "Windows 11 nativo",
      "tbl.r1": "Mezclador agrupado por proceso",
      "tbl.r2": "Ruteo persistente por aplicación",
      "tbl.r3": "Mute rápido y ganancia de micrófono",
      "tbl.r4": "Central SMTC multi-fuente y cola YTM",
      "tbl.r5": "Cambio de salida física SteelSeries Sonar",
      "tbl.r6": "Mascota vectorial reactiva al audio",
      "tbl.r7": "Licencia y Telemetría",
      "tbl.slow": "Lento (2+ clics)",
      "tbl.yes": "Sí",
      "tbl.yesFast": "Sí (UI Obsidian en 1 clic)",
      "tbl.buried": "Oculto en Configuración",
      "tbl.rightClick": "Menú clic derecho",
      "tbl.yesRoute": "Sí (Botón [⇄])",
      "tbl.noSeparate": "Configuración aparte",
      "tbl.no": "No",
      "tbl.yesMic": "Sí (Footer + Mezclador)",
      "tbl.basic": "Configuración rápida básica",
      "tbl.yesSonar": "Sí (Autodetectado)",
      "tbl.yesLumi": "Lumi (12 colores)",
      "tbl.closed": "Propietario",
      "tbl.free": "Freeware",
      "tbl.open": "GPL v3 · Cero Telemetría",
      "install.eyebrow": "COMENZAR",
      "install.title": "Instala en segundos, verifica cada byte.",
      "install.subtitle":
        "Todos los binarios se compilan de forma transparente en GitHub Actions con sumas SHA-256 públicas.",
      "inst.setupTitle": "Instalador Windows (.exe)",
      "inst.setupDesc":
        "Instalador Inno Setup a nivel usuario (sin permisos de admin). Acceso directo e inicio automático opcional.",
      "inst.setupBtn": "Descargar Setup.exe",
      "inst.portTitle": "Archivo Portable (.zip)",
      "inst.portDesc":
        "Carpeta autocontenida .NET 10 win-x64. Extrae donde quieras y ejecuta LumiSound.exe directo.",
      "inst.portBtn": "Descargar Portable.zip",
      "inst.wingetTitle": "WinGet (PR pendiente)",
      "inst.wingetDesc":
        "Manifiestos listos en packaging/winget/. Al aprobarse en winget-pkgs podrás instalar con:",
      "inst.copy": "Copiar",
      "inst.copied": "Copiado",
      "trust.title": "Windows SmartScreen y Verificación de Integridad",
      "trust.desc":
        "Al ser un proyecto independiente de código abierto sin certificado EV comercial de pago, Windows SmartScreen puede mostrar un aviso inicial (Más información → Ejecutar de todas formas). Verifica tu descarga con SHA256SUMS.txt o revisa el flujo público de GitHub Actions.",
      "trust.workflow": "Compilación GitHub Actions →",
      "trust.privacy": "Política de Privacidad →",
      "support.eyebrow": "APOYA EL PROYECTO",
      "support.title": "100% Gratis Siempre. Impulsado por Ti.",
      "support.subtitle":
        "Sin muros de pago ni funciones bloqueadas. Si LumiSound mejora tu flujo diario, cualquier apoyo voluntario ayuda a mantenerlo (tarjeta/Stripe compatible vía Sponsors y Ko-fi).",
      "support.ghDesc":
        "Patrocinio único o mensual directo en GitHub sin comisiones de plataforma para el creador.",
      "support.ghBtn": "Patrocinar en GitHub →",
      "support.kofiDesc":
        "Invita un café en segundos sin crear cuenta. Compatible con tarjetas vía Stripe y PayPal.",
      "support.kofiBtn": "Apoyar en Ko-fi →",
      "footer.credits":
        '<strong>LumiSound</strong> &copy; 2026 Alan Vázquez Cruz (<code>ISaicargI</code>) &middot; Licencia <a href="https://github.com/ISaicargI/LumiSound/blob/master/LICENSE" target="_blank" rel="noopener noreferrer">GNU GPL v3</a> &middot; Fork independiente de <a href="https://github.com/unchihugo/FluentFlyout" target="_blank" rel="noopener noreferrer">FluentFlyout</a> por Hugo Li (<code>unchihugo</code>).',
      "footer.disclaimer":
        "No afiliado a Microsoft, Google / YouTube Music, Spotify, Amazon ni SteelSeries. Todas las marcas pertenecen a sus respectivos dueños."
    }
  };

  let currentLang = "en";

  function applyLang(lang) {
    currentLang = lang === "es" ? "es" : "en";
    document.documentElement.lang = currentLang;
    const dict = i18n[currentLang];
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (dict[key] !== undefined) {
        if (key === "footer.credits") {
          el.innerHTML = dict[key];
        } else {
          el.textContent = dict[key];
        }
      }
    });
    const toggle = document.getElementById("lang-toggle");
    if (toggle) {
      toggle.textContent = currentLang === "en" ? "ES" : "EN";
    }
    try {
      localStorage.setItem("lumisound_lang", currentLang);
    } catch (_) {
      // Ignore storage restrictions
    }
  }

  function initLang() {
    let saved = null;
    try {
      saved = localStorage.getItem("lumisound_lang");
    } catch (_) {
      saved = null;
    }
    if (saved === "en" || saved === "es") {
      applyLang(saved);
    } else {
      const browserLang = (navigator.language || "").toLowerCase();
      applyLang(browserLang.startsWith("es") ? "es" : "en");
    }

    const toggle = document.getElementById("lang-toggle");
    if (toggle) {
      toggle.addEventListener("click", () => {
        applyLang(currentLang === "en" ? "es" : "en");
      });
    }
  }

  function initCopyButtons() {
    document.querySelectorAll(".copy-btn").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const targetId = btn.getAttribute("data-copy-target");
        const target = targetId ? document.getElementById(targetId) : null;
        if (!target) return;
        try {
          await navigator.clipboard.writeText(target.textContent.trim());
          btn.textContent = i18n[currentLang]["inst.copied"];
          setTimeout(() => {
            btn.textContent = i18n[currentLang]["inst.copy"];
          }, 1800);
        } catch (_) {
          // Clipboard API unavailable
        }
      });
    });
  }

  async function hydrateLatestRelease() {
    try {
      const res = await fetch(
        "https://api.github.com/repos/ISaicargI/LumiSound/releases/latest",
        { headers: { Accept: "application/vnd.github+json" } }
      );
      if (!res.ok) return;
      const data = await res.json();
      const assets = Array.isArray(data.assets) ? data.assets : [];

      const setupAsset = assets.find((a) => /Setup\.exe$/i.test(a.name));
      const portableAsset = assets.find((a) => /portable\.zip$/i.test(a.name));
      const shaAsset = assets.find((a) => a.name === "SHA256SUMS.txt");

      const setupUrl = setupAsset ? setupAsset.browser_download_url : FALLBACK_SETUP;
      const portableUrl = portableAsset ? portableAsset.browser_download_url : FALLBACK_PORTABLE;
      const shaUrl = shaAsset ? shaAsset.browser_download_url : FALLBACK_SHA;

      ["nav-download-btn", "hero-setup-btn", "card-setup-btn"].forEach((id) => {
        const el = document.getElementById(id);
        if (el) el.href = setupUrl;
      });
      ["hero-portable-btn", "card-portable-btn"].forEach((id) => {
        const el = document.getElementById(id);
        if (el) el.href = portableUrl;
      });

      const shaLink = document.getElementById("sha-link");
      if (shaLink) shaLink.href = shaUrl;

      if (setupAsset && setupAsset.name) {
        const shaCmd = document.getElementById("sha-cmd");
        if (shaCmd) {
          shaCmd.textContent = `Get-FileHash .\\${setupAsset.name} -Algorithm SHA256`;
        }
      }

      const tagEl = document.getElementById("release-tag-text");
      if (tagEl && data.tag_name) tagEl.textContent = data.tag_name;

      const releasePill = document.getElementById("release-pill");
      if (releasePill && data.html_url) releasePill.href = data.html_url;

      const totalDownloads = assets.reduce(
        (sum, a) => sum + (typeof a.download_count === "number" ? a.download_count : 0),
        0
      );
      const dlPill = document.getElementById("downloads-pill");
      if (dlPill && totalDownloads > 0) {
        dlPill.textContent = `${totalDownloads.toLocaleString()} downloads`;
        dlPill.classList.remove("hidden");
      }
    } catch (_) {
      const tagEl = document.getElementById("release-tag-text");
      if (tagEl && !tagEl.textContent) tagEl.textContent = FALLBACK_TAG;
    }
  }

  initLang();
  initCopyButtons();
  hydrateLatestRelease();
})();
