; Inno Setup script for FolderVault.
; Built automatically by .github/workflows/release.yml. To build locally:
;   dotnet publish src/FolderVault -c Release -r win-x64 --self-contained -o publish/app
;   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=1.0.0 installer\FolderVault.iss

#define AppName "FolderVault"
#define AppExe "FolderVault.exe"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\app"
#endif

[Setup]
; Never change AppId: Windows uses it to recognise upgrades.
AppId={{85979048-8407-40C8-B841-79DA671EEB64}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=FolderVault
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
; Per-user install: no admin prompt, and the right-click entries go in HKCU.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
ChangesAssociations=yes
CloseApplications=yes
OutputDir=..\dist
OutputBaseFilename=FolderVault-Setup-{#AppVersion}
SetupIconFile=..\src\FolderVault\Assets\FolderVault.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Right-click a folder -> "Encrypt with FolderVault"
Root: HKA; Subkey: "Software\Classes\Directory\shell\FolderVault.Encrypt"; ValueType: string; ValueName: ""; ValueData: "Encrypt with FolderVault"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Directory\shell\FolderVault.Encrypt"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\Directory\shell\FolderVault.Encrypt\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" encrypt ""%1"""

; .fvault files: icon, double-click and right-click -> "Decrypt with FolderVault"
Root: HKA; Subkey: "Software\Classes\.fvault"; ValueType: string; ValueName: ""; ValueData: "FolderVault.Encrypted"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKA; Subkey: "Software\Classes\FolderVault.Encrypted"; ValueType: string; ValueName: ""; ValueData: "FolderVault encrypted folder"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\FolderVault.Encrypted\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\FolderVault.Encrypted\shell\open"; ValueType: string; ValueName: ""; ValueData: "Decrypt with FolderVault"
Root: HKA; Subkey: "Software\Classes\FolderVault.Encrypted\shell\open"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\FolderVault.Encrypted\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" decrypt ""%1"""

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
