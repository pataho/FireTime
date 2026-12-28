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
UninstallDisplayIcon={app}\FireTime.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\FireTime"; Filename: "{app}\FireTime.exe"
Name: "{autodesktop}\FireTime"; Filename: "{app}\FireTime.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FireTime.exe"; Description: "{cm:LaunchProgram,FireTime}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Only known app-created files. Never recursively delete a user's folders.
Type: files; Name: "{localappdata}\FireTime\settings.json"
Type: files; Name: "{localappdata}\FireTime\settings.json.????????????????????????????????.tmp"
Type: dirifempty; Name: "{localappdata}\FireTime"
