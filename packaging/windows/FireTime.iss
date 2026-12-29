; Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
; SPDX-License-Identifier: GPL-3.0-only
; Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

; FireTime per-user installation. Version and publish directory are supplied by CI.
#ifndef AppVersion
  #error AppVersion must be supplied
#endif
#ifndef PublishDir
  #error PublishDir must be supplied
#endif
#ifndef OutputDir
  #error OutputDir must be supplied
#endif

[Setup]
AppId={{39BBA244-9722-45B0-836C-B5777BD4A8CD}
AppName=FireTime
AppVersion={#AppVersion}
AppPublisher=FireTime
AppPublisherURL=https://github.com/pataho/FireTime
AppSupportURL=https://github.com/pataho/FireTime/issues
DefaultDirName={localappdata}\Programs\FireTime
DefaultGroupName=FireTime
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppMutex=FireTime.Desktop.Session
CloseApplications=yes
RestartApplications=no
OutputDir={#OutputDir}
OutputBaseFilename=FireTime-{#AppVersion}-win-x64-setup
SetupIconFile=..\..\src\FireTime.Desktop\Assets\firetime.ico
UninstallDisplayIcon={app}\app\FireTime.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}\app"; Excludes: "\LICENSE,\NOTICE,\ADDITIONAL_TERMS.md,\TRADEMARKS.md,\THIRD_PARTY_NOTICES.md,\third-party\*"; Flags: ignoreversion recursesubdirs
Source: "{#PublishDir}\LICENSE"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#PublishDir}\NOTICE"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#PublishDir}\ADDITIONAL_TERMS.md"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#PublishDir}\TRADEMARKS.md"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#PublishDir}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "{#PublishDir}\third-party\*"; DestDir: "{app}\licenses\third-party"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
#include "legacy-flat-files.iss"

[Icons]
Name: "{app}\FireTime"; Filename: "{app}\app\FireTime.exe"; WorkingDir: "{app}\app"
Name: "{autoprograms}\FireTime"; Filename: "{app}\app\FireTime.exe"; WorkingDir: "{app}\app"
Name: "{autodesktop}\FireTime"; Filename: "{app}\app\FireTime.exe"; WorkingDir: "{app}\app"; Tasks: desktopicon

[Run]
Filename: "{app}\app\FireTime.exe"; WorkingDir: "{app}\app"; Description: "{cm:LaunchProgram,FireTime}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Only known app-created files. Never recursively delete a user's folders.
Type: files; Name: "{localappdata}\FireTime\settings.json"
Type: files; Name: "{localappdata}\FireTime\settings.json.????????????????????????????????.tmp"
Type: dirifempty; Name: "{localappdata}\FireTime"

[Code]
var
  LegacyPath: String;
  LegacyLayout: Boolean;

function IsLegacyLayout: Boolean;
var
  Candidate: String;
begin
  Candidate := ExpandConstant('{app}');
  { Cache detection for this path before removing either marker. }
  if LegacyPath <> Candidate then
  begin
    LegacyPath := Candidate;
    LegacyLayout := FileExists(Candidate + '\FireTime.exe') and
      FileExists(Candidate + '\FireTime.deps.json');
  end;
  Result := LegacyLayout;
end;
