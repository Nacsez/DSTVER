#ifndef SourceDir
  #error SourceDir must point to the validated self-contained publish directory.
#endif
#ifndef OutputDir
  #error OutputDir must point to the release artifact directory.
#endif
#ifndef AppVersion
  #define AppVersion "0.1.0-beta.2"
#endif
#ifndef NumericVersion
  #define NumericVersion "0.1.0.0"
#endif
#ifndef CommitSha
  #define CommitSha "unknown"
#endif

#define AppName "DSTVER"
#define AppPublisher "DSTVER Project"
#define AppExeName "DSTVER.exe"

[Setup]
AppId={{83F6322E-BC9B-4DC9-8976-F5B67D3CE96D}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/Nacsez/DSTVER
AppSupportURL=https://github.com/Nacsez/DSTVER/issues
AppUpdatesURL=https://github.com/Nacsez/DSTVER/releases
VersionInfoVersion={#NumericVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} offline installer
VersionInfoCompany={#AppPublisher}
VersionInfoCopyright=Copyright 2024-2026 Robert Choudury and Andrew Kisch
VersionInfoProductVersion={#NumericVersion}
DefaultDirName={autopf}\DSTVER
DefaultGroupName=DSTVER
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDir}
OutputBaseFilename=DSTVER-{#AppVersion}-win-x64-setup
SetupIconFile=..\Resources\AppIcon.ico
UninstallDisplayIcon={app}\{#AppExeName}
LicenseFile=..\LICENSE
InfoBeforeFile=OPENGL_PREREQUISITE.txt
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
CloseApplications=yes
RestartApplications=no
RestartIfNeededByRun=no
ChangesAssociations=no
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsedUserAreasWarning=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "windowsupdate"; Description: "Open Windows Update after Setup to check for an OpenGL 3.3-capable display driver"; GroupDescription: "Graphics prerequisite:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\DSTVER"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Comment: "Inspect DSTV/NC1 files"
Name: "{group}\Uninstall DSTVER"; Filename: "{uninstallexe}"
Name: "{autodesktop}\DSTVER"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch DSTVER"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent unchecked
Filename: "ms-settings:windowsupdate"; Description: "Open Windows Update"; Flags: shellexec postinstall skipifsilent unchecked; Tasks: windowsupdate

[Registry]
Root: HKA; Subkey: "Software\DSTVER"; ValueType: string; ValueName: "InstalledVersion"; ValueData: "{#AppVersion}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKA; Subkey: "Software\DSTVER"; ValueType: string; ValueName: "SourceCommit"; ValueData: "{#CommitSha}"; Flags: uninsdeletevalue uninsdeletekeyifempty

[Code]
function InitializeSetup(): Boolean;
begin
  Log('DSTVER setup initialization: version={#AppVersion}, commit={#CommitSha}');
  Log('Offline payload mode: Setup will not download application prerequisites.');
  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    Log('Beginning DSTVER payload installation into ' + ExpandConstant('{app}'))
  else if CurStep = ssPostInstall then
    Log('DSTVER payload installation completed.');
end;
