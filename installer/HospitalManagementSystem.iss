#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#define MyAppName "Hospital Management System"
#define MyAppExeName "HospitalManagementSystem.exe"

[Setup]
AppId={{8B4C6BCB-964D-49E5-8C6A-29AC5653F9A8}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=HospitalManagementSystem
SetupIconFile=..\HospitalManagementSystem\Assets\HospitalIcon.ico
DefaultDirName={localappdata}\Programs\HospitalManagementSystem
DefaultGroupName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
WizardStyle=modern
OutputDir=..\artifacts\installer
OutputBaseFilename=HospitalManagementSystem-Setup-x64
Compression=lzma2
SolidCompression=yes
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\HospitalManagementSystem\Assets\HospitalIcon.ico"; DestDir: "{app}"; DestName: "HospitalIcon-{#MyAppVersion}.ico"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{userdesktop}\{#MyAppName}.lnk"
Type: files; Name: "{userprograms}\{#MyAppName}.lnk"

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\HospitalIcon-{#MyAppVersion}.ico"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\HospitalIcon-{#MyAppVersion}.ico"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: postinstall nowait skipifsilent
