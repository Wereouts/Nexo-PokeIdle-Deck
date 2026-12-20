[Setup]
AppId=Nexo.PokeIdleDeck
AppName=Nexo PokeIdle Deck
AppVersion=0.3.1
AppPublisher=Nexo PokeIdle Deck
DefaultDirName={localappdata}\Programs\Nexo PokeIdle Deck
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
DisableProgramGroupPage=yes
DisableDirPage=yes
UsePreviousAppDir=no
WizardStyle=modern
SetupIconFile=..\src\Deck.Desktop\Assets\Nexo.ico
UninstallDisplayIcon={app}\PokeIdleDeck.exe
OutputDir=..\artifacts
OutputBaseFilename=Nexo-Setup-x64
Compression=lzma2/normal
SolidCompression=yes
CloseApplications=no
RestartApplications=no
SetupLogging=no

[Languages]
Name: "ptBR"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos"

[Files]
Source: "..\artifacts\setup\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\SECURITY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\setup\WebView2.exe"; Flags: dontcopy

[Icons]
Name: "{userprograms}\Nexo PokeIdle Deck"; Filename: "{app}\PokeIdleDeck.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Nexo PokeIdle Deck"; Filename: "{app}\PokeIdleDeck.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\PokeIdleDeck.exe"; Description: "Abrir o Nexo"; Flags: nowait postinstall skipifsilent

[Code]
function HasRuntime(Root: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

function WebViewReady: Boolean;
begin
  Result := HasRuntime(HKLM32) or HasRuntime(HKCU32);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\portable.flag')) then
  begin
    Result := 'Esta pasta contém uma versão portátil. Mova a versão portátil para outra pasta antes de instalar.';
    Exit;
  end;
  if WebViewReady then
  begin
    Log('WebView2 OK');
    Exit;
  end;
  WizardForm.PreparingLabel.Caption := 'Instalando o Microsoft Edge WebView2. Mantenha a conexão com a internet.';
  ExtractTemporaryFile('WebView2.exe');
  if not Exec(ExpandConstant('{tmp}\WebView2.exe'), '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, Code) or not WebViewReady then
    Result := 'Não foi possível instalar o Microsoft Edge WebView2. Verifique a internet e tente novamente. Código ' + IntToStr(Code);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Value: String;
begin
  if Step = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PokeIdleDeck', Value) then
      if CompareText(Value, ExpandConstant('"{app}\PokeIdleDeck.exe"')) = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PokeIdleDeck');
end;
