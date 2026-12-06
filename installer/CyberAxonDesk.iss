; CyberAxon Desk installer (Inno Setup 6). Per-user: no administrator rights, installs under %LOCALAPPDATA%\Programs.
; Build: dotnet publish -c Release (in CyberAxonDesk), then ISCC installer\CyberAxonDesk.iss

#define AppName "CyberAxon Desk"
#define AppVersion "1.0.0"
#define AppExe "CyberAxonDesk.exe"
#define Publish "..\CyberAxonDesk\bin\Release\net9.0-windows\win-x64\publish"

[Setup]
AppId={{6B3C2E41-8D0F-4C57-9A0B-5F1C2D3E4A10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Max028
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-user: always the same folder, so an existing copy is simply updated in place, without asking.
DisableDirPage=yes
DirExistsWarning=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=CyberAxonDesk-Setup-{#AppVersion}
SetupIconFile=..\CyberAxonDesk\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
; The name in Settings → Apps and Programs and Features; the version has its own column there.
UninstallDisplayName={#AppName}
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
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Publish}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
; Uninstall from the Start menu too, besides Settings → Apps and Control Panel → Programs and Features.
Name: "{autoprograms}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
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

const
  AppMutexName = 'CyberAxonDesk.Instance.Mutex';
  EVENT_MODIFY_STATE = $0002;

function OpenEvent(dwDesiredAccess: DWORD; bInheritHandle: BOOL; lpName: string): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(hEvent: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(hObject: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

function AppGoneWithin(Tenths: Integer): Boolean;
var
  i: Integer;
begin
  for i := 1 to Tenths do
  begin
    if not CheckForMutexes(AppMutexName) then Break;
    Sleep(100);
  end;
  Result := not CheckForMutexes(AppMutexName);
end;

// A running copy is closed here, before the AppMutex check, so nobody has to quit it by hand.
// Started by the app's "Download and install" (/FROMAPP=1 /SILENT) it is already quitting: wait up to 10 s, or the
// AppMutex check finds it still closing and a silent Setup cancels (seen in the setup log: "Defaulting to Cancel for
// suppressed message box ... in esecuzione"). Otherwise ask it to quit through its Quit event (1.0.0 and later), as
// tray → Exit would; older versions, or one that does not answer within 10 s, are ended. Nothing is sent to the D3 on
// exit either way, so its screen stays as it is.
procedure CloseRunningApp(FromApp: Boolean);
var
  Event: THandle;
  Code: Integer;
begin
  if not CheckForMutexes(AppMutexName) then Exit;
  if FromApp and AppGoneWithin(100) then Exit;
  Event := OpenEvent(EVENT_MODIFY_STATE, False, 'CyberAxonDesk.Instance.Quit');
  if Event <> 0 then
  begin
    SetEvent(Event);
    CloseHandle(Event);
    if AppGoneWithin(100) then Exit;
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, Code);
  AppGoneWithin(50);
end;

function InitializeSetup(): Boolean;
begin
  CloseRunningApp(ExpandConstant('{param:FROMAPP|0}') = '1');
  Result := True;
end;

function InitializeUninstall(): Boolean;
begin
  CloseRunningApp(False);
  Result := True;
end;
