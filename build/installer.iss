; PB35: the per-user installer, after claude-tray's. Built by build\build-installer.cmd, which
; publishes first. Every relative path is resolved against this file's folder (build\).
; Output: artifacts\installer\Revelei-Setup-<version>.exe

#define MyAppName "Revelei"
#define MyAppPublisher "Alexandre Oliveira"
#define MyAppExeName "Revelei.exe"
#define MyPublishDir "..\artifacts\publish"
; Read from the published exe, whose version comes from Directory.Build.props: one place to bump.
#define MyAppVersion GetStringFileInfo(MyPublishDir + "\" + MyAppExeName, PRODUCT_VERSION)

[Setup]
AppId={{08E0D5A3-3E55-4B47-9528-FD1AA1E43DD0}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
; Per user, no administrator: models download into the user's own folder anyway.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Revelei
DisableProgramGroupPage=yes
DefaultGroupName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
; The app's own icon on the setup wizard and its .exe (src/Revelei.App/Revelei.ico).
SetupIconFile=..\src\Revelei.App\Revelei.ico
OutputDir=..\artifacts\installer
OutputBaseFilename=Revelei-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; x64 only, as the build is (Directory.Build.props), on Windows 10 1903 (19H1) or later: Windows ML
; (PB43), which every operation runs through, activates its WinRT types reg-free, which 1809 lacks.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.18362
CloseApplications=yes
RestartApplications=no
; PB118: the "on PATH" task changes the user's Path, which open shells learn from this broadcast.
ChangesEnvironment=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.AddToPath=Add revelei-cli to PATH, so scripts can run it from any terminal
brazilianportuguese.AddToPath=Adicionar o revelei-cli ao PATH, para scripts o usarem em qualquer terminal
english.CommandLine=Command line:
brazilianportuguese.CommandLine=Linha de comando:

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
; PB118: opt-in, since it changes every shell the user opens; the uninstaller takes it off again.
Name: "addtopath"; Description: "{cm:AddToPath}"; GroupDescription: "{cm:CommandLine}"; Flags: unchecked

[Files]
; The single-file exe and the natives ONNX Runtime, DirectML, WPF and SkiaSharp load from beside
; it (the PB5 spike ran DirectML this way). The licenses folder is collect-notices.ps1's, and
; the models folder (PB51) is stage-models.ps1's FP16 set, which the app reads before its own.
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; \
    Excludes: "*.pdb,DirectML.Debug.dll,*.lib,*.xml"

[InstallDelete]
; Up to 0.3.0 the app was PhotoBoost. The AppId is unchanged, so an upgrade lands in the old
; folder and Start menu group; the old exe and shortcuts would otherwise stay behind, pointing nowhere.
Type: files; Name: "{app}\PhotoBoost.exe"
Type: files; Name: "{group}\PhotoBoost.lnk"
Type: files; Name: "{group}\Uninstall PhotoBoost.lnk"
Type: files; Name: "{group}\Desinstalar PhotoBoost.lnk"
Type: files; Name: "{autodesktop}\PhotoBoost.lnk"

[UninstallDelete]
; PB58: an upgrade from 0.1.0 keeps the GFPGAN, RMBG and ViTMatte it bundled, which this
; installer no longer lists, so uninstalling removes the whole bundled folder rather than leaving them.
Type: filesandordirs; Name: "{app}\models"

[Registry]
; PB118: the install folder, where revelei-cli.exe stands beside Revelei.exe, appended to the user's
; Path once; NeedsAddPath keeps an upgrade from adding it a second time.
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; Tasks: addtopath; Check: NeedsAddPath(ExpandConstant('{app}'))

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
// PB118: whether the user's Path already lists the folder, compared whole and without case.
function NeedsAddPath(Folder: string): Boolean;
var
  Path: string;
begin
  if not RegQueryStringValue(HKCU, 'Environment', 'Path', Path) then
  begin
    Result := True;
    exit;
  end;
  Result := Pos(';' + Uppercase(Folder) + ';', ';' + Uppercase(Path) + ';') = 0;
end;

// PB118: the uninstaller takes the folder back off the user's Path, leaving every other entry.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Path, Folder: string;
  At: Integer;
begin
  if CurUninstallStep <> usPostUninstall then
    exit;
  if not RegQueryStringValue(HKCU, 'Environment', 'Path', Path) then
    exit;
  Folder := ExpandConstant('{app}');
  At := Pos(';' + Uppercase(Folder) + ';', ';' + Uppercase(Path) + ';');
  if At = 0 then
    exit;
  // At is 1-based in ';' + Path + ';', so the entry starts at At in Path and its ';' precedes it.
  if At = 1 then
    Delete(Path, 1, Length(Folder) + 1)
  else
    Delete(Path, At - 1, Length(Folder) + 1);
  RegWriteExpandStringValue(HKCU, 'Environment', 'Path', Path);
end;
