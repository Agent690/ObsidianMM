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
; - Upgrades remove files the previous version shipped that this version no longer does (S07, RISK-007): only files its
;   FILES.sha256 listed, only inside the program folder, and only if they are unchanged since they were installed.
;   Everything else (changed files, files you added) is kept and named in the setup log.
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
  InvalidAttributes = $FFFFFFFF;
  ReparseAttribute = $400;
  DirectoryAttribute = $10;
  GenericRead = $80000000;
  ShareReadWrite = 3;
  OpenExisting = 3;
  OpenDirectoryWithoutFollowingLinks = $02200000;
  MarkerKey = 'Software\ObsidianMM\Installation';
  OwnUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}_is1';

function PathAttributes(Name: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';
function OpenPath(Name: String; Access, Share: LongWord; Security: LongWord; Creation, Flags, Template: LongWord): THandle;
  external 'CreateFileW@kernel32.dll stdcall';
function ReleasePath(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

type
  TDirectoryHandles = array of THandle;

procedure ReleaseDirectories(var Handles: TDirectoryHandles);
var
  I: Integer;
begin
  for I := GetArrayLength(Handles) - 1 downto 0 do
    ReleasePath(Handles[I]);
end;

// Hold each parent open without delete sharing from the drive root to the target.
function HoldDirectories(Dir: String; var Handles: TDirectoryHandles): Boolean;
var
  Parent: String;
  Handle: THandle;
  Attributes: LongWord;
  Count: Integer;
begin
  Result := False;
  Parent := ExtractFileDir(Dir);
  if (Parent <> '') and (CompareText(Parent, Dir) <> 0) then
    if not HoldDirectories(Parent, Handles) then
      exit;

  Handle := OpenPath(Dir, GenericRead, ShareReadWrite, 0, OpenExisting, OpenDirectoryWithoutFollowingLinks, 0);
  if Handle = THandle(-1) then
    exit;
  Count := GetArrayLength(Handles);
  SetArrayLength(Handles, Count + 1);
  Handles[Count] := Handle;
  Attributes := PathAttributes(Dir);
  Result := (Attributes <> InvalidAttributes) and ((Attributes and ReparseAttribute) = 0) and
    ((Attributes and DirectoryAttribute) <> 0);
end;

function IsPlainFile(Name: String): Boolean;
var
  Attributes: LongWord;
begin
  Attributes := PathAttributes(Name);
  Result := (Attributes <> InvalidAttributes) and ((Attributes and (ReparseAttribute or DirectoryAttribute)) = 0);
end;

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

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    // Keep association restoration in the same implementation used by the app and MSI.
    if not Exec(ExpandConstant('{app}\ObsidianMM.exe'), '--unregister-nxm-handler', '',
      SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      Log('ObsidianMM could not restore or remove its nxm:// association.');
  end;
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    MsgBox('ObsidianMM was removed. Your data folder was kept:' + #13#10 +
      ExpandConstant('{localappdata}\ObsidianMM') + #13#10#13#10 +
      'It holds your mod library, game-file backups, save snapshots and settings. Delete it yourself if you no longer need them.',
      mbInformation, MB_OK);
end;

// ---- Files the previous version shipped that this one doesn't (S07, RISK-007) ----
// FILES.sha256 has one line per file: 64 lowercase hex digits, two spaces, the path relative to the program folder.
var
  PreviousManifest: TArrayOfString;
  HasPreviousManifest: Boolean;

// True only for a well-formed line whose path is a plain relative path inside the program folder.
function ParseManifestLine(Line: String; var Hash, RelPath: String): Boolean;
var
  I: Integer;
  C: Char;
  Part: String;
begin
  Result := False;
  if (Length(Line) < 67) or (Copy(Line, 65, 2) <> '  ') then
    exit;
  Hash := Lowercase(Copy(Line, 1, 64));
  for I := 1 to 64 do
  begin
    C := Hash[I];
    if not (((C >= '0') and (C <= '9')) or ((C >= 'a') and (C <= 'f'))) then
      exit;
  end;
  RelPath := Copy(Line, 67, Length(Line) - 66);
  StringChangeEx(RelPath, '/', '\', True);
  for I := 1 to Length(RelPath) do
    if (Ord(RelPath[I]) < 32) or (Ord(RelPath[I]) > 126) then
      exit;
  if (RelPath = '') or (RelPath[1] = '\') or (Pos(':', RelPath) > 0) or (Pos('..', RelPath) > 0) or
     (Pos('*', RelPath) > 0) or (Pos('?', RelPath) > 0) or (CompareText(RelPath, 'FILES.sha256') = 0) then
    exit;
  Part := '';
  for I := 1 to Length(RelPath) + 1 do
  begin
    if I <= Length(RelPath) then
      C := RelPath[I]
    else
      C := '\';
    if C = '\' then
    begin
      if Part = '' then
        exit;
      if (Part[Length(Part)] = ' ') or (Part[Length(Part)] = '.') then
        exit;
      Part := '';
    end
    else
      Part := Part + C;
  end;
  Result := True;
end;

function ListedIn(var Lines: TArrayOfString; RelPath: String): Boolean;
var
  I: Integer;
  Hash, Other: String;
begin
  Result := False;
  for I := 0 to GetArrayLength(Lines) - 1 do
    if ParseManifestLine(Lines[I], Hash, Other) and (CompareText(Other, RelPath) = 0) then
    begin
      Result := True;
      exit;
    end;
end;

// Removes empty plain directories after releasing the file's parent handles.
procedure RemoveEmptyFolders(Dir: String);
var
  Root, Parent: String;
  Handles: TDirectoryHandles;
  Removed: Boolean;
begin
  Root := RemoveBackslashUnlessRoot(ExpandConstant('{app}'));
  while (Length(Dir) > Length(Root)) and (CompareText(Copy(Dir, 1, Length(Root) + 1), Root + '\') = 0) do
  begin
    Parent := ExtractFileDir(Dir);
    SetArrayLength(Handles, 0);
    try
      Removed := HoldDirectories(Parent, Handles) and ((PathAttributes(Dir) and ReparseAttribute) = 0) and RemoveDir(Dir);
    finally
      ReleaseDirectories(Handles);
    end;
    if not Removed then
      exit;
    Dir := Parent;
  end;
end;

procedure RemoveIfNoLongerShipped(Line: String; var Current: TArrayOfString);
var
  Hash, RelPath, FileName, Actual: String;
  Removed: Boolean;
  Handles: TDirectoryHandles;
begin
  if not ParseManifestLine(Line, Hash, RelPath) then
  begin
    if Trim(Line) <> '' then
      Log('Kept: the previous FILES.sha256 has a line that is not a plain file inside the program folder: ' + Line);
    exit;
  end;
  if ListedIn(Current, RelPath) then
    exit;
  FileName := ExpandConstant('{app}\') + RelPath;
  Removed := False;
  try
    if not HoldDirectories(ExtractFileDir(FileName), Handles) or not IsPlainFile(FileName) then
      exit;
    try
      Actual := GetSHA256OfFile(FileName);
    except
      Log('Kept ' + RelPath + ': it could not be read (' + GetExceptionMessage + ').');
      exit;
    end;
    if CompareText(Actual, Hash) <> 0 then
      Log('Kept ' + RelPath + ': no longer shipped, but it changed after it was installed.')
    else if IsPlainFile(FileName) and DeleteFile(FileName) then
    begin
      Log('Removed ' + RelPath + ': shipped by the previous version only.');
      Removed := True;
    end
    else
      Log('Could not remove ' + RelPath + '; it was left in place.');
  finally
    ReleaseDirectories(Handles);
  end;
  if Removed then
    RemoveEmptyFolders(ExtractFileDir(FileName));
end;

procedure RemoveFilesNoLongerShipped();
var
  Current: TArrayOfString;
  I: Integer;
begin
  if not HasPreviousManifest then
    exit;
  if not LoadStringsFromFile(ExpandConstant('{app}\FILES.sha256'), Current) then
  begin
    Log('No old files were removed: this version''s FILES.sha256 could not be read.');
    exit;
  end;
  for I := 0 to GetArrayLength(PreviousManifest) - 1 do
    RemoveIfNoLongerShipped(PreviousManifest[I], Current);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
    // Read before this version's files replace it. Absent on a first install.
    HasPreviousManifest := LoadStringsFromFile(ExpandConstant('{app}\FILES.sha256'), PreviousManifest);
    if HasPreviousManifest then
      Log('Read the previous version''s FILES.sha256.');
  end
  else if CurStep = ssPostInstall then
    RemoveFilesNoLongerShipped();
end;
