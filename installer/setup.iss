#define App "Termius RPC"
#define Exe "TermiusRPC.exe"

[Setup]
AppId={{3F9C2E61-7A4D-4B85-9E13-C06D5A82F7B4}
AppName={#App}
AppVersion=2.1.0
AppVerName={#App} 2.1.0
DefaultDirName={autopf}\{#App}
DisableProgramGroupPage=yes
; Per user, so no administrator prompt
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=TermiusRPC-Setup
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\{#Exe}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
en.Startup=Start with Windows
de.Startup=Mit Windows starten

[Tasks]
Name: "startup"; Description: "{cm:Startup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "..\bin\setup\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"

[Icons]
Name: "{autoprograms}\{#App}"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\{#App}"; Filename: "{app}\{#Exe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TermiusRPC"; ValueData: """{app}\{#Exe}"" --background"; Tasks: startup

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#App}}"; Flags: nowait postinstall skipifsilent

[Code]
const RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

procedure StopApp;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#Exe}', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopApp;
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var Value: String;
begin
  if Step = usUninstall then
  begin
    StopApp;
    { Only remove autostart if it points at this copy; the app can also create it. }
    if RegQueryStringValue(HKCU, RunKey, 'TermiusRPC', Value) then
      if Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, RunKey, 'TermiusRPC');
  end;
end;
