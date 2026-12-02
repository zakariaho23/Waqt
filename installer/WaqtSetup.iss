; Waqt — Windows 10/11 Installer Script (Inno Setup 6)

#ifndef AppVersion
  #define AppVersion "1.1.2"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish-standalone"
#endif

#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{E31B385D-E975-4EE8-B427-9F96F21CEAB6}
AppName=Waqt
AppVersion={#AppVersion}
AppVerName=Waqt {#AppVersion}
AppPublisher=Zakaria Haj Othman
AppPublisherURL=https://github.com/zakariaho23/Waqt
AppSupportURL=https://github.com/zakariaho23/Waqt/issues
AppUpdatesURL=https://github.com/zakariaho23/Waqt/releases
DefaultDirName={autopf}\Waqt
DefaultGroupName=Waqt
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=Waqt-Setup-win-x64
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\Waqt.exe
UninstallDisplayName=Waqt — Islamic Prayer Times
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\Waqt_SingleInstance_Mutex
CloseApplications=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startup"; Description: "Launch Waqt automatically when Windows starts"; GroupDescription: "Startup:"

[Files]
Source: "{#PublishDir}\Waqt.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Waqt"; Filename: "{app}\Waqt.exe"; AppUserModelID: "Waqt.PrayerTimes.App"
Name: "{autodesktop}\Waqt"; Filename: "{app}\Waqt.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Waqt"; ValueData: """{app}\Waqt.exe"" --startup"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\Waqt.exe"; Description: "{cm:LaunchProgram,Waqt}"; Flags: nowait postinstall skipifsilent
