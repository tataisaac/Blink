; Inno Setup script for the Blink installer. Build with build-installer.ps1.
; Installs for the current user only, so it needs no administrator rights.

#define AppName "Blink"
#ifndef AppVersion
  #define AppVersion "1.0.1"
#endif
#define Publisher "Incredible Empire"

[Setup]
AppId={{6E1B7C52-8D4A-4F3B-A9C0-52D7E1B3F4A8}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL=https://github.com/tataisaac
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=Blink-Setup-{#AppVersion}
SetupIconFile=Blink.ico
UninstallDisplayIcon={app}\Blink.exe
UninstallDisplayName={#AppName}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Publisher}
VersionInfoDescription={#AppName} installer
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Tasks]
Name: "autostart"; Description: "Start Blink automatically when Windows starts (recommended)"
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "Blink.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\Blink.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\Blink.exe"; Tasks: desktopicon

[Registry]
; Start with Windows. "--background" keeps the settings window closed at sign-in.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\Blink.exe"" --background"; Flags: uninsdeletevalue; Tasks: autostart
; Saved settings are removed on uninstall.
Root: HKCU; Subkey: "Software\{#AppName}"; Flags: uninsdeletekey

[Run]
; Always start Blink in the tray, even for a silent install.
Filename: "{app}\Blink.exe"; Parameters: "--background"; Flags: nowait runasoriginaluser
Filename: "{app}\Blink.exe"; Parameters: "--settings"; Description: "Open Blink settings"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
// Blink has no visible window while it sits in the tray, so close it ourselves
// before files are replaced or removed.
procedure StopBlink();
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM Blink.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopBlink();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopBlink();
  Result := True;
end;

// Installing an older version over a newer one: say so, and let the person choose.
// A silent install refuses unless it is given /ALLOWDOWNGRADE=1.
function InitializeSetup(): Boolean;
var
  Installed: String;
  InstalledVersion, ThisVersion: Int64;
begin
  Result := True;
  if ExpandConstant('{param:ALLOWDOWNGRADE|0}') = '1' then Exit;
  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E1B7C52-8D4A-4F3B-A9C0-52D7E1B3F4A8}_is1', 'DisplayVersion', Installed)
     and StrToVersion(Installed, InstalledVersion) and StrToVersion('{#AppVersion}', ThisVersion) then
  begin
    if ComparePackedVersion(InstalledVersion, ThisVersion) > 0 then
      if WizardSilent then Result := False   // no one to ask: keep the newer version
      else Result := MsgBox(
        'A newer version of Blink (' + Installed + ') is already installed on this computer, with newer features.' + #13#10#13#10 +
        'You are about to install an older version (' + '{#AppVersion}' + ').' + #13#10#13#10 +
        'Choose Yes to downgrade to the older version, or No to cancel and keep the newer one.',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
  end;
end;
