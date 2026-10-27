; Build: see installer\build.ps1. Pass /DAppVersion=x.y.z to override the default.
#ifndef AppVersion
  #define AppVersion "0.2.2"
#endif

[Setup]
AppId={{6F1B7A52-3C0E-4C5B-9A57-2B8D5A1E7C94}
AppName=AppKeys
AppVersion={#AppVersion}
AppPublisher=AppKeys
DefaultDirName={autopf}\AppKeys
DefaultGroupName=AppKeys
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish
OutputBaseFilename=AppKeys-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\AppKeys.exe
SetupIconFile=..\assets\AppKeys.ico
WizardStyle=modern

[Tasks]
Name: "startup"; Description: "Start AppKeys when I sign in to Windows"; GroupDescription: "Startup:"

[Files]
Source: "..\publish\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\AppKeys"; Filename: "{app}\AppKeys.exe"

[Registry]
; Same value the tray menu toggle writes, so the two stay in sync.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AppKeys"; ValueData: """{app}\AppKeys.exe"" --startup"; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\AppKeys.exe"; Description: "Start AppKeys now"; Flags: nowait postinstall skipifsilent

[Code]
function DesktopRuntimeInstalled: Boolean;
var
  Found: TFindRec;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Found) then
  begin
    Result := True;
    FindClose(Found);
  end;
end;

procedure StopApp;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM AppKeys.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  if not DesktopRuntimeInstalled then
    Result := MsgBox('AppKeys needs the .NET 10 Desktop Runtime (x64), which was not found.' + #13#10 +
      'Install it from https://dotnet.microsoft.com/download/dotnet/10.0 and run setup again.' + #13#10#13#10 +
      'Install AppKeys anyway?', mbConfirmation, MB_YESNO) = IDYES;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopApp;
  Result := '';
end;

function InitializeUninstall: Boolean;
begin
  StopApp;
  Result := True;
end;
