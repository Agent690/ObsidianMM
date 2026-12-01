; ObsidianMM one-click installer (Inno Setup 6). Built by tools/build-installer.ps1; see docs/RELEASE.md.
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
  #error SourceDir must point at the published ObsidianMM folder (tools/build-installer.ps1 sets it).
#endif
#ifndef OutputDir
  #define OutputDir "."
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
OutputBaseFilename=ObsidianMM-Setup-{#AppVersion}-{#Commit}-win-x64-unsigned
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

[Run]
Filename: "{app}\ObsidianMM.exe"; Description: "Launch ObsidianMM"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Only the program folder. %LOCALAPPDATA%\ObsidianMM (your data and backups) is deliberately kept.
Type: dirifempty; Name: "{app}"

[Code]
const
  NxmCommandKey = 'Software\Classes\nxm\shell\open\command';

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
