; The installer. release.ps1 runs this; by hand: ISCC.exe /DVersion=1.0.0 /DExe=path\MacroKit.exe /DLicenses=path\licenses.txt /DOut=folder installer.iss
; It installs for the current user only, so Windows never asks for an administrator.
; The background helper needs no file of its own: it is MacroKit.exe too, and MacroKit starts it.
; /DName=MacroKitTest makes a separate installer for tests, which leaves a real MacroKit alone.
#ifndef Name
  #define Name "MacroKit"
#endif

; what the app is started with after an update, only for tests
#ifndef StartWith
  #define StartWith ""
#endif

[Setup]
AppId={#Name}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=MacroKit contributors
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\{#Name}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
DisableProgramGroupPage=yes
DisableDirPage=no
CloseApplications=no
; the [Code] below looks at what is set now instead
UsePreviousTasks=no
LicenseFile=LICENSE
SetupIconFile=src\Assets\app.ico
WizardSmallImageFile=src\Assets\installer-logo.png
UninstallDisplayIcon={app}\MacroKit.exe
UninstallDisplayName={#Name}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir={#Out}
OutputBaseFilename={#Name}-{#Version}-Setup

[Tasks]
Name: autostart; Description: "Start with Windows"
Name: desktop; Description: "Desktop shortcut"; Flags: unchecked

[Files]
Source: "{#Exe}"; DestDir: "{app}"; DestName: "MacroKit.exe"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; DestName: "README.txt"; Flags: ignoreversion
Source: "{#Licenses}"; DestDir: "{app}"; DestName: "licenses.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\MacroKit.exe"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\MacroKit.exe"; Tasks: desktop

[Run]
Filename: "{app}\MacroKit.exe"; Description: "Start MacroKit"; Flags: nowait postinstall skipifsilent
; MacroKit started this installer to update itself, see src\Computer\Updates.cs
Filename: "{app}\MacroKit.exe"; Parameters: "{#StartWith}"; Flags: nowait; Check: IsUpdate

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  EventModifyState = 2;

var
  WasInstalled, TasksShown: Boolean;

function OpenEvent(Access: Cardinal; Inherit: BOOL; EventName: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Handle: THandle): BOOL; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL; external 'CloseHandle@kernel32.dll stdcall';

function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

{ Same as "quit" in the tray menu. The helper sees a normal quit and stops by itself. False = still running after 10 seconds. }
function QuitMacroKit: Boolean;
var
  Handle: THandle;
  Tries: Integer;
begin
  Result := True;
  if not CheckForMutexes('{#Name}.Single') then
    Exit;
  Handle := OpenEvent(EventModifyState, False, '{#Name}.Quit');
  if Handle <> 0 then
  begin
    SetEvent(Handle);
    CloseHandle(Handle);
  end;
  for Tries := 1 to 100 do
  begin
    if not CheckForMutexes('{#Name}.Single') then
    begin
      Sleep(1000);  { time for the helper to stop too }
      Exit;
    end;
    Sleep(100);
  end;
  Result := False;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not QuitMacroKit then
    Result := 'MacroKit is still running. Quit it with the tray icon, then try again.';
end;

function InitializeSetup: Boolean;
begin
  WasInstalled := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#Name}_is1');
  Result := True;
end;

{ When MacroKit was here already, the box shows what is set in MacroKit now. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and WasInstalled and not TasksShown and not RegValueExists(HKCU, RunKey, '{#Name}') then
    WizardSelectTasks('!autostart');
  if CurPageID = wpSelectTasks then
    TasksShown := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Autostart: Boolean;
begin
  if CurStep <> ssPostInstall then
    Exit;
  Autostart := WizardIsTaskSelected('autostart');
  { Nobody saw the box: keep what was set. }
  if WizardSilent and (WasInstalled or RegValueExists(HKCU, RunKey, '{#Name}')) then
    Autostart := RegValueExists(HKCU, RunKey, '{#Name}');
  if Autostart then
    RegWriteStringValue(HKCU, RunKey, '{#Name}', '"' + ExpandConstant('{app}\MacroKit.exe') + '" --hidden')
  else
    RegDeleteValue(HKCU, RunKey, '{#Name}');
end;

function InitializeUninstall: Boolean;
begin
  Result := QuitMacroKit;
  if not Result then
    SuppressibleMsgBox('MacroKit is still running. Quit it with the tray icon, then try again.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Entry, Settings: String;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;
  if RegQueryStringValue(HKCU, RunKey, '{#Name}', Entry) and (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Entry)) > 0) then
    RegDeleteValue(HKCU, RunKey, '{#Name}');
  Settings := ExpandConstant('{userappdata}\{#Name}');
  if DirExists(Settings) and (SuppressibleMsgBox('Delete your pages, icons and settings too?' + #13#10 + Settings, mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
    DelTree(Settings, True, True, True);
end;
