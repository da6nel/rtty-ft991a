; RTTY · FT-991A Edition · DA6NEL — Installationsassistent für Windows (Inno Setup 6), nach packaging/windows/CWKey.iss
; iscc /DMyVersion=1.3.2 /DMyLabel=1.3.2-test /DSrcDir=<Ordner mit dem fertigen Programm> packaging\windows\RTTY.iss
; SPDX-License-Identifier: GPL-3.0-or-later

#ifndef MyVersion
  #define MyVersion "0.0.0"
#endif
#ifndef MyLabel
  #define MyLabel MyVersion
#endif
#ifndef SrcDir
  #define SrcDir "..\..\publish\RTTY-FT991A"
#endif
#define MyName "RTTY FT-991A Edition"
#define MyExe "RTTY-FT991A.exe"

[Setup]
; eigene Kennung, unabhängig von CWKey: beide Programme lassen sich nebeneinander installieren. Nie ändern, sonst gibt es Doppeleinträge
AppId={{B4E0B1C7-5B0F-4C0E-9B0A-2F5D6C1E7A91}
AppName={#MyName}
AppVersion={#MyLabel}
AppVerName={#MyName} {#MyLabel}
VersionInfoVersion={#MyVersion}
AppPublisher=DA6NEL
AppPublisherURL=https://github.com/da6nel/rtty-ft991a
AppSupportURL=https://github.com/da6nel/rtty-ft991a/issues
AppUpdatesURL=https://github.com/da6nel/rtty-ft991a/releases
DefaultDirName={autopf}\RTTY-FT991A
DisableProgramGroupPage=yes
LicenseFile=..\..\LICENSE
OutputDir=..\..\dist-installer
OutputBaseFilename=RTTY-FT991A-Setup
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\RTTY-Logo-1.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
; am Ende die Symbole neu einlesen lassen
ChangesAssociations=yes

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "Verknüpfung auf dem Desktop anlegen"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Excludes: "bench-*.txt"; Flags: ignoreversion recursesubdirs createallsubdirs
; Logo als eigene Datei: bei einem neuen Logo den Namen ändern, sonst zeigt Windows das alte aus dem Zwischenspeicher
Source: "..\icon.ico"; DestDir: "{app}"; DestName: "RTTY-Logo-1.ico"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyName}"; Filename: "{app}\{#MyExe}"; IconFilename: "{app}\RTTY-Logo-1.ico"
Name: "{autodesktop}\{#MyName}"; Filename: "{app}\{#MyExe}"; IconFilename: "{app}\RTTY-Logo-1.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyExe}"; Description: "RTTY FT-991A Edition starten"; Flags: nowait postinstall skipifsilent
