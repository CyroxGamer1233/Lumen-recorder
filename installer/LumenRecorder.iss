#define MyAppName "Lumen Recorder"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Lumen"

[Setup]
AppId={{B86C8C5B-71A1-4A37-9A3C-0B5B34C1A110}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Lumen Recorder
DefaultGroupName=Lumen Recorder
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\installer-output
OutputBaseFilename=Lumen-Recorder-Setup
SetupIconFile=..\assets\lumen-logo.ico
UninstallDisplayIcon={app}\LumenRecorder.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64
CloseApplications=yes
RestartApplications=no
Uninstallable=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Lumen Recorder"; Filename: "{app}\LumenRecorder.exe"
Name: "{autodesktop}\Lumen Recorder"; Filename: "{app}\LumenRecorder.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LumenRecorder.exe"; Description: "Launch Lumen Recorder"; Flags: postinstall nowait skipifsilent
