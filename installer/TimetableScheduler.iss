; TIMETABLE AI installer (Inno Setup 6). Build it through scripts\publish-release.ps1, which passes
;   /DAppVersion=<version> /DSourceDir=<published app folder> /DPrerequisite=<VC_redist.x64.exe> /DOutputDir=<folder>
; Per-user install. User data lives in %LOCALAPPDATA%\TimetableScheduler\data and is never touched by
; install, update or uninstall. Do NOT change AppId: it is what makes updates replace the same app.

#ifndef AppVersion
  #error AppVersion is required (use scripts\publish-release.ps1)
#endif

#define RequiredVCRuntimeVersion GetFileVersion(Prerequisite)

[Setup]
AppId={{6E0B7C3A-4F1D-4C55-9B7A-2D8F5A1C93E4}
AppName=TIMETABLE AI
AppVersion={#AppVersion}
AppPublisher=TIMETABLE AI
DefaultDirName={autopf}\TIMETABLE AI
DefaultGroupName=TIMETABLE AI
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=TIMETABLE-AI-{#AppVersion}-Setup-x64
SetupIconFile={#SourceDir}\Assets\app.ico
UninstallDisplayIcon={app}\TimetableScheduler.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "바탕화면에 바로가기 만들기"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Prerequisite}"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedsVCRedist

[Icons]
Name: "{autoprograms}\TIMETABLE AI"; Filename: "{app}\TimetableScheduler.exe"
Name: "{autoprograms}\TIMETABLE AI 실행 점검"; Filename: "{app}\실행점검.cmd"; WorkingDir: "{app}"
Name: "{autoprograms}\TIMETABLE AI 진단 기록 저장"; Filename: "{app}\진단기록저장.cmd"; WorkingDir: "{app}"
Name: "{autodesktop}\TIMETABLE AI"; Filename: "{app}\TimetableScheduler.exe"; Tasks: desktopicon

[Run]
Filename: "{tmp}\VC_redist.x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "Microsoft Visual C++ 구성요소를 설치하는 중..."; Flags: waituntilterminated; Check: NeedsVCRedist
Filename: "{app}\TimetableScheduler.exe"; Description: "TIMETABLE AI 실행"; Flags: nowait postinstall skipifsilent

; No [UninstallDelete] on purpose: databases, backups and exports under %LOCALAPPDATA%\TimetableScheduler stay.

[Code]
function IsVCRuntimeVersionSufficient(Version: String): Boolean;
var
  InstalledVersion, RequiredVersion: Int64;
begin
  Result := False;
  if Uppercase(Copy(Version, 1, 1)) = 'V' then
    Delete(Version, 1, 1);
  if StrToVersion(Version, InstalledVersion)
    and StrToVersion('{#RequiredVCRuntimeVersion}', RequiredVersion) then
    Result := ComparePackedVersion(InstalledVersion, RequiredVersion) >= 0;
end;

function NeedsVCRedist: Boolean;
var
  Installed: Cardinal;
  Version: String;
begin
  // Older v14 runtimes can be installed yet lack exports required by bundled native libraries.
  Result := True;
  if RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', Installed)
    and (Installed = 1)
    and RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Version', Version) then
    Result := not IsVCRuntimeVersionSufficient(Version);
end;
