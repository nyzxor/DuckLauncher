; Duck Launcher + LarpCity + VODKA + Duck Trainer (Inno Setup 7).
; Build with build.ps1 (it stages the files and the artwork first), or ISCC DuckLauncher.iss once stage\ exists.
; The game itself is not in the package: the wizard asks for game_scarlett_master.exe and does not go on without it.
;
; Command line, for unattended installs and tests:
;   /GAME="<...>\game_scarlett_master.exe"   the game (required with /SILENT)
;   /PORTS="<folder>"                        root of both ports (default: %LOCALAPPDATA%\HZDuck\ports)
;   /GPU=nvidia|amd                          LarpCity package only
;   /PORT=larp|vodka                         initial profile

#define AppName "Duck Launcher"
#define AppVersion "2.4.1"
#define LarpVersion "v1.3.1"
#define VodkaVersion "v0.7.4"
#define GameExe "game_scarlett_master.exe"
#define Run ".."
#define Larp "stage\larp\Larp"
#define LarpAmd "stage\larp-amd\Larp"
#define Vodka "stage\vodka"
#define ThirdParty "..\licencas"

[Setup]
#ifdef SmokeTest
AppId=DuckLauncherSetupTest
Uninstallable=no
UsePreviousAppDir=no
CloseApplications=no
#else
AppId={{6B7C1D0E-3F5A-4E0B-9C41-D0C4A7E52A20}
AppMutex=DuckLauncher2
UsePreviousAppDir=yes
SignTool=duck
SignedUninstaller=yes
#endif
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Slyvok & Yoshi
VersionInfoCompany=Slyvok & Yoshi
VersionInfoCopyright=Slyvok & Yoshi DuckLauncher
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription={#AppName} {#AppVersion} · LarpCity {#LarpVersion} + VODKA {#VodkaVersion}
; the launcher keeps its settings, log and save backups next to itself: a folder the player can write to, no admin
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Duck Launcher
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=no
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
; the two Larp packages are nearly the same files: a dictionary that spans one of them (about 235 MB) lets the
; second be stored as references to the first
LZMADictionarySize=262144
LZMANumBlockThreads=1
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
ptbr.WelcomeLabel2=Dois ports no mesmo launcher:%n%n   •  LarpCity {#LarpVersion} para NVIDIA ou AMD%n   •  VODKA {#VodkaVersion} para Windows%n   •  Duck Trainer nos dois perfis%n%nEscolha qual perfil abrir primeiro. Cada um tem seus próprios saves, opções e cache.%n%nFeche o launcher e o jogo. Você vai precisar do arquivo {#GameExe} da sua cópia.
ptbr.FinishedHeadingLabel=Tudo pronto
ptbr.FinishedLabel=Use as abas LarpCity e VODKA para trocar de perfil com o jogo fechado.%n%nNo primeiro uso do VODKA, clique em Preparar para baixar os componentes pela internet. Depois, clique em Jogar.%n%nCada port compila seus próprios shaders. Deixe a primeira compilação terminar.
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
; Include only Duck Trainer, even if other files are added to stage after build.ps1.
Source: "stage\shvi\shvi_core.dll"; DestDir: "{app}\profile\shvi"; Flags: ignoreversion
Source: "stage\shvi\plugins\duck_trainer.asi"; DestDir: "{app}\profile\shvi\plugins"; Flags: ignoreversion
Source: "stage\shvi\natives\1794606036.json"; DestDir: "{app}\profile\shvi\natives"; Flags: ignoreversion
Source: "stage\shvi\trainer_vehicle_catalog.txt"; DestDir: "{app}\profile\shvi"; Flags: ignoreversion
Source: "stage\shvi\trainer_vehicle_presets.txt"; DestDir: "{app}\profile\shvi"; Flags: ignoreversion
Source: "stage\shvi\duck_trainer.cfg"; DestDir: "{app}\profile\shvi"; Flags: onlyifdoesntexist uninsneveruninstall
; LarpCity, as its official package. Saves, settings and the shader cache live in data\ and cache\ of that folder:
; nothing here writes there, and uninstalling leaves them.
; Two packages come along, the NVIDIA one and the AMD Radeon one; the "Seu PC" page picks by the card (UseAmd).
Source: "{#Larp}\*"; DestDir: "{code:LarpDir}"; Excludes: "options.ini,mods\*,*.asi,*.asi.off,*.dll.off"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: not UseAmd
Source: "{#Larp}\options.ini"; DestDir: "{code:LarpDir}"; Flags: onlyifdoesntexist uninsneveruninstall; Check: not UseAmd
Source: "{#LarpAmd}\*"; DestDir: "{code:LarpDir}"; Excludes: "options.ini,mods\*,*.asi,*.asi.off,*.dll.off"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: UseAmd
Source: "{#LarpAmd}\options.ini"; DestDir: "{code:LarpDir}"; Flags: onlyifdoesntexist uninsneveruninstall; Check: UseAmd
; Official portable ZIP. The launcher provisions graphics components on first use.
Source: "{#Vodka}\LICENSE"; DestDir: "{app}\licencas"; DestName: "VODKA-GPL-3.0.txt"; Flags: ignoreversion
Source: "{#Vodka}\*"; DestDir: "{code:VodkaDir}"; Excludes: "mods\*,*.asi,*.asi.off,*.dll.off"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: InstallVodka
; reads the card, processor and memory for the "Seu PC" page (run from the temporary folder, not installed)
Source: "pcinfo.ps1"; Flags: dontcopy

#ifndef SmokeTest
[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\DuckLauncher.exe"; WorkingDir: "{app}"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent
#endif

[UninstallDelete]
Type: files; Name: "{app}\duck-setup.ini"

[Code]
var
  GamePage: TInputFileWizardPage;
  PortPage: TInputOptionWizardPage;
  ProfileDir: String;
  GameState: TNewStaticText;
  // the "Seu PC" page: what was read from this PC, the package picked and how the game should run
  PcPage: TWizardPage;
  PcGpu, PcVendor, PcCpu: String;
  PcVramMb, PcRamGb, PcCores: Integer;
  RbNvidia, RbAmd: TNewRadioButton;

// The AMD Radeon package is the one to install (else the NVIDIA one).
function UseAmd: Boolean;
begin
  Result := (RbAmd <> nil) and RbAmd.Checked;
end;

function PortsDir: String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandConstant('{param:PORTS|{localappdata}\HZDuck\ports}'));
end;

function LarpDir(Param: String): String;
begin
  Result := AddBackslash(PortsDir) + 'larp-{#LarpVersion}';
  if UseAmd then Result := Result + '-amd';
end;

function VodkaDir(Param: String): String;
begin
  Result := AddBackslash(PortsDir) + 'vodka-{#VodkaVersion}';
end;

// Read the launcher's flat key=value file without writing to it.
function ProfileValue(const Key: String): String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  if LoadStringsFromFile(AddBackslash(WizardDirValue) + 'duck-launcher2.ini', Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      if Pos(Key + '=', Lines[I]) = 1 then
        Result := Trim(Copy(Lines[I], Length(Key) + 2, MaxInt));
end;

// A different VODKA already in use must be migrated by the launcher. Do not
// occupy its update destination with an empty profile before that migration.
function InstallVodka: Boolean;
var
  Previous: String;
begin
  Previous := ProfileValue('vodka_folder');
  Result := (Previous = '') or (CompareText(RemoveBackslashUnlessRoot(Previous), VodkaDir('')) = 0)
    or not FileExists(AddBackslash(Previous) + 'vodka.exe');
end;

procedure SelectInitialProfile;
var
  Requested: String;
begin
  if ProfileDir = WizardDirValue then Exit;
  ProfileDir := WizardDirValue;
  Requested := Lowercase(ExpandConstant('{param:PORT|}'));
  if Requested = '' then Requested := ProfileValue('port');
  if Requested = 'vodka' then PortPage.SelectedValueIndex := 1
  else PortPage.SelectedValueIndex := 0;
end;

function InitialPort: String;
begin
  if PortPage.SelectedValueIndex = 1 then Result := 'vodka' else Result := 'larp';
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
  F := ProfileValue('game');
  if (F <> '') and FileExists(AddBackslash(F) + '{#GameExe}') then
  begin
    Result := AddBackslash(F) + '{#GameExe}';
    Exit;
  end;
  if LoadStringsFromFile(AddBackslash(LarpDir('')) + 'game-dir.txt', Lines) and (GetArrayLength(Lines) > 0) then
  begin
    F := AddBackslash(Trim(Lines[0])) + '{#GameExe}';
    if FileExists(F) then Result := F;
  end;
end;

// card, processor and memory, by pcinfo.ps1 (key=value lines); what it cannot read stays empty or zero
procedure ReadPc;
var
  Lines: TArrayOfString;
  I, P, Code: Integer;
  Key, Value, Script, OutFile: String;
begin
  PcGpu := ''; PcVendor := 'other'; PcCpu := ''; PcVramMb := 0; PcRamGb := 0; PcCores := 0;
  try
    ExtractTemporaryFile('pcinfo.ps1');
    Script := ExpandConstant('{tmp}\pcinfo.ps1');
    OutFile := ExpandConstant('{tmp}\pc.txt');
    if Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -ExecutionPolicy Bypass -File "' + Script + '" -Out "' + OutFile + '"', '', SW_HIDE, ewWaitUntilTerminated, Code)
       and LoadStringsFromFile(OutFile, Lines) then
      for I := 0 to GetArrayLength(Lines) - 1 do
      begin
        P := Pos('=', Lines[I]);
        if P = 0 then Continue;
        Key := Copy(Lines[I], 1, P - 1);
        Value := Trim(Copy(Lines[I], P + 1, Length(Lines[I])));
        if Key = 'gpu' then PcGpu := Value
        else if Key = 'vendor' then PcVendor := Value
        else if Key = 'cpu' then PcCpu := Value
        else if Key = 'vram_mb' then PcVramMb := StrToIntDef(Value, 0)
        else if Key = 'ram_gb' then PcRamGb := StrToIntDef(Value, 0)
        else if Key = 'cores' then PcCores := StrToIntDef(Value, 0);
      end;
  except
  end;
end;

// How the game should run here: 0 no dedicated NVIDIA / AMD card, 1 below what is recommended, 2 reasonable, 3 well,
// 4 very well. An estimate from the card's memory and the PC's, calibrated on the PCs measured so far (README).
function PcLevel: Integer;
begin
  if (PcVendor <> 'nvidia') and (PcVendor <> 'amd') then Result := 0
  else if PcVramMb < 6000 then Result := 1
  else if PcVramMb < 10000 then Result := 2
  else if PcVramMb < 20000 then Result := 3
  else Result := 4;
  if (Result > 1) and (PcRamGb > 0) and (PcRamGb < 15) then Result := 1
  else if (Result > 2) and (PcRamGb > 0) and (PcRamGb < 24) then Result := 2;
end;

function PcVerdict(Level: Integer): String;
begin
  case Level of
    0: Result := 'Sem placa NVIDIA ou AMD dedicada';
    1: Result := 'Abaixo do recomendado';
    2: Result := 'Deve rodar de forma razoável';
    3: Result := 'Deve rodar bem';
  else
    Result := 'Deve rodar muito bem';
  end;
end;

function PcReason(Level: Integer): String;
begin
  case Level of
    0: Result := 'O LarpCity precisa de uma placa NVIDIA ou AMD Radeon dedicada. Neste PC o jogo provavelmente não abre.';
    1: Result := 'O jogo pode ficar muito lento ou não abrir.';
    2: Result := 'Perto de 30 fps, com quedas. Use o preset Estável e a resolução do seu monitor.';
    3: Result := 'Cerca de 30 fps de base no mundo aberto, e mais na tela com a geração de quadros (preset Fluido).';
  else
    Result := 'Sobra placa: dá para usar resolução alta e geração de quadros.';
  end;
  if (PcRamGb > 0) and (PcRamGb < 15) then
    Result := Result + ' Com ' + IntToStr(PcRamGb) + ' GB de RAM falta memória: o jogo usa de 27 a 48 GB somando RAM e arquivo de paginação.'
  else if (PcRamGb > 0) and (PcRamGb < 24) then
    Result := Result + ' Com ' + IntToStr(PcRamGb) + ' GB de RAM o Windows vai depender bastante do arquivo de paginação.';
end;

function PcLabel(Top: Integer; const Text: String; Bold: Boolean): TNewStaticText;
begin
  Result := TNewStaticText.Create(PcPage);
  Result.Parent := PcPage.Surface;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.Left := 0;
  Result.Top := Top;
  Result.Width := PcPage.SurfaceWidth;
  Result.Height := ScaleY(17);
  Result.Anchors := [akLeft, akTop, akRight];
  Result.Caption := Text;
  if Bold then Result.Font.Style := [fsBold];
end;

procedure CreatePcPage;
var
  Level, Y: Integer;
  Asked, Card: String;
  Verdict, Reason: TNewStaticText;
begin
  ReadPc;
  PcPage := CreateCustomPage(wpInfoBefore, 'Seu PC', 'Escolha o pacote do LarpCity. O VODKA usa o mesmo pacote Win64 em ambos os casos.');
  Card := PcGpu;
  if Card = '' then Card := 'não identificada';
  if PcVramMb >= 1024 then Card := Card + '  ·  ' + IntToStr((PcVramMb + 512) div 1024) + ' GB';
  Y := 0;
  PcLabel(Y, 'Placa de vídeo:  ' + Card, False); Y := Y + ScaleY(20);
  if PcCpu <> '' then begin PcLabel(Y, 'Processador:  ' + PcCpu, False); Y := Y + ScaleY(20); end;
  if PcRamGb > 0 then begin PcLabel(Y, 'Memória RAM:  ' + IntToStr(PcRamGb) + ' GB', False); Y := Y + ScaleY(20); end;

  Y := Y + ScaleY(12);
  PcLabel(Y, 'Pacote do LarpCity {#LarpVersion}:', True); Y := Y + ScaleY(22);
  RbNvidia := TNewRadioButton.Create(PcPage);
  RbNvidia.Parent := PcPage.Surface;
  RbNvidia.Left := 0; RbNvidia.Top := Y; RbNvidia.Width := PcPage.SurfaceWidth; RbNvidia.Height := ScaleY(19);
  RbNvidia.Caption := 'NVIDIA GeForce  (DLSS)';
  Y := Y + ScaleY(22);
  RbAmd := TNewRadioButton.Create(PcPage);
  RbAmd.Parent := PcPage.Surface;
  RbAmd.Left := 0; RbAmd.Top := Y; RbAmd.Width := PcPage.SurfaceWidth; RbAmd.Height := ScaleY(19);
  RbAmd.Caption := 'AMD Radeon  (FSR)';
  Y := Y + ScaleY(22);
  // /GPU=nvidia or /GPU=amd on the command line wins over the card found
  Asked := Lowercase(ExpandConstant('{param:GPU|}'));
  if Asked = '' then Asked := PcVendor;
  if Asked = 'amd' then
  begin
    RbAmd.Checked := True;
    if PcVendor = 'amd' then RbAmd.Caption := RbAmd.Caption + '   ·  o da sua placa';
  end
  else
  begin
    RbNvidia.Checked := True;
    if PcVendor = 'nvidia' then RbNvidia.Caption := RbNvidia.Caption + '   ·  o da sua placa';
  end;

  Level := PcLevel;
  Y := Y + ScaleY(12);
  Verdict := PcLabel(Y, PcVerdict(Level), True);
  Verdict.Font.Size := Verdict.Font.Size + 3;
  Verdict.Height := ScaleY(24);
  Verdict.StyleElements := [seClient, seBorder];
  if Level >= 3 then Verdict.Font.Color := $7AE29B        // green (BGR)
  else if Level = 2 then Verdict.Font.Color := $57C8FF    // amber
  else Verdict.Font.Color := $B16FFF;                     // pink
  Y := Y + ScaleY(28);
  Reason := PcLabel(Y, PcReason(Level), False);
  Reason.Height := ScaleY(48);
  Y := Y + ScaleY(52);
  PcLabel(Y, 'É uma estimativa, a partir das medições de outros PCs. Você pode continuar de qualquer forma.', False).Height := ScaleY(32);
end;

procedure InitializeWizard;
begin
  CreatePcPage;
  GamePage := CreateInputFilePage(PcPage.ID, CustomMessage('GameCaption'), CustomMessage('GameDescription'), CustomMessage('GameSub'));
  GamePage.Add(CustomMessage('GameField'), CustomMessage('GameFilter'), '.exe');
  GamePage.Values[0] := KnownGame;
  PortPage := CreateInputOptionPage(wpSelectDir, 'Perfil inicial',
    'Qual port você quer abrir primeiro?',
    'Os dois ficam disponíveis no launcher. Você pode trocar de aba com o jogo fechado.' + #13#10#13#10 +
    'Os saves ficam separados. Para copiar o progresso de um perfil para outro, use a página Saves.', True, False);
  PortPage.Add('LarpCity {#LarpVersion}   ·   pacote selecionado em Seu PC');
  PortPage.Add('VODKA {#VodkaVersion}   ·   precisa de internet no primeiro uso');
  SelectInitialProfile;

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
  if CurPageID = wpSelectDir then SelectInitialProfile;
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

function PackageName: String;
begin
  if UseAmd then Result := 'Pacote AMD Radeon' else Result := 'Pacote NVIDIA';
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo + NewLine + NewLine
    + CustomMessage('LarpReady') + NewLine + Space + LarpDir('') + NewLine + Space + PackageName + NewLine + NewLine;
  if InstallVodka then
    Result := Result + 'VODKA {#VodkaVersion}:' + NewLine + Space + VodkaDir('') + NewLine
  else
    Result := Result + 'VODKA · manter perfil atual:' + NewLine + Space + ProfileValue('vodka_folder') + NewLine;
  if InitialPort = 'vodka' then Result := Result + NewLine + 'Perfil inicial: VODKA'
  else Result := Result + NewLine + 'Perfil inicial: LarpCity';
  Result := Result + NewLine + NewLine + CustomMessage('GameReady') + NewLine + Space + GameFile(GamePage.Values[0]);
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Folder: String;
  Lines: TArrayOfString;
begin
  if CurStep <> ssPostInstall then Exit;
  Folder := ExtractFileDir(GameFile(GamePage.Values[0]));
  // Imported once. The launcher retains existing profile paths with saves.
  SetArrayLength(Lines, 4);
  Lines[0] := 'game=' + Folder;
  Lines[1] := 'larp_folder=' + LarpDir('');
  Lines[2] := 'port=' + InitialPort;
  if InstallVodka then Lines[3] := 'vodka_folder=' + VodkaDir('')
  else Lines[3] := 'vodka_folder=' + ProfileValue('vodka_folder');
  if not SaveStringsToUTF8FileWithoutBOM(ExpandConstant('{app}\duck-setup.ini'), Lines, False) then
    RaiseException('Não foi possível gravar a configuração inicial do Duck Launcher.');
  // and Larp's own series-x.cmd reads the game folder from here
  SetArrayLength(Lines, 1);
  Lines[0] := Folder;
  if not SaveStringsToUTF8FileWithoutBOM(AddBackslash(LarpDir('')) + 'game-dir.txt', Lines, False) then
    Log('game-dir.txt not written');
end;
