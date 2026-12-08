# Publicar LumiSound en WinGet (`microsoft/winget-pkgs`)

Estos manifiestos siguen el esquema oficial **WinGet 1.6.0** para el instalador Inno Setup `v1.1.1-lumisound`.

## 1. Validar localmente antes de abrir PR

```powershell
winget validate --manifest "C:\Proyectos\LumiSound\packaging\winget\ISaicargI.LumiSound\1.1.1"
```

*(Opcional) Probar instalación local desde manifiesto:*
```powershell
winget settings --enable LocalManifestFiles
winget install --manifest "C:\Proyectos\LumiSound\packaging\winget\ISaicargI.LumiSound\1.1.1"
```

## 2. Subir PR a `microsoft/winget-pkgs`

1. Haz **Fork** de `https://github.com/microsoft/winget-pkgs`.
2. Clona tu fork o crea una rama nueva (`lumisound-1.1.1`).
3. Copia la carpeta completa `ISaicargI.LumiSound\1.1.1\` en:
   `manifests/i/ISaicargI/LumiSound/1.1.1/`
4. Haz commit y push, y abre el Pull Request en `microsoft/winget-pkgs`.
   - El bot de Microsoft validará el instalador en sandbox automáticamente (puede tomar entre 15 minutos y algunas horas).

## 3. Actualizaciones futuras (con `wingetcreate`)

Una vez aceptado el primer PR, cada nuevo release se actualiza en un solo comando:

```powershell
winget install Microsoft.WingetCreate
wingetcreate update ISaicargI.LumiSound --version 1.2.0 --urls "https://github.com/ISaicargI/LumiSound/releases/download/v1.2.0-lumisound/LumiSound-v1.2.0-lumisound-win-x64-Setup.exe" --submit
```
