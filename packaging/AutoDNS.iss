#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef SourceExe
  #error SourceExe is required
#endif
#ifndef OutputDirectory
  #error OutputDirectory is required
#endif

[Setup]
AppId=AutoDNS.Desktop
AppName=AutoDNS
AppVersion={#AppVersion}
AppPublisher=Danilo Stoletovic
AppPublisherURL=https://danilostoletovic.com
AppSupportURL=https://danilostoletovic.com
DefaultDirName={localappdata}\Programs\AutoDNS
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir={#OutputDirectory}
OutputBaseFilename=AutoDNS-Setup-win-x64
SetupIconFile=..\Assets\AutoDNS.ico
UninstallDisplayIcon={app}\AutoDNS.exe
UninstallDisplayName=AutoDNS
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\AutoDNS"; Filename: "{app}\AutoDNS.exe"

[Run]
Filename: "{app}\AutoDNS.exe"; Description: "Open AutoDNS"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if not UninstallSilent then
    if MsgBox('Close AutoDNS before continuing. Uninstall will turn private DNS OFF and restore your previous DNS settings. Continue?', mbConfirmation, MB_YESNO) <> IDYES then
      Exit;
  if not Exec(ExpandConstant('{app}\AutoDNS.exe'), '--disable', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('AutoDNS cleanup could not start. Repair the installation and try again. ' + SysErrorMessage(ResultCode), mbError, MB_OK);
    Exit;
  end;
  if ResultCode <> 0 then
  begin
    MsgBox('AutoDNS could not disable private DNS. Open AutoDNS, turn it OFF, resolve the displayed error, and retry uninstalling. Your installation has been kept.', mbError, MB_OK);
    Exit;
  end;
  Result := True;
end;
