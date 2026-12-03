; CyberAxon Desk installer (Inno Setup 6). Per-user: no administrator rights, installs under %LOCALAPPDATA%\Programs.
; Build: dotnet publish -c Release (in CyberAxonDesk), then ISCC installer\CyberAxonDesk.iss

#define AppName "CyberAxon Desk"
#define AppVersion "0.9.5"
#define AppExe "CyberAxonDesk.exe"
#define Publish "..\CyberAxonDesk\bin\Release\net9.0-windows\win-x64\publish"

[Setup]
AppId={{6B3C2E41-8D0F-4C57-9A0B-5F1C2D3E4A10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} beta {#AppVersion}
AppPublisher=Max028
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=CyberAxonDesk-Setup-{#AppVersion}-beta
SetupIconFile=..\CyberAxonDesk\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Closes a running copy before updating or removing it (the app holds this mutex).
AppMutex=CyberAxonDesk.Instance.Mutex
CloseApplications=yes
LicenseFile=..\LICENSE

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
it.StartWithWindows=Avvia CyberAxon Desk con Windows (nell'area di notifica)
en.StartWithWindows=Start CyberAxon Desk with Windows (in the notification area)
it.StopRayCue=Non avviare più l'app RayCue con Windows (due app insieme si contendono il D3)
en.StopRayCue=Stop starting the RayCue app with Windows (two apps at once fight over the D3)
it.Startup=Avvio
en.Startup=Startup

[Tasks]
Name: "startup"; Description: "{cm:StartWithWindows}"; GroupDescription: "{cm:Startup}"
Name: "stopraycue"; Description: "{cm:StopRayCue}"; GroupDescription: "{cm:Startup}"; Check: RayCueStartsWithWindows
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Publish}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
; Start with Windows: the same Startup-folder shortcut the app's own switch writes. Not a Run value: Windows 11
; (build 26300) skipped Run values pointing at unsigned programs at sign-in, while this shortcut ran.
Name: "{userstartup}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--tray"; Tasks: startup

[Registry]
; The Run value of versions before 0.6.0, replaced by the shortcut above.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "{#AppName}"; ValueType: none; Flags: deletevalue uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueName: "{#AppName}"; ValueType: none; Flags: deletevalue uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "RayCue CyberAxon"; ValueType: none; \
    Tasks: stopraycue; Flags: deletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; Update from the app (Settings → Updates runs this installer with /SILENT): start the new version again by itself.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: WizardSilent

[UninstallDelete]
; Settings, key pages and previews written next to the exe.
Type: filesandordirs; Name: "{app}\CyberAxonData"
; The startup shortcut, also when the app's own switch made it rather than the installer.
Type: files; Name: "{userstartup}\{#AppName}.lnk"

[Code]
function RayCueStartsWithWindows: Boolean;
begin
  Result := RegValueExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'RayCue CyberAxon');
end;

// Started by the app's "Download and install" (/FROMAPP=1 /SILENT): the app quits right after starting Setup, so wait
// up to 10 s for it to be gone. Otherwise the AppMutex check finds it still closing and a silent Setup cancels (seen
// in the setup log: "Defaulting to Cancel for suppressed message box ... in esecuzione").
function InitializeSetup(): Boolean;
var
  i: Integer;
begin
  if ExpandConstant('{param:FROMAPP|0}') = '1' then
    for i := 1 to 100 do
    begin
      if not CheckForMutexes('CyberAxonDesk.Instance.Mutex') then Break;
      Sleep(100);
    end;
  Result := True;
end;
