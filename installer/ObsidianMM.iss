; ObsidianMM one-click installer (Inno Setup 6). Built by tools/release/build-installer.ps1; see docs/RELEASE.md.
;
; - Per-user install: no administrator rights, nothing machine-wide. Program files go to
;   %LOCALAPPDATA%\Programs\ObsidianMM; ObsidianMM keeps its data in %LOCALAPPDATA%\ObsidianMM.
; - One click: no folder or licence pages (the folder is always the per-user one above). Start menu shortcut, optional
;   desktop shortcut, "Launch ObsidianMM" at the end. Upgrades install over the previous version in the same folder.
; - Listed in Settings > Apps with a normal uninstaller.
; - Uninstall removes the program files and shortcuts. It KEEPS your data folder (mod library, game-file backups, save
;   snapshots, settings), because deleting backups silently could lose things you need; README-FIRST says how to remove it.
; - Uninstall removes the nxm:// link handler only if it still points at this copy of ObsidianMM.
; - The installer is not code-signed (docs/RELEASE.md).

#ifndef AppVersion
  #define AppVersion "0.0.0-dev"
#endif
#ifndef NumericVersion
  #define NumericVersion "0.0.0"
#endif
#ifndef Commit
  #define Commit "local"
#endif
#ifndef SourceDir
  #error SourceDir must point at the published ObsidianMM folder (tools/release/build-installer.ps1 sets it).
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif
#ifndef IconFile
  #error IconFile must point at src\ObsidianMM.Desktop\Assets\ObsidianMM.ico (tools/release/build-installer.ps1 sets it).
#endif
#ifndef SignedSuffix
  ; "-unsigned" unless tools/release/build-installer.ps1 was told the build is Authenticode-signed (see tools/release/signing.ps1).
  #define SignedSuffix "-unsigned"
#endif

[Setup]
; Never change AppId: it is how Windows recognises an existing installation for upgrades and uninstall.
AppId={{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}
AppName=ObsidianMM
AppVersion={#AppVersion}
AppVerName=ObsidianMM {#AppVersion}
AppPublisher=ObsidianMM contributors
AppPublisherURL=https://github.com/Agent690/ObsidianMM
AppSupportURL=https://github.com/Agent690/ObsidianMM/issues
AppCopyright=Copyright (C) ObsidianMM contributors. GPL-3.0-or-later.
VersionInfoVersion={#NumericVersion}
VersionInfoProductVersion={#NumericVersion}
VersionInfoDescription=ObsidianMM setup
VersionInfoCompany=ObsidianMM contributors
VersionInfoProductName=ObsidianMM
VersionInfoProductTextVersion={#AppVersion}
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\ObsidianMM
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=yes
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
UninstallDisplayName=ObsidianMM
UninstallDisplayIcon={app}\ObsidianMM.exe
CloseApplications=yes
RestartApplications=no
OutputDir={#OutputDir}
OutputBaseFilename=ObsidianMM-Setup-{#AppVersion}-{#Commit}-win-x64{#SignedSuffix}
SetupIconFile={#IconFile}
#ifdef UseSignTool
; Set by tools/release/build-installer.ps1 only when an owner-provided certificate is configured: signs the setup and the
; uninstaller it contains. The result is verified afterwards; nothing is called signed unless Windows says Valid.
SignTool=obsidianmm
SignedUninstaller=yes
#endif
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
; Everything the release zip contains; the folder is replaced as a whole on upgrade.
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\ObsidianMM"; Filename: "{app}\ObsidianMM.exe"; WorkingDir: "{app}"; Comment: "Safe mod manager"
Name: "{userdesktop}\ObsidianMM"; Filename: "{app}\ObsidianMM.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; Which package format installed ObsidianMM for this user. The MSI refuses to install while this says "inno", and this
; setup refuses while it says "msi" (DECISIONS D-011). Removed on uninstall.
Root: HKCU; Subkey: "Software\ObsidianMM\Installation"; ValueType: string; ValueName: "Kind"; ValueData: "inno"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\ObsidianMM\Installation"; ValueType: string; ValueName: "Version"; ValueData: "{#AppVersion}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\ObsidianMM"; Flags: uninsdeletekeyifempty

[Run]
Filename: "{app}\ObsidianMM.exe"; Description: "Launch ObsidianMM"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Only the program folder. %LOCALAPPDATA%\ObsidianMM (your data and backups) is deliberately kept.
Type: dirifempty; Name: "{app}"

[Code]
const
  NxmCommandKey = 'Software\Classes\nxm\shell\open\command';
  MarkerKey = 'Software\ObsidianMM\Installation';
  OwnUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}_is1';

// One installation per user: refuse to install over the MSI, or over a copy someone unzipped into the same folder.
// Upgrading or repairing an installation made by this setup is always allowed.
function InitializeSetup(): Boolean;
var
  Kind, Target: String;
begin
  Result := True;
  if RegQueryStringValue(HKEY_CURRENT_USER, MarkerKey, 'Kind', Kind) and (CompareText(Kind, 'msi') = 0) then
  begin
    Log('Refused: ObsidianMM is installed with the MSI package.');
    SuppressibleMsgBox('ObsidianMM is already installed with the MSI package (ObsidianMM-*.msi).' + #13#10#13#10 +
      'Uninstall it from Settings > Apps first. Your mod library, backups and settings are kept.', mbError, MB_OK, IDOK);
    Result := False;
    exit;
  end;

  Target := ExpandConstant('{localappdata}\Programs\ObsidianMM');
  if FileExists(Target + '\ObsidianMM.exe') and not RegKeyExists(HKEY_CURRENT_USER, OwnUninstallKey) then
  begin
    Log('Refused: an ObsidianMM copy not installed by this setup is in ' + Target);
    SuppressibleMsgBox('There is already a copy of ObsidianMM in' + #13#10 + Target + #13#10 +
      'that was not installed by this setup (for example, unpacked from the zip).' + #13#10#13#10 +
      'Close it, then move or delete that folder and run this setup again. Your data in %LOCALAPPDATA%\ObsidianMM is not affected.',
      mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

// Remove the per-user nxm:// handler, but only if it still opens this copy of ObsidianMM.
procedure RemoveOurNxmHandler();
var
  Current, Ours: String;
begin
  Ours := '"' + ExpandConstant('{app}\ObsidianMM.exe') + '" "%1"';
  if RegQueryStringValue(HKEY_CURRENT_USER, NxmCommandKey, '', Current) then
  begin
    if CompareText(Current, Ours) = 0 then
    begin
      RegDeleteKeyIncludingSubkeys(HKEY_CURRENT_USER, 'Software\Classes\nxm');
      Log('Removed the nxm:// handler that pointed at ObsidianMM.');
    end
    else
      Log('Kept the nxm:// handler: it belongs to another program (' + Current + ').');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RemoveOurNxmHandler();
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    MsgBox('ObsidianMM was removed. Your data folder was kept:' + #13#10 +
      ExpandConstant('{localappdata}\ObsidianMM') + #13#10#13#10 +
      'It holds your mod library, game-file backups, save snapshots and settings. Delete it yourself if you no longer need them.',
      mbInformation, MB_OK);
end;
