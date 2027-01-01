; Inno Setup script for Muted.
; Built from the self-contained publish output at artifacts\Muted-win-x64,
; produced by scripts\publish.ps1 -SelfContained. Run scripts\build-installer.ps1
; to publish and compile in one step.

#define MyAppName "Muted"
#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif
#define MyAppPublisher "Mehdi Oulad Khlie"
#define MyAppURL "https://github.com/yyyutakaaa/Muted"
#define MyAppExeName "Muted.exe"
#ifndef MyPublishDir
  #define MyPublishDir "..\artifacts\Muted-win-x64"
#endif
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
AppId={{B3B7E6C1-6E6A-4C6B-9C1E-7B6E7E9A0F3D}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Windows keeps the icon of a program it has shown before, so after an update Muted.exe can
; still have its old one. The shortcuts and the list of apps use icon.ico instead, and
; ChangesAssociations tells Windows to draw its icons again.
UninstallDisplayIcon={app}\icon.ico
ChangesAssociations=yes
OutputBaseFilename=Muted-Setup-{#MyAppVersion}
OutputDir=..\artifacts
SetupIconFile=..\icon.ico
WizardSmallImageFile=logo.bmp
WizardImageFile=side.bmp
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
; The start-with-Windows box reflects what the user picks now, not what an earlier
; install remembered: the switch in the app may have changed since.
UsePreviousTasks=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "startupicon"; Description: "Start {#MyAppName} when Windows starts (you can change this later in Settings)"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; Models of earlier versions that nothing reads any more. The Whisper and CAM++ files an
; older installer brought stay: Muted uses them and does not have to download them.
[InstallDelete]
Type: files; Name: "{app}\models\deepfilternet3.onnx"
Type: files; Name: "{app}\models\deepfilternet3.onnx.sha256"
Type: files; Name: "{app}\models\dpdfnet8_48khz_hr.onnx"
Type: files; Name: "{app}\models\dpdfnet8_48khz_hr.onnx.sha256"
Type: files; Name: "{app}\licenses\DeepFilterNet.txt"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\icon.ico"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\icon.ico"; Tasks: desktopicon
; An update does not ask about the desktop, so a shortcut that is there gets the icon too.
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\icon.ico"; Check: HasDesktopShortcut

; Starting with Windows is one switch: the Run value the app's own setting reads and
; writes. A silent update never touches it, so it cannot undo a choice made in the app.
[Registry]
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Tasks: startupicon; Check: InteractiveSetup

; The update installers and models the app downloaded for itself.
[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\{#MyAppName}\Updates"
Type: filesandordirs; Name: "{localappdata}\{#MyAppName}\Models"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent unchecked
Filename: "{app}\{#MyAppExeName}"; Parameters: "--minimized"; Flags: nowait; Check: RestartMuted

[Code]
const
  MutedMutex = 'Local\Muted.Desktop.Singleton';

function RestartMuted: Boolean;
begin
  Result := ExpandConstant('{param:RESTARTMUTED|0}') = '1';
end;

function HasDesktopShortcut: Boolean;
begin
  Result := FileExists(ExpandConstant('{autodesktop}\{#MyAppName}.lnk'));
end;

function InteractiveSetup: Boolean;
begin
  Result := not WizardSilent;
end;

{ Earlier installers started Muted with a shortcut in the Startup folder, which the
  switch in the app knew nothing about. Turn it into the Run value the app uses. }
procedure MoveStartupShortcut;
var
  Shortcut: String;
begin
  Shortcut := ExpandConstant('{userstartup}\{#MyAppName}.lnk');
  if FileExists(Shortcut) then
  begin
    RegWriteStringValue(HKEY_CURRENT_USER, '{#RunKey}', '{#MyAppName}',
      '"' + ExpandConstant('{app}\{#MyAppExeName}') + '" --minimized');
    DeleteFile(Shortcut);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    MoveStartupShortcut;
end;

{ Muted lives in the tray, so it is usually still running when somebody uninstalls it. }
function InitializeUninstall: Boolean;
var
  ResultCode: Integer;
  Attempts: Integer;
begin
  Result := True;
  if not CheckForMutexes(MutedMutex) then
    exit;

  if not UninstallSilent then
  begin
    if MsgBox('Muted is still running. Close it and go on with the uninstall?',
      mbConfirmation, MB_OKCANCEL) <> IDOK then
    begin
      Result := False;
      exit;
    end;
  end;

  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#MyAppExeName} /F', '', SW_HIDE,
    ewWaitUntilTerminated, ResultCode);
  Attempts := 0;
  while CheckForMutexes(MutedMutex) and (Attempts < 20) do
  begin
    Sleep(250);
    Attempts := Attempts + 1;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, '{#RunKey}', '{#MyAppName}');
    DeleteFile(ExpandConstant('{userstartup}\{#MyAppName}.lnk'));
  end;

  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
  begin
    DataDir := ExpandConstant('{localappdata}\{#MyAppName}');
    if DirExists(DataDir) then
    begin
      if MsgBox('Also remove your Muted settings, profiles and logs?' + #13#10 + #13#10 +
        'Choose No to keep them for a later install.',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
