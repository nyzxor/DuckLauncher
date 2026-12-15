# Windows PowerShell -STA, after build.ps1. Same wizard and payload, no registration,
# shortcuts, program start, mutex or Restart Manager against an existing installation.
param([string]$Preview, [switch]$Download)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('Duck QA ' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $PSScriptRoot 'stage'
$version = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\DuckLauncher.iss"), '(?m)^#define VodkaVersion "(v\d+\.\d+\.\d+)"').Groups[1].Value
if (!$version) { throw 'VodkaVersion ausente' }
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$script:checks = 0
function Check($ok, $message) {
    if (!$ok) { throw "Falhou: $message" }
    $script:checks++
    "ok: $message"
}
function Install([string]$dir, [string]$port, [string]$gameFile) {
    $log = "$dir\setup.log"
    $opts = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',
              "/DIR=`"$dir\app`"","/PORTS=`"$dir\perfis`"","/LOG=`"$log`"")
    if ($gameFile) { $opts += "/GAME=`"$gameFile`"" }
    if ($port) { $opts += "/PORT=$port" }
    $p = Start-Process -FilePath "$root\Smoke.exe" -ArgumentList $opts -Wait -PassThru
    if ($p.ExitCode -ne 0 -and $gameFile -ne 'invalido') {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 20 | Out-Host }
        throw "Instalacao falhou: $($p.ExitCode)"
    }
    $p.ExitCode
}
function T($name) { $asm.GetType("DuckLauncher2.$name",$true) }
function Field($name) { (T MainWindow).GetField($name,$flags).GetValue($w) }
function LoadConfig($dir) {
    foreach ($pair in @{Dir="$dir\app";Local="$dir\local";ConfigFile="$dir\app\duck-launcher2.ini";LegacyConfig="$dir\app\duck-launcher.ini";
        Ports="$dir\perfis";LogFile="$dir\app\test.log";TrainerSource="$dir\app\profile\shvi";TrainerRoot="$dir\trainer"}.GetEnumerator()) {
        (T Paths).GetField($pair.Key,$flags).SetValue($null,$pair.Value.PSObject.BaseObject)
    }
    (T Config).GetMethod('Load',$flags).Invoke($null,$null)
}
function Render($path) {
    # The screenshot is public: replace the Windows username and the random QA directory.
    (Field cardFolders).Value.Text = 'GTAVI'
    (Field cardFolders).Note.Text = "Jogo: D:\Jogos\GTAVI`nVODKA: D:\Duck\ports\vodka-$version"
    (T MainWindow).GetMethod('RefreshOnline',$flags).Invoke($w,$null)
    $frame = Field frame
    $frame.Measure([Windows.Size]::new(1220,800))
    $frame.Arrange([Windows.Rect]::new(0,0,1220,800))
    $frame.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new(1220,800,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($frame)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $output = [IO.File]::Create($path)
    try { $encoder.Save($output) } finally { $output.Dispose() }
}
try {
    New-Item -ItemType Directory "$root\jogo","$root\invalid" | Out-Null
    $game = "$root\jogo\game_scarlett_master.exe"
    [IO.File]::WriteAllText($game,'test fixture')
    & "$env:ProgramFiles\Inno Setup 7\ISCC.exe" /Q /DSmokeTest /NC "/O$root" /FSmoke "$PSScriptRoot\DuckLauncher.iss"
    if ($LASTEXITCODE) { throw 'Falhou a compilacao de teste' }
    Check ((Install "$root\invalid" 'larp' 'invalido') -ne 0 -and !(Test-Path "$root\invalid\app\DuckLauncher.exe")) 'jogo invalido bloqueia a instalacao'
    Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
    $asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$stage\DuckLauncher.exe"))
    $app = [Windows.Application]::new()
    $app.Resources.MergedDictionaries.Add([Windows.Markup.XamlReader]::Load($asm.GetManifestResourceStream('DuckLauncher2.Theme.xaml')))
    $ctor = (T LarpInstall).GetConstructor([type[]]@([string],[bool]))
    foreach ($scenario in 'limpo','local') {
        $dir = "$root\$scenario"
        New-Item -ItemType Directory $dir | Out-Null
        $existing = $scenario -eq 'local'
        $city = "$dir\perfis\pasta personalizada"
        $vodka = "$dir\perfis\vodka-$version"
        if ($existing) {
            New-Item -ItemType Directory "$city\bin" -Force | Out-Null
            [IO.File]::WriteAllText("$city\bin\larp.exe",'fixture')
            [IO.File]::WriteAllText("$city\BUILD.txt",'LarpCity v1.3.1 - Windows AMD (FULL)')
            [IO.File]::WriteAllText("$city\game-dir.txt",'D:\Jogo antigo')
        }
        # Even an explicit /PORT=larp must fall back on a clean PC.
        [void](Install $dir 'larp' $game)
        $setup = Get-Content -LiteralPath "$dir\app\duck-setup.ini" -Encoding UTF8
        $expectedPort = if ($existing) { 'larp' } else { 'vodka' }
        Check ($setup -contains "port=$expectedPort" -and [bool]($setup -match '^larp_folder=') -eq $existing) "$scenario - perfil inicial do instalador: $expectedPort"
        Check ((Get-FileHash "$dir\app\DuckLauncher.exe").Hash -eq (Get-FileHash "$stage\DuckLauncher.exe").Hash) "$scenario - launcher assinado do stage"
        Check ((Get-FileHash "$vodka\vodka.exe").Hash -eq (Get-FileHash "$stage\vodka\vodka.exe").Hash) "$scenario - VODKA Win64 oficial"
        Check (@(Get-ChildItem -LiteralPath "$dir\perfis" -Directory).Count -eq (1 + [int]$existing) -and
            @(Get-ChildItem -LiteralPath $dir -File -Recurse -Filter 'larp.exe').Count -eq [int]$existing) "$scenario - nenhuma copia do LarpCity instalada"
        $plugins = @(Get-ChildItem -LiteralPath "$dir\app","$dir\perfis" -File -Recurse -Force | Where-Object {
            $_.FullName -match '\\(mods|plugins)\\|\.asi$|\.(dll|asi)\.off$'
        })
        Check ($plugins.Count -eq 1 -and $plugins[0].FullName -eq "$dir\app\profile\shvi\plugins\duck_trainer.asi") "$scenario - apenas o Duck Trainer como plugin"
        Check (!(Test-Path "$dir\app\duck-launcher2.ini") -and !(Test-Path "$dir\app\duck-phone") -and !(Test-Path "$dir\app\save-backups") -and !(Test-Path "$vodka\data")) "$scenario - sem dados pessoais"
        $cfg = LoadConfig $dir
        $expectedCity = if ($existing) { $city } else { '' }
        Check ($cfg.Game -eq "$root\jogo" -and $cfg.LarpFolder -eq $expectedCity -and $cfg.VodkaFolder -eq $vodka -and $cfg.Vodka -ne $existing -and !(Test-Path "$dir\app\duck-setup.ini")) "$scenario - primeiro uso, pastas personalizadas e perfil $expectedPort"
        $l = $ctor.Invoke(@($city,$false))
        $v = $ctor.Invoke(@($vodka,$true))
        Check ($l.Valid -eq $existing -and (!$existing -or $l.Amd) -and $v.Version -eq $version) "$scenario - versoes reconhecidas offline"
        (T VodkaPort).GetMethod('CheckPackage',$flags).Invoke($null,@($v))
        Check ((T VodkaPort).GetMethod('NeedsSetup',$flags).Invoke($null,@($v))) "$scenario - shaders verificados e componentes pendentes"
        $cfg.Set('online_counter',$false)
        $cfg.Set('check_updates',$true)
        $w = [Activator]::CreateInstance((T MainWindow),$true)
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('home'))
        (T MainWindow).GetMethod('RefreshEverything',$flags).Invoke($w,$null)
        $action = if ($existing) { 'JOGAR' } else { 'PREPARAR' }
        Check ((Field playText).Text -eq $action -and (Field vodkaTab).Content -eq "VODKA $version" -and (Field larpTab).IsEnabled -eq $existing) "$scenario - abas e botao $action"
        if ($existing) {
            (T MainWindow).GetMethod('CheckUpdate',$flags).Invoke($w,@($true))
            (T MainWindow).GetMethod('Poll',$flags).Invoke($w,$null)
            Check ((Field larpTab).Content -eq $l.Name -and (Field locateLarp).Visibility -eq 'Collapsed' -and (Field cardVersion).Note.Text -like '*temporariamente suspensas*') 'versao local utilizavel e aviso da pausa'
            Check (!(Field checkingUpdate) -and !(Field swUpdates).IsEnabled -and !(Field swUpdates).IsChecked -and
                !@((Field cardVersion).Actions.Children | Where-Object Visibility -eq 'Visible').Count) 'sem consulta, oferta ou acao de atualizacao no LarpCity'
        } else {
            Check ((Field larpTab).Content -like '*Indispon*' -and (Field locateLarp).Visibility -eq 'Visible' -and (Field vodkaTab).IsChecked) 'sem LarpCity: aba desativada e localizador disponivel'
            Check ((Field swUpdates).IsChecked -and (Field swUpdates).IsEnabled -and (Field repairVodka).Visibility -eq 'Visible') 'VODKA mantem atualizacoes e reparo'
        }
        (T MainWindow).GetMethod('RefreshDevMode',$flags).Invoke($w,$null)
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('mods'))
        Check ((Field pages)['mods'].Visibility -eq 'Visible' -and (Field swMods).IsChecked -and (Field homeTrainerSwitch).IsChecked -and !$cfg.Flag('dev_mode',$false)) "$scenario - Mods e Duck Trainer disponiveis sem modo desenvolvedor"
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('home'))
        if ($Download -and !$existing) {
            $release = [Activator]::CreateInstance((T 'LarpUpdater+Release'))
            $release.Vodka = $true
            $release.Tag = $v.Version
            $progress = [Action[string,double]]{ param($text,$part) Write-Host $text }
            try {
                $prepared = (T LarpUpdater).GetMethod('Install',$flags).Invoke($null,@($release,$v,$progress))
            } catch {
                Get-Content "$dir\app\duck-launcher2-vodka.log" -Tail 15 | Out-Host
                throw $_.Exception.GetBaseException()
            }
            (T VodkaPort).GetMethod('CheckReady',$flags).Invoke($null,@($v))
            (T MainWindow).GetMethod('RefreshEverything',$flags).Invoke($w,$null)
            Check ($prepared -eq $vodka -and (Field playText).Text -eq 'JOGAR') 'download real dos componentes em perfil limpo libera Jogar'
        }
        if ($Preview -and !$existing) { Render $Preview }
        $saved = @("$vodka\data\7952987A\saves\slot","$vodka\mods\meu.dll","$vodka\cache\sample",
            "$dir\app\profile\shvi\duck_trainer.cfg","$dir\app\save-backups\exemplo.zip")
        if ($existing) { $saved += @("$city\options.ini","$city\data\7952987A\saves\slot","$city\mods\exemplo.asi.off","$city\cache\sample") }
        foreach ($file in $saved) {
            New-Item -ItemType Directory (Split-Path $file) -Force | Out-Null
            [IO.File]::WriteAllText($file,$file)
        }
        [void](Install $dir '' '')
        $cfg = LoadConfig $dir
        Check ($cfg.Vodka -ne $existing -and $cfg.LarpFolder -eq $expectedCity -and !$cfg.Flag('online_counter',$true) -and $cfg.Game -eq "$root\jogo") "$scenario - reinstalacao preserva perfil, jogo e preferencias"
        Check (@($saved | Where-Object { [IO.File]::ReadAllText($_) -ne $_ }).Count -eq 0) "$scenario - saves, backups, opcoes, mods pessoais, trainer e caches intactos"
        if ($existing) {
            Check ([IO.File]::ReadAllText("$city\bin\larp.exe") -eq 'fixture' -and [IO.File]::ReadAllText("$city\game-dir.txt") -eq 'D:\Jogo antigo') 'executavel e game-dir.txt do LarpCity intactos'
        }
    }
    $dir = "$root\upgrade"
    $oldLarp = "$dir\externo\larp-v1.3.0"
    $oldVodka = "$dir\perfis\vodka-v0.7.1"
    New-Item -ItemType Directory "$dir\app","$oldLarp\bin",$oldVodka -Force | Out-Null
    [IO.File]::WriteAllText("$oldLarp\bin\larp.exe",'fixture')
    [IO.File]::WriteAllText("$oldVodka\vodka.exe",'fixture')
    [IO.File]::WriteAllText("$dir\app\duck-launcher2.ini","port=larp`nlarp_folder=$oldLarp`nvodka_folder=$oldVodka`ntrainer=0`n")
    [void](Install $dir 'vodka' $game)
    $cfg = LoadConfig $dir
    Check ($cfg.Vodka -and $cfg.LarpFolder -eq $oldLarp -and $cfg.VodkaFolder -eq $oldVodka -and !(Test-Path "$dir\perfis\vodka-$version")) 'upgrade conserva os perfis antigos e deixa livre o destino da migracao VODKA'
    [IO.File]::WriteAllText("$dir\app\duck-launcher.ini","larp_folder=$oldLarp`n")
    [IO.File]::WriteAllText("$dir\app\duck-launcher2.ini","port=larp`nlarp_folder=$dir\removido`nvodka_folder=$oldVodka`n")
    [void](Install $dir '' $game)
    $setup = Get-Content -LiteralPath "$dir\app\duck-setup.ini" -Encoding UTF8
    Check ($setup -contains 'port=larp' -and $setup -contains "larp_folder=$oldLarp") 'instalador recupera pasta personalizada da configuracao legada'
    $cfg = LoadConfig $dir
    Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $oldLarp) 'perfil legado aberto com o caminho correto'
    "instalador: $script:checks verificacoes"
} finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Force -Recurse }
}
