[Setup]
AppId=hd2y.AwAScreenshot
AppName=AwAScreenshot
AppPublisher=hd2y
AppVersion={#AppVersion}
AppPublisherURL=https://github.com/hd2y/awa-screenshot
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\AwAScreenshot
UninstallDisplayIcon={app}\AwAScreenshot.exe
OutputDir=..\artifacts\packages
OutputBaseFilename=AwAScreenshot-v{#AppVersion}-win-x64-setup
SetupIconFile=..\Snap.Desktop\snap.ico
Compression=lzma2/ultra64
SolidCompression=yes

[Files]
Source: "..\artifacts\publish\AwAScreenshot.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"

[Icons]
Name: "{userprograms}\AwAScreenshot"; Filename: "{app}\AwAScreenshot.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AwAScreenshot"; ValueType: none; Flags: uninsdeletevalue

[Run]
Filename: "{app}\AwAScreenshot.exe"; Parameters: "--show"; Description: "Launch AwAScreenshot"; Flags: nowait postinstall skipifsilent
