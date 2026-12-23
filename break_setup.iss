#define MyAppName "Break30"
#define MyAppVersion "0.3.0"
#define MyAppPublisher "Visiko Srlu"
#define MyAppURL "https://github.com/jfondrix/Break30"
#define MyAppExeName "Break30.exe"

[Setup]
AppId={{CCAD7226-4F92-443A-86AB-33BCAC7985A0}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
; Setup closes Break30 itself, see [Code].
CloseApplications=no
OutputDir=installer
OutputBaseFilename=Break30Setup-v{#MyAppVersion}
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "startup"; Description: "Start Break30 when Windows starts"; GroupDescription: "Startup:"; Flags: checkedonce

[Files]
; Fill the publish folder first, see "Build the installer" in README.md.
Source: "publish\*"; DestDir: "{app}"; Excludes: "settings.json,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
; Only for new installs, so an update keeps the user's own settings.
Source: "publish\settings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\Break30"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\Break30"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
Name: "{userstartup}\Break30"; Filename: "{app}\{#MyAppExeName}"; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch Break30"; Flags: nowait postinstall skipifsilent

[Code]
// Break30 only has a tray icon, so Windows can't close it the usual way. Left running, it would keep
// its files in use and make an update or uninstall fail.
procedure CloseBreak30;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#MyAppExeName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(1000);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseBreak30;
  Result := '';
end;

function InitializeUninstall: Boolean;
begin
  CloseBreak30;
  Result := True;
end;
