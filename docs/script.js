(() => {
  const FALLBACK_TAG = "v1.1.2-lumisound";
  const FALLBACK_SETUP =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.2-lumisound/LumiSound-v1.1.2-lumisound-win-x64-Setup.exe";
  const FALLBACK_PORTABLE =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.2-lumisound/LumiSound-v1.1.2-lumisound-win-x64-portable.zip";
  const FALLBACK_SHA =
    "https://github.com/ISaicargI/LumiSound/releases/download/v1.1.2-lumisound/SHA256SUMS.txt";

  const PAGE_TITLES = {
    en: {
      home: "LumiSound — Windows 11 Audio Hub, Per-App Mixer & Media Flyout",
      features: "Features & Compatibility — LumiSound",
      install: "Compare & Install — LumiSound",
      support: "Support & Open Source — LumiSound"
    },
    es: {
      home: "LumiSound — Central de Audio, Mezclador por App y Flyout para Windows 11",
      features: "Funciones y Compatibilidad — LumiSound",
      install: "Comparativa e Instalación — LumiSound",
      support: "Apoyar y Código Abierto — LumiSound"
    }
  };

  const i18n = {
    en: {
      "nav.home": "Home",
      "nav.features": "Features",
      "nav.install": "Install",
      "nav.support": "Support",
      "nav.download": "Download",
      "hero.badge": "Windows 11 x64 · .NET 10 · GPL v3",
      "hero.title": "Your Windows 11 taskbar audio hub, rebuilt in Obsidian & Cyan.",
      "hero.subtitle":
        "Control per-app volume, route apps across outputs in 1 click, mute your microphone, search YouTube Music / Spotify / Amazon Music, and manage physical or virtual audio channels like SteelSeries Sonar & VoiceMeeter—with zero telemetry.",
      "hero.ctaStore": "Get from Microsoft Store",
      "hero.ctaSetup": "Setup (.exe)",
      "hero.ctaPortable": "Portable (.zip)",
      "hero.ctaStar": "★ Star on GitHub",
      "hero.meta":
        "100% Free & Open Source · Independent fork of FluentFlyout · By Alan Vázquez Cruz (ISaicargI)",
      "hero.downloadsWord": "downloads",
      "home.compatLabel": "Works with",
      "home.chipAudio": "Realtek & USB Audio",
      "hub.fTag": "Page 01",
      "hub.fTitle": "Features & Audio Compatibility →",
      "hub.fDesc":
        "Per-app mixer, [⇄] routing, mic mute, YTM/Spotify/Amazon search, Sonar, VoiceMeeter & Lumi mascot.",
      "hub.iTag": "Page 02",
      "hub.iTitle": "Compare & Install →",
      "hub.iDesc":
        "Side-by-side comparison vs Windows 11 & EarTrumpet, Setup/Portable/WinGet & SHA-256 verification.",
      "hub.sTag": "Page 03",
      "hub.sTitle": "Support & Open Source →",
      "hub.sDesc":
        "100% free GPL v3 forever. Optional tips via GitHub Sponsors & Ko-fi (cards/Stripe & PayPal).",
      "features.eyebrow": "FEATURES & ECOSYSTEM",
      "features.title": "One taskbar flyout instead of four separate apps.",
      "features.subtitle":
        "Built on .NET 10 and native Windows CoreAudio/SMTC APIs for instant playback, mixer, routing, and microphone control.",
      "f1.title": "Process-Grouped Per-App Mixer",
      "f1.desc":
        "Master and per-app sliders grouped cleanly by process without duplicate phantom sessions, replacing EarTrumpet natively.",
      "f2.title": "1-Click [⇄] App Output Routing",
      "f2.desc":
        "Move any app between headphones, speakers, monitors, or virtual channels instantly via Windows persistent per-app routing.",
      "f3.title": "Quick Mic Mute & Gain",
      "f3.desc":
        "Mute your active microphone from the footer with a clear red indicator, plus capture gain and input selector in Mixer.",
      "f4.title": "YTM, Spotify & Amazon Search",
      "f4.desc":
        "Switch search target between YouTube Music, Spotify, and Amazon Music, plus queue & skip tracks live in YTM Desktop.",
      "f5.title": "Sonar, VoiceMeeter & Virtual Audio",
      "f5.desc":
        "Detects SteelSeries Sonar automatically for physical output switching, and controls VoiceMeeter, VB-Cable & any WASAPI device.",
      "f6.title": "Lumi Mascot & Zero Telemetry",
      "f6.desc":
        "100% vector WASAPI audio-reactive Kitsune mascot with 12 colors and headphones—zero tracking or private servers.",
      "compat.heading": "Media & Audio Compatibility",
      "compat.mediaTitle": "Supported Media Players & Search",
      "compat.m1":
        "<strong>YouTube Music & YTM Desktop:</strong> Live search, <code>+</code> instant queueing, repeat/shuffle, and expandable queue drawer.",
      "compat.m2":
        "<strong>Spotify & Amazon Music:</strong> Direct search integration from the Audio Hub plus full SMTC playback controls & artwork.",
      "compat.m3":
        "<strong>Multi-Session Browsers & Players:</strong> Chrome multi-video grouping, Edge, Brave, VLC, Apple Music, and any Windows SMTC source.",
      "compat.audioTitle": "Audio Routers & Virtual Mixers",
      "compat.a1":
        "<strong>SteelSeries Sonar:</strong> Auto-detected when active; groups Media, Gaming, Aux & Chat and switches physical outputs directly.",
      "compat.a2":
        "<strong>VoiceMeeter & VB-Cable:</strong> Enumerates virtual inputs/outputs (VAIO, AUX, Cable) via CoreAudio/WASAPI for per-app volume & <code>[⇄]</code> routing.",
      "compat.a3":
        "<strong>Standard Windows Audio:</strong> Realtek, USB DACs, Bluetooth headsets, HDMI/DisplayPort monitors, and capture microphones.",
      "install.eyebrow": "COMPARE & INSTALL",
      "install.title": "Install in seconds, verify every byte.",
      "install.subtitle":
        "Compare LumiSound against Windows 11 Native and EarTrumpet, then install directly from Microsoft Store or grab the verified .exe, .zip, or WinGet package.",
      "inst.storeTitle": "Microsoft Store (Recommended)",
      "inst.storeDesc":
        "Official signed package with 1-click install, automatic updates, and zero SmartScreen warnings.",
      "inst.storeBtn": "Get on Microsoft Store",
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
      "trust.sha": "SHA256SUMS.txt →",
      "trust.workflow": "GitHub Actions Build →",
      "trust.privacy": "Privacy Policy →",
      "compare.title": "How LumiSound stacks up",
      "tbl.feature": "Capability",
      "tbl.win11": "Windows 11 Native",
      "tbl.r1": "Process-grouped taskbar mixer",
      "tbl.r2": "Persistent per-app output routing",
      "tbl.r3": "Quick mic mute & gain",
      "tbl.r4": "Multi-source SMTC + YTM / Spotify / Amazon search",
      "tbl.r5": "Sonar, VoiceMeeter & virtual device control",
      "tbl.r6": "Audio-reactive vector mascot",
      "tbl.r7": "License & Telemetry",
      "tbl.slow": "Slow (2+ clicks)",
      "tbl.yes": "Yes",
      "tbl.yesCheck": "✓ Yes",
      "tbl.yesFast": "✓ Yes (1-click Obsidian UI)",
      "tbl.buried": "Buried in Settings",
      "tbl.rightClick": "Right-click menu",
      "tbl.yesRoute": "✓ Yes ([⇄] button)",
      "tbl.noSeparate": "Separate settings",
      "tbl.no": "No",
      "tbl.yesMic": "✓ Yes (Footer + Mixer)",
      "tbl.basic": "Basic Quick Settings",
      "tbl.basicDevices": "Volume only",
      "tbl.yesSonar": "✓ Yes (Routing + Auto Sonar)",
      "tbl.yesLumi": "✓ Lumi (12 colors)",
      "tbl.closed": "Proprietary",
      "tbl.free": "Freeware",
      "tbl.open": "GPL v3 · Zero Telemetry",
      "support.eyebrow": "SUPPORT DEVELOPMENT",
      "support.title": "100% Free Forever. Supported by You.",
      "support.subtitle":
        "No paywalls, no locked features, no ads. If LumiSound improves your daily setup, voluntary tips help keep updates coming (cards/Stripe supported via Sponsors & Ko-fi).",
      "support.ghDesc":
        "One-time or monthly sponsorship directly on GitHub with zero platform fees for developers.",
      "support.ghBtn": "Sponsor on GitHub →",
      "support.kofiTitle": "Ko-fi (Card / Stripe / PayPal)",
      "support.kofiDesc":
        "Buy a coffee in seconds without creating an account. Supports cards via Stripe and PayPal.",
      "support.kofiBtn": "Support on Ko-fi →",
      "support.freeWaysTitle": "Free Ways to Help",
      "support.w1":
        "<strong>Star the repository</strong> on GitHub so more Windows 11 users discover LumiSound.",
      "support.w2":
        "<strong>Report bugs or suggest features</strong> in GitHub Issues (Spanish & English welcome).",
      "support.w3":
        "<strong>Share with friends</strong> who use EarTrumpet, SteelSeries Sonar, VoiceMeeter, or YouTube Music.",
      "support.upstreamTitle": "Open Source & Upstream",
      "support.upstreamDesc":
        "LumiSound is an independent community fork of FluentFlyout by Hugo Li (unchihugo), licensed under GNU GPL v3. Please also consider checking out and supporting the original FluentFlyout project.",
      "support.issuesBtn": "Report an Issue",
      "support.upstreamBtn": "FluentFlyout (Original)",
      "pager.prevHome": "← Back to Home",
      "pager.nextInstall": "Next: Compare & Install →",
      "pager.prevFeatures": "← Features & Compatibility",
      "pager.nextSupport": "Next: Support & Open Source →",
      "pager.prevInstall": "← Compare & Install",
      "pager.backHome": "Back to Home",
      "footer.credits":
        '<strong>LumiSound</strong> &copy; 2026 Alan Vázquez Cruz (<code>ISaicargI</code>) &middot; <a href="https://github.com/ISaicargI/LumiSound/blob/master/LICENSE" target="_blank" rel="noopener noreferrer">GNU GPL v3</a> &middot; Independent fork of <a href="https://github.com/unchihugo/FluentFlyout" target="_blank" rel="noopener noreferrer">FluentFlyout</a> by Hugo Li (<code>unchihugo</code>).',
      "footer.disclaimer":
        "Not affiliated with Microsoft, Google / YouTube Music, Spotify, Amazon, SteelSeries, or VB-Audio. All trademarks belong to their respective owners."
    },
    es: {
      "nav.home": "Inicio",
      "nav.features": "Funciones",
      "nav.install": "Instalar",
      "nav.support": "Apoyar",
      "nav.download": "Descargar",
      "hero.badge": "Windows 11 x64 · .NET 10 · GPL v3",
      "hero.title": "Tu central de audio para Windows 11, en estética Obsidian & Cyan.",
      "hero.subtitle":
        "Controla el volumen por app, cambia salidas en 1 clic, silencia tu micrófono, busca en YouTube Music / Spotify / Amazon Music y controla canales físicos o virtuales como SteelSeries Sonar y VoiceMeeter, sin telemetría.",
      "hero.ctaStore": "Descargar en Microsoft Store",
      "hero.ctaSetup": "Instalador (.exe)",
      "hero.ctaPortable": "Portable (.zip)",
      "hero.ctaStar": "★ Dar Star en GitHub",
      "hero.meta":
        "100% Gratis y Open Source · Fork independiente de FluentFlyout · Por Alan Vázquez Cruz (ISaicargI)",
      "hero.downloadsWord": "descargas",
      "home.compatLabel": "Compatible con",
      "home.chipAudio": "Realtek y Audio USB",
      "hub.fTag": "Página 01",
      "hub.fTitle": "Funciones y Compatibilidad →",
      "hub.fDesc":
        "Mezclador por app, ruteo [⇄], mute de mic, YTM/Spotify/Amazon, Sonar, VoiceMeeter y mascota Lumi.",
      "hub.iTag": "Página 02",
      "hub.iTitle": "Comparativa e Instalación →",
      "hub.iDesc":
        "Comparativa frente a Windows 11 y EarTrumpet, Setup/Portable/WinGet y verificación SHA-256.",
      "hub.sTag": "Página 03",
      "hub.sTitle": "Apoyar y Código Abierto →",
      "hub.sDesc":
        "100% gratis GPL v3 siempre. Apoyo voluntario vía GitHub Sponsors y Ko-fi (tarjeta/Stripe y PayPal).",
      "features.eyebrow": "FUNCIONES Y ECOSISTEMA",
      "features.title": "Un solo flyout en la barra en vez de cuatro apps.",
      "features.subtitle":
        "Construido en .NET 10 con APIs nativas CoreAudio/SMTC de Windows para controlar reproducción, mezclador, ruteo y micrófono al instante.",
      "f1.title": "Mezclador por App Agrupado",
      "f1.desc":
        "Controles maestro y por app agrupados por proceso sin sesiones fantasma duplicadas, reemplazando a EarTrumpet.",
      "f2.title": "Ruteo [⇄] en 1 Clic",
      "f2.desc":
        "Mueve cualquier app entre audífonos, bocinas, monitores o canales virtuales al instante con ruteo persistente de Windows.",
      "f3.title": "Control Rápido de Micrófono",
      "f3.desc":
        "Silencia tu micrófono desde el footer con indicador rojo claro, más ganancia y selector de entrada en Mezclador.",
      "f4.title": "Búsqueda YTM, Spotify y Amazon",
      "f4.desc":
        "Cambia el buscador entre YouTube Music, Spotify y Amazon Music, además de cola y salto rápido en YTM Desktop.",
      "f5.title": "Sonar, VoiceMeeter y Audio Virtual",
      "f5.desc":
        "Detecta SteelSeries Sonar automáticamente para cambiar salidas físicas y controla VoiceMeeter, VB-Cable y cualquier dispositivo WASAPI.",
      "f6.title": "Mascota Lumi y Cero Telemetría",
      "f6.desc":
        "Mascota Kitsune 100% vectorial reactiva al audio WASAPI con 12 colores y audífonos, sin rastreo ni servidores privados.",
      "compat.heading": "Compatibilidad Multimedia y de Audio",
      "compat.mediaTitle": "Reproductores y Búsqueda Compatibles",
      "compat.m1":
        "<strong>YouTube Music y YTM Desktop:</strong> Búsqueda en vivo, añadir <code>+</code> a la cola, repetición/aleatorio y cola desplegable.",
      "compat.m2":
        "<strong>Spotify y Amazon Music:</strong> Búsqueda directa desde la Central de Audio más controles SMTC completos y carátula.",
      "compat.m3":
        "<strong>Navegadores y Reproductores Multi-Sesión:</strong> Agrupación multi-video en Chrome, Edge, Brave, VLC, Apple Music y cualquier fuente SMTC.",
      "compat.audioTitle": "Ruteadores y Mezcladores Virtuales",
      "compat.a1":
        "<strong>SteelSeries Sonar:</strong> Autodetectado si está activo; agrupa Medios, Juegos, Aux y Chat y cambia su salida física directo.",
      "compat.a2":
        "<strong>VoiceMeeter y VB-Cable:</strong> Enumera entradas/salidas virtuales (VAIO, AUX, Cable) vía CoreAudio/WASAPI para volumen y ruteo <code>[⇄]</code>.",
      "compat.a3":
        "<strong>Audio Estándar de Windows:</strong> Realtek, DACs USB, audífonos Bluetooth, monitores HDMI/DisplayPort y micrófonos.",
      "install.eyebrow": "COMPARATIVA E INSTALACIÓN",
      "install.title": "Instala en segundos, verifica cada byte.",
      "install.subtitle":
        "Compara LumiSound frente a Windows 11 y EarTrumpet, e instala directo desde Microsoft Store o descarga el instalador .exe, portable .zip o WinGet.",
      "inst.storeTitle": "Microsoft Store (Recomendado)",
      "inst.storeDesc":
        "Paquete oficial firmado con instalación en 1 clic, actualizaciones automáticas y sin avisos de SmartScreen.",
      "inst.storeBtn": "Obtener en Microsoft Store",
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
      "trust.sha": "Sumas SHA256SUMS.txt →",
      "trust.workflow": "Compilación GitHub Actions →",
      "trust.privacy": "Política de Privacidad →",
      "compare.title": "LumiSound frente a las alternativas",
      "tbl.feature": "Capacidad",
      "tbl.win11": "Windows 11 nativo",
      "tbl.r1": "Mezclador agrupado por proceso",
      "tbl.r2": "Ruteo persistente por aplicación",
      "tbl.r3": "Mute rápido y ganancia de micrófono",
      "tbl.r4": "Central SMTC + búsqueda YTM / Spotify / Amazon",
      "tbl.r5": "Control Sonar, VoiceMeeter y canales virtuales",
      "tbl.r6": "Mascota vectorial reactiva al audio",
      "tbl.r7": "Licencia y Telemetría",
      "tbl.slow": "Lento (2+ clics)",
      "tbl.yes": "Sí",
      "tbl.yesCheck": "✓ Sí",
      "tbl.yesFast": "✓ Sí (UI Obsidian en 1 clic)",
      "tbl.buried": "Oculto en Configuración",
      "tbl.rightClick": "Menú clic derecho",
      "tbl.yesRoute": "✓ Sí (Botón [⇄])",
      "tbl.noSeparate": "Configuración aparte",
      "tbl.no": "No",
      "tbl.yesMic": "✓ Sí (Footer + Mezclador)",
      "tbl.basic": "Configuración rápida básica",
      "tbl.basicDevices": "Solo volumen",
      "tbl.yesSonar": "✓ Sí (Ruteo + Sonar auto)",
      "tbl.yesLumi": "✓ Lumi (12 colores)",
      "tbl.closed": "Propietario",
      "tbl.free": "Freeware",
      "tbl.open": "GPL v3 · Cero Telemetría",
      "support.eyebrow": "APOYA EL PROYECTO",
      "support.title": "100% Gratis Siempre. Impulsado por Ti.",
      "support.subtitle":
        "Sin muros de pago ni funciones bloqueadas. Si LumiSound mejora tu flujo diario, cualquier apoyo voluntario ayuda a mantenerlo (tarjeta/Stripe compatible vía Sponsors y Ko-fi).",
      "support.ghDesc":
        "Patrocinio único o mensual directo en GitHub sin comisiones de plataforma para el creador.",
      "support.ghBtn": "Patrocinar en GitHub →",
      "support.kofiTitle": "Ko-fi (Tarjeta / Stripe / PayPal)",
      "support.kofiDesc":
        "Invita un café en segundos sin crear cuenta. Compatible con tarjetas vía Stripe y PayPal.",
      "support.kofiBtn": "Apoyar en Ko-fi →",
      "support.freeWaysTitle": "Formas Gratuitas de Ayudar",
      "support.w1":
        "<strong>Dale Star al repositorio</strong> en GitHub para que más usuarios de Windows 11 lo descubran.",
      "support.w2":
        "<strong>Reporta errores o sugiere ideas</strong> en GitHub Issues (en español o inglés).",
      "support.w3":
        "<strong>Compártelo</strong> con amigos que usen EarTrumpet, SteelSeries Sonar, VoiceMeeter o YouTube Music.",
      "support.upstreamTitle": "Código Abierto y Proyecto Base",
      "support.upstreamDesc":
        "LumiSound es un fork comunitario independiente de FluentFlyout de Hugo Li (unchihugo), bajo licencia GNU GPL v3. Te invitamos también a conocer y apoyar el proyecto original FluentFlyout.",
      "support.issuesBtn": "Reportar un Error",
      "support.upstreamBtn": "FluentFlyout (Original)",
      "pager.prevHome": "← Volver al Inicio",
      "pager.nextInstall": "Siguiente: Comparativa e Instalación →",
      "pager.prevFeatures": "← Funciones y Compatibilidad",
      "pager.nextSupport": "Siguiente: Apoyar y Código Abierto →",
      "pager.prevInstall": "← Comparativa e Instalación",
      "pager.backHome": "Volver al Inicio",
      "footer.credits":
        '<strong>LumiSound</strong> &copy; 2026 Alan Vázquez Cruz (<code>ISaicargI</code>) &middot; <a href="https://github.com/ISaicargI/LumiSound/blob/master/LICENSE" target="_blank" rel="noopener noreferrer">GNU GPL v3</a> &middot; Fork independiente de <a href="https://github.com/unchihugo/FluentFlyout" target="_blank" rel="noopener noreferrer">FluentFlyout</a> por Hugo Li (<code>unchihugo</code>).',
      "footer.disclaimer":
        "No afiliado a Microsoft, Google / YouTube Music, Spotify, Amazon, SteelSeries ni VB-Audio. Todas las marcas pertenecen a sus respectivos dueños."
    }
  };

  const HTML_KEYS = new Set([
    "footer.credits",
    "compat.m1",
    "compat.m2",
    "compat.m3",
    "compat.a1",
    "compat.a2",
    "compat.a3",
    "support.w1",
    "support.w2",
    "support.w3"
  ]);

  let currentLang = "en";
  let cachedDownloads = 0;

  function renderDownloadsPill() {
    const dlPill = document.getElementById("downloads-pill");
    if (!dlPill || cachedDownloads <= 0) return;
    const word = i18n[currentLang]["hero.downloadsWord"] || "downloads";
    dlPill.textContent = `${cachedDownloads.toLocaleString()} ${word}`;
    dlPill.classList.remove("hidden");
  }

  function applyLang(lang) {
    currentLang = lang === "es" ? "es" : "en";
    document.documentElement.lang = currentLang;

    const pageKey = document.documentElement.getAttribute("data-page") || "home";
    if (PAGE_TITLES[currentLang] && PAGE_TITLES[currentLang][pageKey]) {
      document.title = PAGE_TITLES[currentLang][pageKey];
    }

    const dict = i18n[currentLang];
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (dict[key] !== undefined) {
        if (HTML_KEYS.has(key)) {
          el.innerHTML = dict[key];
        } else {
          el.textContent = dict[key];
        }
      }
    });

    renderDownloadsPill();

    const toggle = document.getElementById("lang-toggle");
    if (toggle) {
      toggle.textContent = currentLang === "en" ? "ES" : "EN";
      toggle.setAttribute(
        "aria-label",
        currentLang === "en" ? "Cambiar a Español" : "Switch to English"
      );
    }

    try {
      localStorage.setItem("lumisound_lang", currentLang);
    } catch (_) {}
  }

  function initLang() {
    let saved = null;
    try {
      saved = localStorage.getItem("lumisound_lang");
    } catch (_) {}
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

  function initMobileMenu() {
    const btn = document.getElementById("menu-toggle");
    const menu = document.getElementById("mobile-menu");
    if (!btn || !menu) return;

    btn.addEventListener("click", () => {
      const isOpen = menu.classList.toggle("open");
      btn.setAttribute("aria-expanded", isOpen ? "true" : "false");
    });

    menu.querySelectorAll("a").forEach((link) => {
      link.addEventListener("click", () => {
        menu.classList.remove("open");
        btn.setAttribute("aria-expanded", "false");
      });
    });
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
        } catch (_) {}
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

      cachedDownloads = assets.reduce(
        (sum, a) => sum + (typeof a.download_count === "number" ? a.download_count : 0),
        0
      );
      renderDownloadsPill();
    } catch (_) {
      const tagEl = document.getElementById("release-tag-text");
      if (tagEl && !tagEl.textContent) tagEl.textContent = FALLBACK_TAG;
    }
  }

  initLang();
  initMobileMenu();
  initCopyButtons();
  hydrateLatestRelease();
})();
