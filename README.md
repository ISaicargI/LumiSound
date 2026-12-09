
<p align="center">
  <img src="docs/lumisound-banner.png" alt="LumiSound Banner" width="760" />
</p>

<h1 align="center">LumiSound</h1>

<p align="center">
  <strong>All-in-One Windows 11 Audio Hub, Per-App Mixer &amp; Media Flyout</strong><br />
  <sub>Obsidian + Cyan taskbar control center &middot; Built by <strong>Alan V&aacute;zquez Cruz (<code>ISaicargI</code>)</strong> &middot; Independent GPL v3 fork of <a href="https://github.com/unchihugo/FluentFlyout">FluentFlyout</a></sub>
</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9N47FVS5KG0S"><img src="https://img.shields.io/badge/Microsoft%20Store-Available-0078D4?style=flat-square&logo=microsoft&logoColor=white" alt="Get it from Microsoft Store" /></a>
  <a href="https://github.com/ISaicargI/LumiSound/releases/latest"><img src="https://img.shields.io/github/v/release/ISaicargI/LumiSound?style=flat-square&color=22d3ee&label=Release" alt="Latest Release" /></a>
  <a href="https://github.com/ISaicargI/LumiSound/releases"><img src="https://img.shields.io/github/downloads/ISaicargI/LumiSound/total?style=flat-square&color=0891b2&label=Downloads" alt="Downloads" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL%20v3-blue?style=flat-square" alt="License GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows%2011-x64%20%7C%20.NET%2010-161618?style=flat-square&logo=windows11&logoColor=22d3ee" alt="Windows 11 x64 .NET 10" />
  <a href="https://github.com/sponsors/ISaicargI"><img src="https://img.shields.io/badge/Sponsor-GitHub%20Sponsors-ea4aaa?style=flat-square&logo=githubsponsors" alt="GitHub Sponsors" /></a>
  <a href="https://ko-fi.com/saicarg"><img src="https://img.shields.io/badge/Ko--fi-Support-ff5e5b?style=flat-square&logo=kofi&logoColor=white" alt="Ko-fi" /></a>
</p>

<p align="center">
  <strong>English</strong> &middot; <a href="README.es.md">Espa&ntilde;ol</a> &middot; <a href="https://isaicargi.github.io/LumiSound/">Website</a> &middot; <a href="https://apps.microsoft.com/detail/9N47FVS5KG0S">Microsoft Store</a> &middot; <a href="https://github.com/ISaicargI/LumiSound/releases/latest">GitHub Releases</a>
</p>

---

## See It in Action

https://github.com/user-attachments/assets/083114a9-7fe3-43d0-a3f4-d43afb7cdde2

Watch **LumiSound** in action on the [official website](https://isaicargi.github.io/LumiSound/#demo) or open [`docs/demo/lumisound.mov`](docs/demo/lumisound.mov) directly:

- Open the **Obsidian + Cyan Audio Hub** directly from the Windows 11 taskbar
- Route any app across audio outputs in 1 click with `[⇄]` and adjust per-app sliders in **Mixer**
- Mute the microphone from the footer, queue tracks in **YouTube Music Desktop**, and watch **Lumi** react to live audio

---

## Why LumiSound?

**LumiSound** takes the open-source foundation of [FluentFlyout](https://github.com/unchihugo/FluentFlyout) and expands it into a unified **Obsidian (`#161618`) + Cyan (`#22D3EE`) Audio Hub** right on your Windows 11 taskbar&mdash;replacing multiple separate utilities with one fast, zero-telemetry `.NET 10` app.

| Feature | Windows 11 Default | EarTrumpet | **LumiSound** |
|---|:---:|:---:|:---:|
| Per-app volume mixer on taskbar | Slow (2+ clicks) | Yes | **Yes (grouped by process)** |
| 1-click `[⇄]` per-app output routing | Settings buried | Right-click | **Yes (`IPolicyConfig` / persistent)** |
| Quick mic mute &amp; capture device switcher | Separate settings | No | **Yes (footer + mixer gain)** |
| Multi-source SMTC media hub &amp; search | Basic Quick Settings | No | **Yes (YTM / Spotify / Amazon)** |
| Live YouTube Music Desktop queue | No | No | **Yes (`+` add / jump / remove)** |
| Auto SteelSeries Sonar physical switching | No | No | **Yes (only if Sonar is active)** |
| Audio-reactive taskbar mascot (**Lumi**) | No | No | **Yes (12 colors, vector WASAPI)** |
| 100% Free, Open Source &amp; Zero Telemetry | Closed | Free | **GPL v3 &middot; Zero Telemetry** |

---

## Key Features

- **Unified Audio Hub (`Media | Mixer`):** Clean flyout anchored to the taskbar widget in Obsidian (`#161618`) &amp; Cyan (`#22D3EE`), with live search, card pinning, and quick `[↗]` focus-window action.
- **Built-in Per-App Mixer (EarTrumpet replacement):**
  - Master and per-application volume sliders grouped cleanly by process (no duplicate phantom sessions).
  - **`[⇄]` button** on each app to move it to another audio device or channel using Windows persistent per-app routing.
  - 1-click default output device switching (`Predeterminado` / `Default`).
- **Quick Microphone Control (`DataFlow.Capture`):** Instant footer mic mute button with red muted indicator, plus capture gain slider and input device selector inside the Mixer tab.
- **YouTube Music Desktop Search &amp; Queue:** Live search across YTM / Spotify / Amazon, `+` button to queue tracks immediately, and an expandable queue drawer to skip or remove songs.
- **Automatic SteelSeries Sonar Integration (Optional):** When SteelSeries GG/Sonar is running, LumiSound groups channels (`MEDIA`, `GAMING`, `AUX`, `CHAT`) and lets you switch their physical output (`Headphones`, monitor, speakers) directly. On PCs without Sonar, no extra controls are shown.
- **Lumi (Original Chibi Kitsune Mascot):** 100% vector anime fox mascot reactive to live WASAPI audio, featuring 12 selectable colors and toggleable headphones.
- **Zero Telemetry:** Never contacts private servers or collects analytics. See [PRIVACY-POLICY.md](PRIVACY-POLICY.md).

---

## Download &amp; Installation

Install directly from the **[Microsoft Store](https://apps.microsoft.com/detail/9N47FVS5KG0S)** or get the standalone binaries from **[GitHub Releases](https://github.com/ISaicargI/LumiSound/releases/latest)**:

### Option 1: Microsoft Store *(Recommended)*
1. Open **[LumiSound on Microsoft Store](https://apps.microsoft.com/detail/9N47FVS5KG0S)**.
2. Click **Get / Install** for 1-click installation, automatic updates, and zero SmartScreen warnings.

### Option 2: Windows Installer (`.exe`)
1. Download **[`LumiSound-v1.1.1-lumisound-win-x64-Setup.exe`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-Setup.exe)**.
2. Run the installer (user-scope, no admin required; optional desktop shortcut and Windows autostart).

### Option 3: Portable (`.zip`)
1. Download **[`LumiSound-v1.1.1-lumisound-win-x64-portable.zip`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/LumiSound-v1.1.1-lumisound-win-x64-portable.zip)**.
2. Extract the `LumiSound` folder anywhere you like.
3. Run `LumiSound.exe` inside that folder.

### Option 4: WinGet *(Manifests ready in `packaging/winget/`)*
Once the PR to `microsoft/winget-pkgs` is merged, you will be able to install via:
```powershell
winget install ISaicargI.LumiSound
```

### Verify Checksums (`v1.1.1-lumisound`)
Compare against [`SHA256SUMS.txt`](https://github.com/ISaicargI/LumiSound/releases/download/v1.1.1-lumisound/SHA256SUMS.txt) in PowerShell:
```powershell
Get-FileHash .\LumiSound-v1.1.1-lumisound-win-x64-Setup.exe -Algorithm SHA256
# Expected: 97ECDAF3C4BA09CD4ED550DBD5587C986C42496A0D2F4BA157827B89D5B784ED
```
- Portable ZIP SHA-256: `25D640CF53983FF2A8A8FD2ADD9D6E0B3CBDEE52D94D7C00AC9EE468F67A8552`

> **Note on Windows SmartScreen:** Because LumiSound is an independent open-source project without a paid commercial EV code-signing certificate, Windows may show an initial *"Windows protected your PC"* prompt (*More info &rarr; Run anyway*). Every official binary is built publicly and reproducibly by **GitHub Actions** ([`.github/workflows/release.yml`](.github/workflows/release.yml)) with published SHA-256 checksums.

---

## Build from Source

Requirements: **Windows 11 (x64)** and **.NET 10 SDK**.

```powershell
git clone https://github.com/ISaicargI/LumiSound.git
cd LumiSound
dotnet build ".\FluentFlyoutWPF\FluentFlyout.csproj" -c Release -p:Platform=x64
```

---

## Support the Project

**LumiSound is 100% free, open source (GPL v3), with zero paywalled features.**  
If LumiSound saves you time or improves your setup, voluntary support is always appreciated (card/Stripe checkout supported via Sponsors &amp; Ko-fi):

- **GitHub Sponsors:** [github.com/sponsors/ISaicargI](https://github.com/sponsors/ISaicargI)
- **Ko-fi:** [ko-fi.com/saicarg](https://ko-fi.com/saicarg)
<!-- Optional direct Stripe Payment Link: uncomment and paste your https://buy.stripe.com/... URL below
- **Stripe (Direct Card):** [Support via Stripe](https://buy.stripe.com/YOUR_PAYMENT_LINK)
-->

> Donations directly support maintenance and development of this fork by **Alan V&aacute;zquez Cruz (`ISaicargI`)**. Please also consider checking out and supporting the upstream **[FluentFlyout](https://github.com/unchihugo/FluentFlyout)** project by Hugo Li (`unchihugo`).

---

## License &amp; Credits

- **License:** [GNU General Public License v3.0 (`GPL-3.0-or-later`)](LICENSE)
- **Upstream Project:** [FluentFlyout](https://github.com/unchihugo/FluentFlyout) &mdash; Copyright (C) 2024&ndash;2026 Hugo Li and FluentFlyout contributors.
- **LumiSound Fork:** Copyright (C) 2026 Alan V&aacute;zquez Cruz (`ISaicargI`).

### Third-Party Trademarks Notice
LumiSound is an independent open-source project. It is not affiliated with, sponsored by, or endorsed by the official FluentFlyout project, Microsoft, Google / YouTube Music, Spotify, Amazon, or SteelSeries. All trademarks belong to their respective owners and are referenced solely for compatibility.
