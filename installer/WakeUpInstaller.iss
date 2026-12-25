; Inno Setup Script for WakeUp – Smart Alarm By Bipin
; Build first with: .\scripts\publish.ps1
; Then compile with Inno Setup 6 (ISCC.exe): ISCC.exe .\installer\WakeUpInstaller.iss

#define MyAppName "WakeUp – Smart Alarm By Bipin"
#define MyAppShortName "WakeUp"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Bipin"
#define MyAppExeName "WakeUp.exe"
#define PublishDir "..\publish\win-x64"

[Setup]
AppId={{8F9D4A1C-6C21-4B5A-9E88-7D4F1209B101}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\WakeUpByBipin
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=output
OutputBaseFilename=WakeUp-Setup-{#MyAppVersion}-x64
SetupIconFile=..\src\WakeUp.App\Assets\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startupicon"; Description: "Start WakeUp automatically when Windows starts"; GroupDescription: "Windows Integration:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppShortName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; IconFilename: "{app}\{#MyAppExeName}"

[Registry]
; Optional Windows startup entry (matches StartupRegistryService value name)
Root: HKCU; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WakeUpSmartAlarmByBipin"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startupicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Keep %LocalAppData%\WakeUpByBipin\wakeup.db on upgrades & uninstall by default so user alarms are preserved.
Type: filesandordirs; Name: "{app}\logs"
