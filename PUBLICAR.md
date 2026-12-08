# Guía Rápida para Publicar **LumiSound** en GitHub

Todo el código, licencia GPL v3, arte Kitsune original, política de privacidad y workflow automático ya están listos. Solo sigue estos 5 pasos:

## 1. Verifica tus enlaces en `AppBranding.cs`
Abre `FluentFlyoutWPF\Classes\AppBranding.cs` y confirma tus enlaces reales:
- `RepoUrl`: `https://github.com/ISaicargI/LumiSound`
- `GitHubSponsorsUrl`: `https://github.com/sponsors/ISaicargI`
- `KofiUrl`: `https://ko-fi.com/isaicargi`
*(Si cambias alguno de donaciones, actualiza también `HomePage.xaml`, `AboutPage.xaml`, `.github/FUNDING.yml` y `README.md`.)*

## 2. Crea el repositorio público en GitHub
1. Entra a https://github.com/new con tu cuenta **ISaicargI**.
2. Nombre del repositorio: **`LumiSound`** (Público, sin marcar README ni License porque ya existen en local).

## 3. Cambia el remoto `origin` a tu repositorio y haz commit
En PowerShell dentro de `C:\Proyectos\LumiSound`:
```powershell
git remote rename origin upstream
git remote add origin https://github.com/ISaicargI/LumiSound.git
git status
git add .
git commit -m "Release LumiSound v1.0.0: Audio Hub, Mixer routing, Mic control, YTM queue & Lumi mascot"
git push -u origin master
```

## 4. Publica tu primera versión (`v1.0.0`) con compilación verificable
```powershell
git tag v1.0.0
git push origin v1.0.0
```
GitHub Actions ejecutará `.github/workflows/release.yml` automáticamente y publicará en **Releases**:
- `LumiSound-v1.0.0-win-x64-portable.zip`
- `SHA256SUMS.txt`

## 5. Activa donaciones transparentes
- En GitHub: **Settings → General → Features → Sponsorships** (usa `.github/FUNDING.yml` automáticamente).
- En Ko-fi: https://ko-fi.com/isaicargi con una descripción clara de que **LumiSound** es un fork gratuito y de código abierto bajo GPL v3.
