#ifndef AppVersion
  #define AppVersion "1.0.1"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

#ifndef IsSelfContained
  #define IsSelfContained "1"
#endif

[Setup]
; Fixed AppId ensures newer installers upgrade and overwrite previous versions cleanly without uninstalling first.
AppId={{7E8C3B9D-4A21-4F7A-9B3C-6E5A12D40001}
AppName=LANSwitch
AppVersion={#AppVersion}
AppVerName=LANSwitch {#AppVersion}
AppPublisher=LANSwitch
DefaultDirName={autopf}\LANSwitch
DefaultGroupName=LANSwitch
AllowNoIcons=yes
OutputDir={#OutputDir}
OutputBaseFilename=LANSwitch-Setup-{#AppVersion}
SetupIconFile=..\src\LANSwitch\Assets\app.ico
UninstallDisplayIcon={app}\LANSwitch.exe
UninstallDisplayName=LANSwitch
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
CloseApplicationsFilter=LANSwitch.exe
RestartApplications=no
DisableProgramGroupPage=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes
LanguageDetectionMethod=uilanguage
ShowLanguageDialog=auto
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName=LANSwitch
VersionInfoDescription=LANSwitch Installer

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
english.TaskAutoStart=Start automatically with Windows (elevated, no UAC prompts)
english.TaskDesktopIcon=Create a desktop shortcut
english.TaskGroupAdditional=Additional options:
english.LaunchApp=Launch LANSwitch
english.DotNetMissing=LANSwitch requires .NET 8 Desktop Runtime (x64).%nYou can download it from dotnet.microsoft.com/download/dotnet/8.0%n%nDo you want to continue installing anyway?

spanish.TaskAutoStart=Iniciar automáticamente con Windows (con permisos elevados, sin avisos UAC)
spanish.TaskDesktopIcon=Crear acceso directo en el escritorio
spanish.TaskGroupAdditional=Opciones adicionales:
spanish.LaunchApp=Iniciar LANSwitch
spanish.DotNetMissing=LANSwitch requiere .NET 8 Desktop Runtime (x64).%nPuedes descargarlo desde dotnet.microsoft.com/download/dotnet/8.0%n%n¿Deseas continuar igualmente con la instalación?

[Tasks]
Name: "autostart"; Description: "{cm:TaskAutoStart}"; GroupDescription: "{cm:TaskGroupAdditional}"
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; GroupDescription: "{cm:TaskGroupAdditional}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\LANSwitch"; Filename: "{app}\LANSwitch.exe"; IconFilename: "{app}\LANSwitch.exe"
Name: "{autodesktop}\LANSwitch"; Filename: "{app}\LANSwitch.exe"; IconFilename: "{app}\LANSwitch.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LANSwitch.exe"; Parameters: "--init-lang={language}"; Flags: runhidden waituntilterminated
Filename: "{app}\LANSwitch.exe"; Parameters: "--register-task-onlogon"; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\LANSwitch.exe"; Parameters: "--register-task-manual"; Flags: runhidden waituntilterminated; Tasks: not autostart
Filename: "{app}\LANSwitch.exe"; Parameters: "--show"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""LANSwitch"" /F"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveAutoStartTask"

[Code]
procedure StopRunningApp();
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/IM LANSwitch.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(350);
  Exec('taskkill.exe', '/IM LANSwitch.exe /T /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(250);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningApp();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopRunningApp();
  Result := True;
end;

function IsDotNet8DesktopInstalled(): Boolean;
var
  FoundNames: TArrayOfString;
  FindRec: TFindRec;
  I: Integer;
begin
  Result := False;
  if RegGetValueNames(HKLM, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App', FoundNames) then
  begin
    for I := 0 to GetArrayLength(FoundNames) - 1 do
    begin
      if Pos('8.', FoundNames[I]) = 1 then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;
  if RegGetValueNames(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App', FoundNames) then
  begin
    for I := 0 to GetArrayLength(FoundNames) - 1 do
    begin
      if Pos('8.', FoundNames[I]) = 1 then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;
  if RegGetValueNames(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App', FoundNames) then
  begin
    for I := 0 to GetArrayLength(FoundNames) - 1 do
    begin
      if Pos('8.', FoundNames[I]) = 1 then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*'), FindRec) then
  begin
    try
      Result := True;
    finally
      FindClose(FindRec);
    end;
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
#if IsSelfContained == "0"
  if not IsDotNet8DesktopInstalled() then
  begin
    if MsgBox(ExpandConstant('{cm:DotNetMissing}'), mbConfirmation, MB_YESNO) = IDNO then
    begin
      Result := False;
    end;
  end;
#endif
end;
