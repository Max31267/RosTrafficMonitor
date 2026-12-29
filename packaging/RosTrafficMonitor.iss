#define Product "РосТрафикНадзор"
#define Exe "RosTrafficMonitor.exe"
#define Payload "..\out\" + Version + "\RosTrafficMonitor"

[Setup]
AppId=Max31267.RosTrafficMonitor
AppName={#Product}
AppVersion={#Version}
AppPublisher=Max31267
AppPublisherURL=https://github.com/Max31267/RosTrafficMonitor
VersionInfoVersion={#Version}.0
DefaultDirName={localappdata}\Programs\RosTrafficMonitor
DefaultGroupName={#Product}
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.19041
WizardStyle=modern dynamic
SetupIconFile=..\assets\branding\logo.ico
UninstallDisplayIcon={app}\{#Exe}
OutputDir=..\out\{#Version}
OutputBaseFilename=RosTrafficMonitor-Setup
Compression=lzma2/normal
SolidCompression=yes
CloseApplications=no
AppMutex=Local\RosTrafficMonitor.Main
Uninstallable=not IsPortable
CreateUninstallRegKey=not IsPortable

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
WelcomeLabel1=Установка {#Product} {#Version}
WelcomeLabel2=Монитор статистики интернет-трафика для Windows.%n%nДля захвата трафика нужен драйвер Npcap. Он устанавливается отдельно.%n%nЕсли монитор уже запущен, выберите «Выход» в меню значка в трее. Настройки и история сохранятся.
SetupAppRunningError=Завершите работу монитора через меню в трее и повторите установку.
UninstallAppRunningError=Завершите работу монитора через меню в трее и повторите удаление.

[Tasks]
Name: "startmenu"; Description: "Добавить ярлык в меню «Пуск»"; GroupDescription: "Ярлыки"; Check: not IsPortable
Name: "desktop"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Ярлыки"; Flags: unchecked; Check: not IsPortable
Name: "startup"; Description: "Запускать монитор в трее при входе в Windows"; GroupDescription: "Автозапуск"; Flags: unchecked dontinheritcheck; Check: ShowStartup

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; Excludes: "Uninstall.exe,unins*.exe,unins*.dat"

[Icons]
Name: "{userprograms}\{#Product}"; Filename: "{app}\{#Exe}"; WorkingDir: "{app}"; Tasks: startmenu
Name: "{userdesktop}\{#Product}"; Filename: "{app}\{#Exe}"; WorkingDir: "{app}"; Tasks: desktop

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RosTrafficMonitor"; ValueData: """{app}\{#Exe}"" --tray"; Tasks: startup

[Run]
Filename: "{app}\{#Exe}"; Description: "Запустить {#Product}"; WorkingDir: "{app}"; Flags: postinstall nowait skipifsilent; Check: not IsUpdate
Filename: "{app}\{#Exe}"; Parameters: "{code:LaunchArgs}"; WorkingDir: "{app}"; Flags: nowait; Check: IsUpdate

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
var
  UpdateDir, RestartArgs: String;

function IsUpdate: Boolean;
begin
  Result := UpdateDir <> '';
end;

function IsPortable: Boolean;
begin
  Result := IsUpdate and (ExpandConstant('{param:RTNPortable|0}') = '1');
end;

function ShowStartup: Boolean;
begin
  Result := not IsUpdate and not RegValueExists(HKCU, RunKey, 'RosTrafficMonitor');
end;

function LaunchArgs(Param: String): String;
begin
  Result := RestartArgs;
end;

function InitializeSetup: Boolean;
var
  I, Attempt: Integer;
  Target: String;
begin
  Result := True;
  { Existing releases pass --update PID EXE --tray/--window. }
  for I := 1 to ParamCount - 3 do
    if ParamStr(I) = '--update' then begin
      Target := ParamStr(I+2);
      Result := (CompareText(ExtractFileName(Target), '{#Exe}') = 0)
        and FileExists(Target) and FileExists(ChangeFileExt(Target, '.dll'));
      if not Result then exit;
      UpdateDir := ExtractFileDir(Target);
      if ParamStr(I+3) = '--tray' then RestartArgs := '--tray';
      for Attempt := 1 to 300 do begin
        if not CheckForMutexes('Local\RosTrafficMonitor.Main') then break;
        Sleep(100);
      end;
      exit;
    end;
end;

procedure InitializeWizard;
begin
  if IsUpdate then WizardForm.DirEdit.Text := UpdateDir;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := IsUpdate and (PageID <> wpReady);
end;

procedure CurStepChanged(Step: TSetupStep);
var
  Old, Hash: String;
begin
  if Step <> ssPostInstall then exit;
  Old := ExpandConstant('{app}\Uninstall.exe');
  if not FileExists(Old) then exit;
  { Only retire known RTN uninstallers shipped in 0.11.0 through 0.12.1. }
  Hash := Uppercase(GetSHA256OfFile(Old));
  if (Hash = 'FCE9CF32D538F903B9F142D9B35C41D62F8ED63B44DE0213637B74DB64291C0C') or
     (Hash = '5F36B1B0167ED8D9C729E3659BD1BD6FA2C2A218B251FADCE9F53B216BCAF87F') or
     (Hash = 'F283A6414D341FAD570D417A90F17F42F46C2407D17661F706EEF5985D7F1C65') or
     (Hash = '55CB08E085A1DD2E1543445EA981589E0344C82148F6B33A728708DED05EB508') then
    DeleteFile(Old);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
begin
  if Step <> usPostUninstall then exit;
  if RegQueryStringValue(HKCU, RunKey, 'RosTrafficMonitor', Command) then
    if CompareText(Command, ExpandConstant('"{app}\{#Exe}" --tray')) = 0 then
      RegDeleteValue(HKCU, RunKey, 'RosTrafficMonitor');
end;
