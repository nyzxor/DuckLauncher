; Duck Launcher 2.0 + LarpCity v1.2.4 + Duck Trainer: installer (Inno Setup 7).
; Build with build.ps1 (it stages the files and the artwork first), or ISCC DuckLauncher.iss once stage\ exists.
; The game itself is not in the package: the wizard asks for game_scarlett_master.exe and does not go on without it.
;
; Command line, for unattended installs and tests:
;   /GAME="<...>\game_scarlett_master.exe"   the game (required with /SILENT)
;   /PORTS="<folder>"                        where Larp goes (default: %LOCALAPPDATA%\HZDuck\ports)

#define AppName "Duck Launcher"
#define AppVersion "2.1.2"
#define LarpVersion "v1.2.4"
#define GameExe "game_scarlett_master.exe"
#define Run ".."
#define Larp "stage\larp\Larp"
#define ThirdParty "..\licencas"

[Setup]
AppId={{6B7C1D0E-3F5A-4E0B-9C41-D0C4A7E52A20}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Slyvok & Yoshi
VersionInfoCompany=Slyvok & Yoshi
VersionInfoCopyright=Slyvok & Yoshi DuckLauncher
; signed as "Slyvok & Yoshi DuckLauncher" (sign.ps1; build.ps1 passes the tool as /Sduck=...): Setup and the uninstaller
SignTool=duck
SignedUninstaller=yes
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription={#AppName} {#AppVersion} + LarpCity {#LarpVersion}
; the launcher keeps its settings, log and save backups next to itself: a folder the player can write to, no admin
PrivilegesRequired=lowest
; the launcher's own single-instance mutex: Setup and Uninstall ask to close it first
AppMutex=DuckLauncher2
DefaultDirName={localappdata}\Programs\Duck Launcher
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=no
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=output
OutputBaseFilename=DuckLauncher-{#AppVersion}-Setup
SetupIconFile={#Run}\launcher-src\logo.ico
UninstallDisplayIcon={app}\DuckLauncher.exe
UninstallDisplayName={#AppName} {#AppVersion}
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
InfoBeforeFile=creditos.txt
ShowLanguageDialog=no
; the look: dark, no bevels, artwork behind every page
WizardStyle=modern dark hidebevels includetitlebar
WizardSizePercent=120
WizardBackColor=#0B0714
WizardBackImageFile=art\back.png
WizardImageFile=art\side.png
WizardSmallImageFile=art\small.png

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Messages]
ptbr.WelcomeLabel1=Duck Launcher {#AppVersion}
ptbr.WelcomeLabel2=Isto instala no seu computador:%n%n   •  Duck Launcher {#AppVersion}%n   •  LarpCity {#LarpVersion} (Windows / NVIDIA)%n   •  Duck Trainer (F4, ou LB + RB no controle)%n%nO jogo não vem junto. No próximo passo você aponta o arquivo {#GameExe} da sua cópia, e sem ele a instalação não continua.%n%nFeche o jogo e o launcher antes de continuar.
ptbr.FinishedHeadingLabel=Tudo pronto
ptbr.FinishedLabel=O Duck Launcher foi instalado.%n%nNa primeira vez que o jogo abrir, o Larp monta o cache de shaders inteiro: deixe terminar uma vez, as próximas aberturas são rápidas.
ptbr.ClickFinish=Clique em Concluir para sair.

[CustomMessages]
ptbr.GameCaption=Onde está o jogo
ptbr.GameDescription=Aponte o {#GameExe} da sua cópia do jogo.
ptbr.GameSub=Ele fica dentro da pasta do jogo (a que tem o {#GameExe} e as pastas de dados). Clique em Procurar, escolha o arquivo e depois em Avançar.
ptbr.GameField=Arquivo &{#GameExe}:
ptbr.GameFilter=Jogo ({#GameExe})|{#GameExe}
ptbr.GameEmpty=Escolha o arquivo {#GameExe} para continuar.
ptbr.GameWrongName=O arquivo precisa ser o {#GameExe}. Você escolheu: %1
ptbr.GameMissing=Não achei este arquivo: %1
ptbr.GameNotInFolder=Esta pasta não tem o {#GameExe}: %1
ptbr.GameFound=Jogo encontrado  ·  %1 MB  ·  pasta: %2
ptbr.GameReady=Jogo:
ptbr.LarpReady=LarpCity {#LarpVersion}:
ptbr.DesktopIcon=Criar um atalho na Área de Trabalho
ptbr.RunNow=Abrir o Duck Launcher

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"

[Files]
Source: "stage\DuckLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "creditos.txt"; DestDir: "{app}"; DestName: "CREDITOS.txt"; Flags: ignoreversion
Source: "{#ThirdParty}\MinHook-LICENSE.txt"; DestDir: "{app}\licencas"; DestName: "MinHook-LICENSE.txt"; Flags: ignoreversion
Source: "{#ThirdParty}\gta6-mod-sdk-LICENSE.txt"; DestDir: "{app}\licencas"; DestName: "gta6-mod-sdk-LICENSE.txt"; Flags: ignoreversion
Source: "{#ThirdParty}\GTA-VI-RPC-LICENSE.txt"; DestDir: "{app}\licencas"; DestName: "GTA-VI-RPC-LICENSE.txt"; Flags: ignoreversion
Source: "{#Larp}\LICENSE.txt"; DestDir: "{app}\licencas"; DestName: "LarpCity-GPL-3.0.txt"; Flags: ignoreversion
; the Duck Trainer: the launcher copies these into %LOCALAPPDATA%\larp\duck-shvi when the game first opens
Source: "stage\shvi\*"; DestDir: "{app}\profile\shvi"; Flags: ignoreversion recursesubdirs createallsubdirs
; LarpCity, as its official package. Saves, settings and the shader cache live in data\ and cache\ of that folder:
; nothing here writes there, and uninstalling leaves them.
Source: "{#Larp}\*"; DestDir: "{code:LarpDir}"; Excludes: "options.ini"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Larp}\options.ini"; DestDir: "{code:LarpDir}"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\duck-setup.ini"

[Code]
var
  GamePage: TInputFileWizardPage;
  GameState: TNewStaticText;

function PortsDir: String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandConstant('{param:PORTS|{localappdata}\HZDuck\ports}'));
end;

function LarpDir(Param: String): String;
begin
  Result := AddBackslash(PortsDir) + 'larp-{#LarpVersion}';
end;

// What was typed or picked, as the path of the game's exe: a folder that has the game in it counts too.
function GameFile(const Typed: String): String;
begin
  Result := RemoveQuotes(Trim(Typed));
  if (Result <> '') and DirExists(Result) and FileExists(AddBackslash(Result) + '{#GameExe}') then
    Result := AddBackslash(Result) + '{#GameExe}';
end;

// Empty when the game is there; otherwise what is wrong, to show the player.
function GameProblem(const Typed: String): String;
var
  F: String;
begin
  F := GameFile(Typed);
  Result := '';
  if F = '' then
    Result := CustomMessage('GameEmpty')
  else if DirExists(F) then
    Result := FmtMessage(CustomMessage('GameNotInFolder'), [F])
  else if CompareText(ExtractFileName(F), '{#GameExe}') <> 0 then
    Result := FmtMessage(CustomMessage('GameWrongName'), [ExtractFileName(F)])
  else if not FileExists(F) then
    Result := FmtMessage(CustomMessage('GameMissing'), [F]);
end;

procedure ShowGameState;
var
  Problem: String;
  Size: Int64;
begin
  Problem := GameProblem(GamePage.Values[0]);
  if Problem = '' then
  begin
    Size := 0;
    FileSize64(GameFile(GamePage.Values[0]), Size);
    GameState.Caption := FmtMessage(CustomMessage('GameFound'), [IntToStr(Size div (1024 * 1024)), ExtractFileDir(GameFile(GamePage.Values[0]))]);
    GameState.Font.Color := $7AE29B;   // green (BGR)
  end
  else
  begin
    GameState.Caption := Problem;
    GameState.Font.Color := $B16FFF;   // pink (BGR)
  end;
end;

procedure GameEdited(Sender: TObject);
begin
  ShowGameState;
end;

// The game the last install used: what this Larp folder remembers.
function KnownGame: String;
var
  Lines: TArrayOfString;
  F: String;
begin
  Result := ExpandConstant('{param:GAME|}');
  if Result <> '' then Exit;
  if LoadStringsFromFile(AddBackslash(LarpDir('')) + 'game-dir.txt', Lines) and (GetArrayLength(Lines) > 0) then
  begin
    F := AddBackslash(Trim(Lines[0])) + '{#GameExe}';
    if FileExists(F) then Result := F;
  end;
end;

procedure InitializeWizard;
begin
  GamePage := CreateInputFilePage(wpInfoBefore, CustomMessage('GameCaption'), CustomMessage('GameDescription'), CustomMessage('GameSub'));
  GamePage.Add(CustomMessage('GameField'), CustomMessage('GameFilter'), '.exe');
  GamePage.Values[0] := KnownGame;

  GameState := TNewStaticText.Create(GamePage);
  GameState.Parent := GamePage.Surface;
  GameState.AutoSize := False;
  GameState.WordWrap := True;
  GameState.Left := 0;
  GameState.Top := GamePage.Edits[0].Top + GamePage.Edits[0].Height + ScaleY(14);
  GameState.Width := GamePage.SurfaceWidth;
  GameState.Height := ScaleY(48);
  GameState.Anchors := [akLeft, akTop, akRight];
  GameState.Font.Style := [fsBold];
  GameState.StyleElements := [seClient, seBorder];   // its own colour, not the style's
  // headings in the palette of the artwork
  WizardForm.WelcomeLabel1.StyleElements := [seClient, seBorder];
  WizardForm.WelcomeLabel1.Font.Color := $8B2EFF;
  WizardForm.FinishedHeadingLabel.StyleElements := [seClient, seBorder];
  WizardForm.FinishedHeadingLabel.Font.Color := $8B2EFF;
  WizardForm.PageNameLabel.StyleElements := [seClient, seBorder];
  WizardForm.PageNameLabel.Font.Color := $6AC7FF;
  GamePage.Edits[0].OnChange := @GameEdited;
  ShowGameState;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Problem: String;
begin
  Result := True;
  if CurPageID = GamePage.ID then
  begin
    Problem := GameProblem(GamePage.Values[0]);
    if Problem <> '' then
    begin
      // (in a silent install this ends the setup: there is no installing without the game)
      SuppressibleMsgBox(Problem, mbError, MB_OK, IDOK);
      Result := False;
    end
    else
      GamePage.Values[0] := GameFile(GamePage.Values[0]);
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo + NewLine + NewLine
    + CustomMessage('LarpReady') + NewLine + Space + LarpDir('') + NewLine + NewLine
    + CustomMessage('GameReady') + NewLine + Space + GameFile(GamePage.Values[0]);
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Folder: String;
  Lines: TArrayOfString;
begin
  if CurStep <> ssPostInstall then Exit;
  Folder := ExtractFileDir(GameFile(GamePage.Values[0]));
  // the launcher takes these two on its next start and keeps every other setting it has
  SetArrayLength(Lines, 2);
  Lines[0] := 'game=' + Folder;
  Lines[1] := 'larp_folder=' + LarpDir('');
  if not SaveStringsToUTF8FileWithoutBOM(ExpandConstant('{app}\duck-setup.ini'), Lines, False) then
    Log('duck-setup.ini not written');
  // and Larp's own series-x.cmd reads the game folder from here
  SetArrayLength(Lines, 1);
  Lines[0] := Folder;
  if not SaveStringsToUTF8FileWithoutBOM(AddBackslash(LarpDir('')) + 'game-dir.txt', Lines, False) then
    Log('game-dir.txt not written');
end;
