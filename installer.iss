[Setup]
AppName=Spectrum
AppVersion=1.0
DefaultDirName={autopf}\Spectrum
DefaultGroupName=Spectrum
OutputDir=release
OutputBaseFilename=Spectrum-win-x64-Setup
SetupIconFile=Assets\spectrum.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "release\Spectrum-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Spectrum"; Filename: "{app}\Spectrum.exe"
Name: "{autodesktop}\Spectrum"; Filename: "{app}\Spectrum.exe"

[Run]
Filename: "{app}\Spectrum.exe"; Description: "Launch Spectrum"; Flags: nowait postinstall skipifsilent
