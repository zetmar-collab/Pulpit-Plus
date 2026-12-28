; Release.ps1 przekazuje wersję z PulpitPlus.csproj; bez tego budowanie się zatrzyma.
#ifndef ProductVersion
  #error Uzyj Release.ps1 albo podaj /DProductVersion=x.y.z
#endif
[Setup]
AppId={{648C4E4F-BD63-41FE-85E2-B31DC2BD48D4}
AppName=Pulpit Plus
AppVersion={#ProductVersion}
VersionInfoVersion={#ProductVersion}.0
AppMutex=PulpitPlusMain
DefaultDirName={localappdata}\Programs\Pulpit Plus
DefaultGroupName=Pulpit Plus
AllowNoIcons=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=logo.ico
UninstallDisplayIcon={app}\Pulpit Plus.exe
OutputDir=.
OutputBaseFilename=Pulpit-Plus-{#ProductVersion}-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
RestartApplications=no
CloseApplications=no
UsePreviousTasks=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"

[Tasks]
Name: "startup"; Description: "Uruchamiaj Pulpit Plus po zalogowaniu do Windows"; GroupDescription: "Autostart:"
Name: "desktopicon"; Description: "Utwórz skrót na pulpicie"; GroupDescription: "Skróty:"; Flags: unchecked

[Files]
Source: "bin\SetupPayload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Program\Instrukcja.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Pulpit Plus"; Filename: "{app}\Pulpit Plus.exe"; WorkingDir: "{app}"; Check: not WizardNoIcons
Name: "{userdesktop}\Pulpit Plus"; Filename: "{app}\Pulpit Plus.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not WizardNoIcons

[Run]
Filename: "{app}\Pulpit Plus.exe"; Description: "Uruchom Pulpit Plus"; Flags: nowait postinstall skipifsilent

[Code]
var KeepStartup: Boolean;
function OwnStartup: Boolean;
var
  Shell, Link: Variant;
  Shortcut: string;
begin
  Result := False;
  Shortcut := ExpandConstant('{userstartup}\Pulpit Plus.lnk');
  if not FileExists(Shortcut) then exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Link := Shell.CreateShortcut(Shortcut);
    Result := (CompareText(Link.TargetPath, ExpandConstant('{app}\Pulpit Plus.exe')) = 0)
      and (Link.Arguments = '--startup');
  except
    Result := False;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if not WizardSilent and (CurPageID = wpSelectTasks) and FileExists(ExpandConstant('{app}\Pulpit Plus.exe')) then
  begin
    if OwnStartup then WizardSelectTasks('startup')
    else WizardSelectTasks('!startup');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Shortcut: string;
begin
  if CurStep = ssInstall then KeepStartup := FileExists(ExpandConstant('{app}\Pulpit Plus.exe'));
  if (CurStep <> ssPostInstall) or WizardNoIcons then exit;
  if WizardSilent and KeepStartup then exit;
  Shortcut := ExpandConstant('{userstartup}\Pulpit Plus.lnk');
  if WizardIsTaskSelected('startup') then
  begin
    if not FileExists(Shortcut) then
      CreateShellLink(Shortcut, 'Pulpit Plus', ExpandConstant('{app}\Pulpit Plus.exe'), '--startup', ExpandConstant('{app}'), '', 0, SW_SHOWNORMAL);
  end
  else if OwnStartup then
    if not RenameFile(Shortcut, ExpandConstant('{localappdata}\Pulpit Plus-disabled-') + GetDateTimeString('yyyymmddhhnnss', '', '') + '.lnk') then
      SuppressibleMsgBox('Nie udało się wyłączyć autostartu. Sprawdź Opcje programu.',mbError,MB_OK,IDOK);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if (Step = usUninstall) and OwnStartup then
    RenameFile(ExpandConstant('{userstartup}\Pulpit Plus.lnk'), ExpandConstant('{localappdata}\Pulpit Plus-disabled-') + GetDateTimeString('yyyymmddhhnnss', '', '') + '.lnk');
end;
