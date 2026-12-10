#ifndef MyAppVersion
  #define MyAppVersion "1.1.2"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\LumiSound"
#endif
#ifndef OutputDir
  #define OutputDir ".."
#endif
#ifndef OutputBaseFilename
  #define OutputBaseFilename "LumiSound-Setup"
#endif

[Setup]
AppId={{9A6B4F3E-4D12-4C8B-9E71-5D2F8B3C1A10}
AppName=LumiSound
AppVersion={#MyAppVersion}
AppVerName=LumiSound {#MyAppVersion}
AppPublisher=Alan Vázquez Cruz (ISaicargI)
AppPublisherURL=https://github.com/ISaicargI/LumiSound
AppSupportURL=https://github.com/ISaicargI/LumiSound/issues
AppUpdatesURL=https://github.com/ISaicargI/LumiSound/releases
DefaultDirName={localappdata}\LumiSound
DefaultGroupName=LumiSound
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseFilename}
SetupIconFile=..\FluentFlyoutWPF\Resources\FluentFlyout2.ico
UninstallDisplayIcon={app}\LumiSound.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
CloseApplications=yes
ChangesAssociations=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.AutoStartTask=Abrir LumiSound al iniciar el equipo
spanish.StartupGroup=Opciones de inicio:
english.AutoStartTask=Open LumiSound when Windows starts
english.StartupGroup=Startup options:

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "{cm:StartupGroup}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\LumiSound"; Filename: "{app}\LumiSound.exe"; WorkingDir: "{app}"; IconFilename: "{app}\LumiSound.exe"; IconIndex: 0
Name: "{autodesktop}\LumiSound"; Filename: "{app}\LumiSound.exe"; WorkingDir: "{app}"; IconFilename: "{app}\LumiSound.exe"; IconIndex: 0; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "LumiSound"; ValueData: """{app}\LumiSound.exe"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\LumiSound.exe"; Description: "{cm:LaunchProgram,LumiSound}"; Flags: nowait postinstall skipifsilent
