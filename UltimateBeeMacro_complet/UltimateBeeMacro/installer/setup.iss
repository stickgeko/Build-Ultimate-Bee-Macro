; Installeur gratuit (Inno Setup). Installe dans %LocalAppData% : aucun droit administrateur requis.
[Setup]
AppName=Ultimate Bee Macro
AppVersion=0.1.0
DefaultDirName={localappdata}\UltimateBeeMacro
DefaultGroupName=Ultimate Bee Macro
PrivilegesRequired=lowest
OutputBaseFilename=UltimateBeeMacro_Setup
Compression=lzma2
SolidCompression=yes
OutputDir=Output
[Files]
Source: "..\publish\UltimateBeeMacro.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\Ultimate Bee Macro"; Filename: "{app}\UltimateBeeMacro.exe"
Name: "{autodesktop}\Ultimate Bee Macro"; Filename: "{app}\UltimateBeeMacro.exe"
[Run]
Filename: "{app}\UltimateBeeMacro.exe"; Description: "Lancer Ultimate Bee Macro"; Flags: nowait postinstall skipifsilent
