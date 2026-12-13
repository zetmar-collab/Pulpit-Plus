#define ProductVersion "2.1.0"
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
OutputBaseFilename=Pulpit-Plus-2.1-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
RestartApplications=no
CloseApplications=no
UsePreviousTasks=no

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"

[Tasks]
Name: "startup"; Description: "Uruchamiaj Pulpit Plus po zalogowaniu do Windows"; GroupDescription: "Autostart:"
Name: "desktopicon"; Description: "Utwórz skrót na pulpicie"; GroupDescription: "Skróty:"; Flags: unchecked

[Files]
Source: "bin\SetupPayload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Program\Instrukcja.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Pulpit Plus"; Filename: "{app}\Pulpit Plus.exe"; WorkingDir: "{app}"; Check: not WizardNoIcons
Name: "{userdesktop}\Pulpit Plus"; Filename: "{app}\Pulpit Plus.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not WizardNoIcons
Name: "{userstartup}\Pulpit Plus"; Filename: "{app}\Pulpit Plus.exe"; Parameters: "--startup"; WorkingDir: "{app}"; Tasks: startup; Check: not WizardNoIcons

[Run]
Filename: "{app}\Pulpit Plus.exe"; Description: "Uruchom Pulpit Plus"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  Shortcut: string;
begin
  if (CurStep = ssPostInstall) and not WizardNoIcons and not WizardIsTaskSelected('startup') then
  begin
    Shortcut := ExpandConstant('{userstartup}\Pulpit Plus.lnk');
    if FileExists(Shortcut) then
      RenameFile(Shortcut, ExpandConstant('{localappdata}\Pulpit Plus-disabled-') + GetDateTimeString('yyyymmddhhnnss', '', '') + '.lnk');
  end;
end;
