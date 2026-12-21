; LogHunter installer script (Inno Setup 6.3+ / 7.x)
; Created by Damian Gherman - https://github.com/DAMIANsigata
#define MyAppName "LogHunter"
#define MyAppVersion GetEnv("LOGHUNTER_VERSION")
#if MyAppVersion == ""
  #define MyAppVersion "1.0.0"
#endif
#define MyAppPublisher "Damian Gherman"
#define MyAppURL "https://github.com/DAMIANsigata"
#define MyAppSupportURL "https://www.linkedin.com/in/gherman-damian"
#define MyAppExeName "LogHunter.exe"
#define MyAppId "{{7E2C5A64-3B1D-4F60-9A57-2C6E8D0B4A11}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppSupportURL}
AppUpdatesURL={#MyAppURL}
AppCopyright=Copyright (c) 2026 Damian Gherman
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany=Damian Gherman
VersionInfoDescription=LogHunter Setup - Windows event log analysis
VersionInfoProductName=LogHunter
VersionInfoProductTextVersion={#MyAppVersion}
VersionInfoCopyright=Copyright (c) 2026 Damian Gherman
DefaultDirName={autopf}\LogHunter
DefaultGroupName=LogHunter
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist\installer
OutputBaseFilename=LogHunter-Setup-{#MyAppVersion}
SetupIconFile=..\assets\branding\LogHunter.ico
UninstallDisplayIcon={app}\LogHunter.exe
UninstallDisplayName=LogHunter
LicenseFile=..\LICENSE.txt
InfoBeforeFile=..\installer\INSTALL-NOTES.txt
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=no
CloseApplications=yes
RestartApplications=no
AllowNoIcons=yes
AppMutex=LogHunter.Setup.Mutex

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\publish\win-x64\LogHunter.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\PRIVACY-POLICY.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\TERMS-OF-SERVICE.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\INSTALLATION-GUIDE.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\USER-MANUAL.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\SECURITY-DOCUMENTATION.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\assets\branding\LogHunter.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\LogHunter"; Filename: "{app}\LogHunter.exe"; IconFilename: "{app}\LogHunter.ico"; Comment: "Windows event log analysis"
Name: "{group}\LogHunter User Manual"; Filename: "{app}\docs\USER-MANUAL.md"
Name: "{group}\Uninstall LogHunter"; Filename: "{uninstallexe}"
Name: "{autodesktop}\LogHunter"; Filename: "{app}\LogHunter.exe"; IconFilename: "{app}\LogHunter.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\LogHunter.exe"; Description: "{cm:LaunchProgram,LogHunter}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM LogHunter.exe /F >NUL 2>&1"; Flags: runhidden; RunOnceId: "CloseLogHunter"

[UninstallDelete]
Type: files; Name: "{app}\docs\*.md"

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
end;
