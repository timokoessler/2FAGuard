#define MyAppName "2FAGuard"
#define MyAppPublisher "Timo Kössler"
#define MyAppURL "https://2faguard.app"

#ifndef MyAppVersion
  #error MyAppVersion is not defined, build with /DMyAppVersion=x.y.z
#endif

; Build with /DArch=arm64 for the ARM64 installer (default: x64)
#ifndef Arch
  #define Arch "x64"
#endif

#if Arch == "arm64"
  #define ArchSuffix "-arm64"
#else
  #define ArchSuffix ""
#endif

#define MyAppExeName "2FAGuard.exe"
#define OutputFileName "2FAGuard-Installer-" + MyAppVersion + ArchSuffix

#include "CodeDependencies.iss"

[Setup]
AppId={{E975C7D9-79F6-47D9-9597-014331FC3C0F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=.\bin\_build\{#Arch}\installer
OutputBaseFilename={#OutputFileName}
SetupIconFile=..\Guard.WPF\totp.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dynamic windows11
SetupArchitecture=x64
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
UninstallDisplayIcon={app}\{#MyAppExeName}
AppCopyright=Timo Kössler and Open Source Contributors
MinVersion=10.0.17763
ShowLanguageDialog=auto
DisableReadyPage=yes
UsePreviousTasks=yes
DisableFinishedPage=yes
PrivilegesRequiredOverridesAllowed=dialog
SignTool=mysigntool sign /sha1 43E9DD4D4A06853CBB521EA35E5F337EDB0DBCCD /t $qhttp://time.certum.pl/$q /fd sha256 /d $q2FAGuard Installer$q /du $qhttps://2faguard.app$q $f
SignedUninstaller=yes
SignToolRetryCount=0
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "slovenian"; MessagesFile: "compiler:Languages\Slovenian.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "chinesetraditional"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"
// Unofficial translations
// Download: https://jrsoftware.org/files/istrans/
Name: "greek"; MessagesFile: "compiler:Languages\Greek.isl"
Name: "tatar"; MessagesFile: "compiler:Languages\Tatar.isl"
Name: "estonian"; MessagesFile: "compiler:Languages\Estonian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}";

[Files]
Source: ".\bin\_build\{#Arch}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Lists the app under default apps in the Windows settings
Root: HKA; Subkey: "Software\Classes\2FAGuard.otpauth"; ValueType: string; ValueData: "URL:otpauth"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\2FAGuard.otpauth"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\2FAGuard.otpauth\DefaultIcon"; ValueType: string; ValueData: "{app}\{#MyAppExeName},0"
Root: HKA; Subkey: "Software\Classes\2FAGuard.otpauth\shell\open\command"; ValueType: string; ValueData: """{app}\{#MyAppExeName}"" ""%1"""
Root: HKA; Subkey: "Software\2FAGuard"; Flags: uninsdeletekeyifempty
Root: HKA; Subkey: "Software\2FAGuard\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "{#MyAppName}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\2FAGuard\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "{#MyAppName}"
Root: HKA; Subkey: "Software\2FAGuard\Capabilities\URLAssociations"; ValueType: string; ValueName: "otpauth"; ValueData: "2FAGuard.otpauth"
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: "Software\2FAGuard\Capabilities"; Flags: uninsdeletevalue
; Handles links without the user having to choose a default app
Root: HKA; Subkey: "Software\Classes\otpauth";ValueType: string; ValueData: "URL:otpauth"; Check: CanRegisterOtpAuth
Root: HKA; Subkey: "Software\Classes\otpauth"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""; Check: CanRegisterOtpAuth
Root: HKA; Subkey: "Software\Classes\otpauth\shell\open\command"; ValueType: string; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Check: CanRegisterOtpAuth

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall; Parameters: setup; Check: LaunchChecked

[Code]
function CmdLineParamExists(const Value: string): Boolean;
var
  I: Integer;  
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Value) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function IsOwnOtpAuthHandler(const RootKey: Integer; const SubKey: string): Boolean;
var
  Command: string;
begin
  Result := RegQueryStringValue(RootKey, SubKey + '\shell\open\command', '', Command)
    and (Pos(Lowercase(ExpandConstant('{app}\{#MyAppExeName}')), Lowercase(Command)) > 0);
end;

// Remembered, so that updates do not register it either
function SkipOtpAuth: Boolean;
begin
  Result := CmdLineParamExists('/SKIPURLHANDLER') or (GetPreviousData('SkipOtpAuth', '') = '1');
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  if SkipOtpAuth then
    SetPreviousData(PreviousDataKey, 'SkipOtpAuth', '1');
end;

// Do not take over the handler of another app
function CanRegisterOtpAuth: Boolean;
begin
  Result := not SkipOtpAuth
    and (not RegKeyExists(HKCR, 'otpauth\shell\open\command')
      or IsOwnOtpAuthHandler(HKCR, 'otpauth'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usUninstall) and IsOwnOtpAuthHandler(HKA, 'Software\Classes\otpauth') then
    RegDeleteKeyIncludingSubkeys(HKA, 'Software\Classes\otpauth');
end;

function InitializeSetup: Boolean;
begin
  if not CmdLineParamExists('/SKIPVCPPINSTALL') then
    Dependency_AddVC2015To2022;
  Result := True;
end;
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall)
  else
    WizardForm.NextButton.Caption := SetupMessage(msgButtonNext);
end;

function LaunchChecked: Boolean;
begin
  Result := not CmdLineParamExists('/NOSTART');
end;
