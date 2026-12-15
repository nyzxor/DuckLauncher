# Windows PowerShell -STA, after build.ps1. Same wizard and payload, no registration,
# shortcuts, program start, mutex or Restart Manager against an existing installation.
param([string]$Preview, [switch]$Download)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('Duck QA ' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $PSScriptRoot 'stage'
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$script:checks = 0
function Check($ok, $message) {
    if (!$ok) { throw "Falhou: $message" }
    $script:checks++
    "ok: $message"
}
function Install([string]$dir, [string]$gpu, [string]$port, [string]$gameFile) {
    $log = "$dir\setup.log"
    $opts = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',"/GPU=$gpu",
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
    (Field cardFolders).Note.Text = "Jogo: D:\Jogos\GTAVI`nVODKA: D:\Duck\ports\vodka-v0.7.4"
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
    Check ((Install "$root\invalid" 'nvidia' 'larp' 'invalido') -ne 0 -and !(Test-Path "$root\invalid\app\DuckLauncher.exe")) 'jogo invalido bloqueia a instalacao'
    Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
    $asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$stage\DuckLauncher.exe"))
    $app = [Windows.Application]::new()
    $app.Resources.MergedDictionaries.Add([Windows.Markup.XamlReader]::Load($asm.GetManifestResourceStream('DuckLauncher2.Theme.xaml')))
    foreach ($gpu in 'nvidia','amd') {
        $dir = "$root\$gpu"
        New-Item -ItemType Directory $dir | Out-Null
        $amd = $gpu -eq 'amd'
        $suffix = if ($amd) { '-amd' } else { '' }
        $city = "$dir\perfis\larp-v1.3.1$suffix"
        $vodka = "$dir\perfis\vodka-v0.7.4"
        $port = if ($amd) { 'larp' } else { 'vodka' }
        [void](Install $dir $gpu $port $game)
        Check ((Get-FileHash "$dir\app\DuckLauncher.exe").Hash -eq (Get-FileHash "$stage\DuckLauncher.exe").Hash) "$gpu - launcher assinado do stage"
        Check ((Get-FileHash "$city\bin\larp.exe").Hash -eq (Get-FileHash "$stage\larp$suffix\Larp\bin\larp.exe").Hash) "$gpu - pacote certo do LarpCity"
        Check (@(Get-ChildItem -LiteralPath "$dir\perfis" -Directory).Count -eq 2 -and (Test-Path "$dir\app\profile\shvi\plugins\duck_trainer.asi")) "$gpu - dois ports e Duck Trainer"
        $plugins = @(Get-ChildItem -LiteralPath "$dir\app","$dir\perfis" -File -Recurse -Force | Where-Object {
            $_.FullName -match '\\(mods|plugins)\\|\.asi$|\.(dll|asi)\.off$'
        })
        Check ($plugins.Count -eq 1 -and $plugins[0].FullName -eq "$dir\app\profile\shvi\plugins\duck_trainer.asi") "$gpu - apenas o Duck Trainer como plugin"
        Check (!(Test-Path "$dir\app\duck-launcher2.ini") -and !(Test-Path "$dir\app\duck-phone") -and !(Test-Path "$dir\app\save-backups") -and !(Test-Path "$vodka\data")) "$gpu - sem dados pessoais"
        $cfg = LoadConfig $dir
        Check ($cfg.Game -eq "$root\jogo" -and $cfg.LarpFolder -eq $city -and $cfg.VodkaFolder -eq $vodka -and $cfg.Vodka -eq ($port -eq 'vodka') -and !(Test-Path "$dir\app\duck-setup.ini")) "$gpu - primeiro uso, pastas personalizadas e perfil $port"
        $ctor = (T LarpInstall).GetConstructor([type[]]@([string],[bool]))
        $l = $ctor.Invoke(@($city,$false))
        $v = $ctor.Invoke(@($vodka,$true))
        Check ($l.Valid -and $l.Amd -eq $amd -and $v.Version -eq 'v0.7.4') "$gpu - versoes reconhecidas offline"
        (T VodkaPort).GetMethod('CheckPackage',$flags).Invoke($null,@($v))
        Check ((T VodkaPort).GetMethod('NeedsSetup',$flags).Invoke($null,@($v))) "$gpu - shaders verificados e componentes pendentes"
        $cfg.Set('online_counter',$false)
        $cfg.Set('check_updates',$false)
        $w = [Activator]::CreateInstance((T MainWindow),$true)
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('home'))
        (T MainWindow).GetMethod('RefreshEverything',$flags).Invoke($w,$null)
        $action = if ($amd) { 'JOGAR' } else { 'PREPARAR' }
        Check ((Field playText).Text -eq $action -and (Field vodkaTab).Content -eq 'VODKA v0.7.4' -and (Field larpTab).Content -eq $l.Name) "$gpu - abas e botao $action"
        (T MainWindow).GetMethod('RefreshDevMode',$flags).Invoke($w,$null)
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('mods'))
        Check ((Field pages)['mods'].Visibility -eq 'Visible' -and (Field swMods).IsChecked -and (Field homeTrainerSwitch).IsChecked -and !$cfg.Flag('dev_mode',$false)) "$gpu - Mods e Duck Trainer disponiveis sem modo desenvolvedor"
        (T MainWindow).GetMethod('ShowPage',$flags).Invoke($w,@('home'))
        if ($Download -and !$amd) {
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
        if ($Preview -and !$amd) { Render $Preview }
        $saved = @("$city\options.ini","$city\data\7952987A\saves\slot","$vodka\data\7952987A\saves\slot",
            "$vodka\mods\meu.dll","$city\mods\exemplo.asi.off","$vodka\cache\sample","$city\cache\sample",
            "$dir\app\profile\shvi\duck_trainer.cfg","$dir\app\save-backups\exemplo.zip")
        foreach ($file in $saved) {
            New-Item -ItemType Directory (Split-Path $file) -Force | Out-Null
            [IO.File]::WriteAllText($file,$file)
        }
        [void](Install $dir $gpu '' '')
        $cfg = LoadConfig $dir
        Check ($cfg.Vodka -eq ($port -eq 'vodka') -and !$cfg.Flag('online_counter',$true) -and $cfg.Game -eq "$root\jogo") "$gpu - reinstalacao preserva perfil, jogo e preferencias"
        Check (@($saved | Where-Object { [IO.File]::ReadAllText($_) -ne $_ }).Count -eq 0) "$gpu - saves, backups, opcoes, mods pessoais, trainer e caches intactos"
    }
    $dir = "$root\upgrade"
    $oldLarp = "$dir\perfis\larp-v1.3.0"
    $oldVodka = "$dir\perfis\vodka-v0.7.1"
    New-Item -ItemType Directory "$dir\app","$oldLarp\bin",$oldVodka -Force | Out-Null
    [IO.File]::WriteAllText("$oldLarp\bin\larp.exe",'fixture')
    [IO.File]::WriteAllText("$oldVodka\vodka.exe",'fixture')
    [IO.File]::WriteAllText("$dir\app\duck-launcher2.ini","port=larp`nlarp_folder=$oldLarp`nvodka_folder=$oldVodka`ntrainer=0`n")
    [void](Install $dir 'nvidia' 'vodka' $game)
    $cfg = LoadConfig $dir
    Check ($cfg.Vodka -and $cfg.LarpFolder -eq $oldLarp -and $cfg.VodkaFolder -eq $oldVodka -and !(Test-Path "$dir\perfis\vodka-v0.7.4")) 'upgrade conserva os perfis antigos e deixa livre o destino da migracao VODKA'
    "instalador: $script:checks verificacoes"
} finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Force -Recurse }
}
