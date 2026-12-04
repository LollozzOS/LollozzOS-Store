; LollozzOS Store - setup (Inno Setup 6)
; Compilato da GitHub Actions: ISCC /DMyAppVersion=x.y.z.w /DSourceDir=..\publish_output_full LollozzOSStore.iss

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish_output_full"
#endif

#define MyAppName "LollozzOS Store"
#define MyAppExe "LollozzOSStore.exe"
#define MyAppPublisher "LollozzOS"
#define MyAppURL "https://github.com/LollozzOS/LollozzOS-Store"

[Setup]
AppId={{7C4F2A1E-5B9D-4E3A-9F61-1A2B3C4D5E6F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Setup
DefaultDirName={autopf}\{#MyAppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=no
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
MinVersion=10.0.17763
OutputDir=..\setup_output
OutputBaseFilename=LollozzOS-Store-Setup
SetupIconFile=..\LollozzOSStore\Assets\LollozzOSStore.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
WizardStyle=modern
WizardSizePercent=110
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=force
RestartApplications=no
SetupLogging=yes
ShowLanguageDialog=no

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
it.WelcomeLabel2=Verrà installato [name/ver] in Programmi, con il collegamento nella cartella LollozzOS sul desktop e nel menu Start.%n%nLo Store resta collegato al sistema: i link dello Store di Windows si aprono con LollozzOS Store.

[Tasks]
Name: "protocollo"; Description: "Apri i link dello Store di Windows (ms-windows-store:) con LollozzOS Store"; Flags: checkedonce

[Dirs]
Name: "{commondesktop}\LollozzOS"; Flags: uninsneveruninstall

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{commondesktop}\LollozzOS\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExe}"; Comment: "Store di app e giochi LollozzOS"
Name: "{commonprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExe}"; Comment: "Store di app e giochi LollozzOS"

[Registry]
; gestore del protocollo ms-windows-store: (solo le chiavi create qui vengono tolte alla disinstallazione)
Root: HKLM; Subkey: "SOFTWARE\Classes\ms-windows-store"; ValueType: string; ValueName: ""; ValueData: "URL:ms-windows-store"; Tasks: protocollo
Root: HKLM; Subkey: "SOFTWARE\Classes\ms-windows-store"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""; Tasks: protocollo
Root: HKLM; Subkey: "SOFTWARE\Classes\ms-windows-store\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExe}"",0"; Flags: uninsdeletekey; Tasks: protocollo
Root: HKLM; Subkey: "SOFTWARE\Classes\ms-windows-store\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExe}"" ""%1"""; Flags: uninsdeletekey; Tasks: protocollo
; registrazione dell'app (Apri con / Programmi predefiniti)
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{#MyAppExe}"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExe}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{#MyAppExe}"; ValueType: string; ValueName: "Path"; ValueData: "{app}"
Root: HKLM; Subkey: "SOFTWARE\LollozzOS\Store"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SOFTWARE\LollozzOS\Store"; ValueType: string; ValueName: "Version"; ValueData: "{#MyAppVersion}"

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "Avvia LollozzOS Store"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
const
  UninstKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{7C4F2A1E-5B9D-4E3A-9F61-1A2B3C4D5E6F}_is1';

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    { in "App installate" compare come app di sistema: niente pulsante Disinstalla }
    RegWriteDWordValue(HKLM64, UninstKey, 'NoRemove', 1);
    RegWriteDWordValue(HKLM64, UninstKey, 'NoModify', 1);
    RegWriteDWordValue(HKLM64, UninstKey, 'NoRepair', 1);
  end;
end;
