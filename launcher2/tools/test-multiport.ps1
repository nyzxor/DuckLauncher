# Windows PowerShell -STA. Uses disposable profiles; optional real port check binds without --execute.
param([Parameter(Mandatory=$true)][string]$Exe, [string]$VodkaFolder, [string]$Game, [string]$Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Instance,Static,Public,NonPublic'
$root = "$env:TEMP\duck-multi-$([guid]::NewGuid().ToString('N'))"
function T($name) { $asm.GetType("DuckLauncher2.$name", $true) }
function Call($obj, $name, [object[]]$values = @()) {
    $type = if ($obj -is [type]) { $obj } else { $obj.GetType() }
    $a = New-Object object[] $values.Count
    for ($i=0; $i -lt $a.Length; $i++) {
        if ($null -ne $values[$i]) { $a[$i] = $values[$i].PSObject.BaseObject }
    }
    try { $type.GetMethod($name, $flags).Invoke($obj, $a) }
    catch { throw $_.Exception.GetBaseException() }
}
function Field($name) { (T MainWindow).GetField($name,$flags).GetValue($w) }
function Port([string]$folder, [bool]$vodka) {
    (T LarpInstall).GetConstructor([type[]]@([string],[bool])).Invoke(@($folder,$vodka))
}
$script:checks = 0
function Check($ok, $text) {
    if (!$ok) { throw "FALHOU: $text" }
    $script:checks++
    "ok: $text"
}
function SelectFixture([bool]$vodka, [string]$folder) {
    Call $w SwitchPort @($vodka)
    if ($cfg.Vodka -ne $vodka -and (Call (T LarpInstall) AnyRunning)) {
        Check ((Field larp).Vodka -ne $vodka) 'partida externa impede a troca pelo botao'
        # Exercise the rest of the UI with disposable profiles, without touching that game.
        Call $w ActivatePort @((Port $folder $vodka))
    }
}
function Render($file) {
    $frame = Field frame
    $frame.Measure([Windows.Size]::new(1220,800))
    $frame.Arrange([Windows.Rect]::new(0,0,1220,800))
    $frame.UpdateLayout()
    $bm = [Windows.Media.Imaging.RenderTargetBitmap]::new(1220,800,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bm.Render($frame)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bm))
    $stream = [IO.File]::Create($file)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
try {
    $stable = "$root\larp-v1.3.1"
    $exp = "$root\vodka-v0.7.1"
    $src = "$stable\data\7952987A"
    $dest = "$exp\data\7952987A"
    New-Item -Type Directory "$stable\bin","$stable\mods","$src\saves\demo","$dest\saves\demo","$exp\mods","$root\game" -Force | Out-Null
    foreach ($file in @("$stable\bin\larp.exe","$stable\mods\or_loader.dll","$exp\vodka.exe","$root\game\game_scarlett_master.exe","$root\exemplo.asi","$root\teste.dll")) {
        [IO.File]::WriteAllText($file,'fixture')
    }
    [IO.File]::WriteAllText("$src\saves\demo\slot",'larp-save')
    [IO.File]::WriteAllText("$dest\saves\demo\slot",'vodka-save')
    [IO.File]::WriteAllText("$src\settings.ini","[picture]`nframe_rate = 40`nframe_generation = 5x`n")
    [IO.File]::WriteAllText("$dest\duck-launch.ini","console = series-s`nstream_budget = 3000`ncard_budget = 4096 & invalid`nperf_overlay = mini`n")
    $config = "$root\duck-launcher2.ini"
    $paths = T Paths
    $bundle = "$root\profile\shvi"
    New-Item -Type Directory "$bundle\plugins" -Force | Out-Null
    foreach ($file in 'shvi_core.dll','plugins\duck_trainer.asi','plugins\other.asi','plugins\helper.dll','duck_trainer.cfg') {
        [IO.File]::WriteAllText("$bundle\$file",'fixture')
    }
    foreach ($entry in @{Dir=$root; Local="$root\local"; ConfigFile=$config; LogFile="$root\log"; Ports=$root; TrainerSource=$bundle; TrainerRoot="$root\stable-trainer"}.GetEnumerator()) {
        $paths.GetField($entry.Key,$flags).SetValue($null,$entry.Value.PSObject.BaseObject)
    }
    [IO.File]::WriteAllText($config, @"
game=$root\game
larp_folder=$stable
vodka_folder=$exp
mods=1
trainer=1
dev_mode=1
duck_dev=1
online_counter=0
check_updates=0
vodka_check_updates=0
preset_default=1
last_summary=previous
vodka_dev_mode=1
vodka_duck_dev=1
vodka_extra_env=LARP_NO_MODS=1
"@)
    $app = [Windows.Application]::new()
    $app.Resources.MergedDictionaries.Add([Windows.Markup.XamlReader]::Load($asm.GetManifestResourceStream('DuckLauncher2.Theme.xaml')))
    $w = [Activator]::CreateInstance((T MainWindow),$true)
    $cfg = Field cfg
    $larp = Field larp
    $stableBackup = $cfg.BackupDir
    Check (!$cfg.Vodka -and $larp.Exe -eq "$stable\bin\larp.exe") 'config antiga usa LarpCity'
    Call $w RefreshDevMode
    Call $w ShowPage @('home')
    Call $w RefreshEverything
    if ($Preview) { Render "$Preview-larp.png" }
    (T MainWindow).GetField('viceBusy',$flags).SetValue($w,$true)
    Call $w SwitchPort @($true)
    Check (!$cfg.Vodka) 'troca recusada durante ViceRPF'
    (T MainWindow).GetField('viceBusy',$flags).SetValue($w,$false)
    SelectFixture $true $exp
    $v = Field larp
    Check ($v.Vodka -and $v.Exe -eq "$exp\vodka.exe" -and $v.Valid) 'layout portatil do VODKA'
    Check ($cfg.LarpFolder -eq $stable -and $cfg.BackupDir -ne $stableBackup -and $v.History -ne $larp.History) 'instalacoes, backups e historico separados'
    Check ((Call (T Config) Load).Vodka -and $cfg.Get('last_summary','') -eq '') 'port persistente e ultima sessao independente'
    Check ((Field navButtons)['mods'].IsEnabled -and $cfg.Flag('mods',$true) -and !$cfg.Flag('dev_mode',$true)) 'mods nativos liberados por padrao sem modo desenvolvedor'
    Call $w ShowPage @('trainer')
    Check ((Field navButtons)['trainer'].IsEnabled -and (Field pages)['trainer'].Visibility -eq 'Visible' -and (Field swTrainer).IsChecked -and (Field homeTrainerSwitch).IsChecked) 'trainer habilitado por padrao nos dois controles'
    if ($Preview) { Render "$Preview-trainer.png" }
    $trainer = T TrainerFiles
    Call $trainer Sync @($v,$false) | Out-Null
    Call $trainer CheckProfile @($v)
    Check ($v.TrainerDir -like "$exp\mods\*" -and (Get-ChildItem "$($v.TrainerDir)\plugins" -File).Count -eq 1 -and (Test-Path $v.TrainerPlugin)) 'apenas Duck Trainer instalado no VODKA'
    Call $w TrainerSave @('sound','0')
    Call $trainer Sync @($v,$true) | Out-Null
    Check ((Get-Content $v.TrainerCfg -Raw) -match 'sound = 0' -and !(Test-Path $larp.TrainerCfg) -and $larp.TrainerLog -ne $v.TrainerLog) 'configuracao e log isolados; preferencias sobrevivem a reinstalacao'
    [IO.File]::WriteAllText("$($v.TrainerDir)\plugins\extra.asi",'fixture')
    $refused = $false
    try { Call $trainer CheckProfile @($v) } catch { $refused = $_.Exception.Message -match 'extra.asi' }
    Check $refused 'plugin de terceiros na pasta do trainer recusado'
    Call $w ShowPage @('mods')
    $mods = T Mods
    Check ((Field pages)['mods'].Visibility -eq 'Visible' -and (Field swMods).IsChecked -and !(Field devMods) -and $mods::ListNative($v).Count -eq 0) 'aba Mods limpa e independente da pasta interna do Duck'
    $copy = $mods::AddNative($v,"$root\exemplo.asi")
    $dll = $mods::AddNative($v,"$root\teste.dll")
    Call $w RefreshMods
    Check ($copy -eq "$exp\mods\exemplo.asi" -and $dll -eq "$exp\mods\teste.dll" -and (Field nativeList).Children.Count -eq 2 -and $mods::ListNative($larp).Count -eq 1) 'DLL e ASI no VODKA sem misturar com LarpCity'
    if ($Preview) { Render "$Preview-mods.png" }
    $entry = $mods::ListNative($v) | Where-Object Name -eq 'exemplo.asi'
    $mods::SetNative($entry,$false)
    $refused = $false
    try { $mods::AddNative($v,"$root\exemplo.asi") } catch { $refused = $true }
    Check ($refused -and (Test-Path "$copy.off") -and !(Test-Path $copy)) 'desativar preserva o arquivo e impede duplicata'
    $mods::SetNative(($mods::ListNative($v) | Where-Object Name -eq 'exemplo.asi'),$true)
    Check ((Get-FileHash $copy).Hash -eq (Get-FileHash "$root\exemplo.asi").Hash) 'reativar recupera o plugin original'
    (Field toast).Visibility = 'Collapsed'
    Call $w ShowPage @('home')
    if ($Preview) { Render "$Preview-vodka.png" }
    foreach ($key in 'graphics','advanced','saves','logs') { Call $w ShowPage @($key) }
    Check (((Call (T Schema) Find @('settings','frame_generation')).Values -join ',') -eq 'off,2x,3x,4x') 'geracao limitada a 4x'
    Check ((Call (T Schema) Find @('settings','resolution')).Values -notcontains '3440x1440') 'resolucoes que ativam o mod ultrawide filtradas'
    Check ((Call (T Schema) Find @('settings','frame_rate')).Values -contains '20' -and $null -ne (Call (T Schema) Find @('settings','motion_blur'))) 'opcoes do VODKA'
    $psi = [Diagnostics.ProcessStartInfo]::new()
    $psi.UseShellExecute = $false
    $bad = 'LARP_MODS_DIR','DUCK_DEV','OPENRAGE_GAME_DIR','VICERPF_PATH','LARP_MFG_UNLOCKER'
    foreach ($key in $bad + @('LARP_NO_MODS','LARP_DATA_DIR','VISE_XINPUT_NO_BOOTSTRAP')) { $psi.EnvironmentVariables[$key]='0' }
    Call (T GameSession) ApplyEnvironment @($psi,$cfg,$v)
    $envs = $psi.EnvironmentVariables
    Check (!$envs.ContainsKey('LARP_NO_MODS') -and $envs['VISE_XINPUT_NO_BOOTSTRAP'] -eq '1') 'loader nativo do VODKA liberado sem proxy'
    Check (@($bad | Where-Object { $envs.ContainsKey($_) }).Count -eq 0) 'nenhum loader ou servidor de dev herdado'
    Check ($envs['SHVI_EXPERIMENTAL_VEHICLE'] -eq '1') 'gerador de veiculos do trainer disponivel'
    $sw = Field homeTrainerSwitch
    $sw.IsChecked = $false
    $sw.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Call (T GameSession) ApplyEnvironment @($psi,$cfg,$v)
    Check (!(Field swTrainer).IsChecked -and !$envs.ContainsKey('SHVI_EXPERIMENTAL_VEHICLE') -and !$envs.ContainsKey('LARP_NO_MODS')) 'plugins continuam ativos sem o Duck Trainer'
    Call $w ShowPage @('mods')
    $sw = Field swMods
    $sw.IsChecked = $false
    $sw.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $saved = Call (T Config) Load
    Call (T GameSession) ApplyEnvironment @($psi,$saved,$v)
    Check (!$saved.Flag('mods',$true) -and !$saved.Flag('trainer',$true) -and $envs['LARP_NO_MODS'] -eq '1' -and (Test-Path $copy)) 'desligar tudo persiste sem renomear arquivos'
    $sw = Field swTrainer
    $sw.IsChecked = $true
    $sw.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Call (T GameSession) ApplyEnvironment @($psi,$cfg,$v)
    Check ((Field homeTrainerSwitch).IsChecked -and $envs['SHVI_EXPERIMENTAL_VEHICLE'] -eq '1' -and $envs['LARP_NO_MODS'] -eq '1') 'Duck Trainer sozinho'
    Check ($envs['LARP_CACHE_DIR'] -eq "$exp\cache" -and $envs['LARP_DATA_DIR'] -eq "$exp\data" -and $envs['LARP_STREAMLINE_DIR'] -eq "$exp\streamline") 'caminhos exclusivos no processo'
    $cmd = Call (T GameSession) BuildArguments @($cfg,$v)
    Check ($cmd -like '*--console series-s --stream-budget 3000 -- -skipToIIS' -and $cmd -notlike '*invalid*' -and $envs['LARP_PERF_OVERLAY'] -eq 'mini') 'opcoes de abertura e rejeicao de argumento invalido'
    Check (!$mods::LoaderActive($v) -and $mods::LoaderActive($larp)) 'loader de arquivos do LarpCity isolado'
    $refused = $false
    $package = Call (T LarpUpdater) ParseRelease @('{"tag_name":"v0.7.3"}',$true,$false)
    try { Call (T LarpUpdater) Install @($package,$larp,$null) } catch { $refused = $_.Exception.Message -match 'port' }
    Check $refused 'instalador recusa migracao cruzada'
    $save = T SaveManager
    $b = Call $save CreateFrom @($src,$cfg.BackupDir,'LarpCity','import','LarpCity')
    Check ([IO.File]::ReadAllText("$dest\saves\demo\slot") -eq 'vodka-save' -and (Call $save List @($stableBackup)).Count -eq 0) 'importar nao altera progresso'
    $safety = Call $save Create @($v,$cfg.BackupDir,'Anterior','safety')
    Call $save Restore @($v,$b)
    Check ([IO.File]::ReadAllText("$dest\saves\demo\slot") -eq 'larp-save' -and [IO.File]::ReadAllText("$dest\settings.ini") -match 'frame_rate = 30') 'transferencia so dos dados de save'
    Call $save Restore @($v,$safety)
    Check ([IO.File]::ReadAllText("$dest\saves\demo\slot") -eq 'vodka-save' -and [IO.File]::ReadAllText("$src\saves\demo\slot") -eq 'larp-save') 'reversao com backup de seguranca'
    if ($VodkaFolder -and $Game) {
        $real = Port $VodkaFolder $true
        Call (T VodkaPort) CheckReady @($real)
        Copy-Item -LiteralPath $real.Exe -Destination $v.Exe -Force
        New-Item -Type Directory "$exp\shader-replace" | Out-Null
        [IO.File]::WriteAllText("$exp\shader-replace\test",'fixture')
        [IO.File]::WriteAllText("$exp\xinput1_4.dll",'proxy')
        $refused = $false
        try { Call (T VodkaPort) CheckPackage @($v) } catch { $refused = $_.Exception.Message -match 'xinput1_4' }
        Check $refused 'proxy independente do VISE bloqueado antes do processo'
        $cfg.Game = $Game
        $argsReal = (Call (T GameSession) BuildArguments @($cfg,$real)).Replace(' --execute','')
        foreach ($arguments in @('config',$argsReal)) {
            $start = [Diagnostics.ProcessStartInfo]::new($real.Exe,$arguments)
            $start.UseShellExecute=$false
            $start.WorkingDirectory=$real.Bin
            $start.CreateNoWindow=$true
            $start.RedirectStandardOutput=$true
            $start.RedirectStandardError=$true
            Call (T GameSession) ApplyEnvironment @($start,$cfg,$real)
            if ($arguments -match 'execute' -or $start.EnvironmentVariables['LARP_NO_MODS'] -ne '1') { throw 'argumentos de teste invalidos' }
            $p=[Diagnostics.Process]::Start($start)
            $o=$p.StandardOutput.ReadToEndAsync()
            $e=$p.StandardError.ReadToEndAsync()
            $p.WaitForExit()
            $o.Result -split "`n" | Select-Object -Last 8
            if ($p.ExitCode) { throw $e.Result }
            if ($arguments -eq 'config') {
                Check ($o.Result.Contains($real.Data) -and $o.Result.Contains($real.Cache) -and $o.Result.Contains($Game)) 'vodka.exe confirma todos os caminhos'
            } else { Check ($o.Result -match 'not executing') 'titulo preparado sem iniciar o jogo' }
            $p.Dispose()
        }
    }
    SelectFixture $false $stable
    Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $stable -and $cfg.Flag('mods',$false) -and $cfg.Flag('trainer',$false) -and $cfg.Flag('dev_mode',$false)) 'preferencias do LarpCity preservadas'
    Check ((Field navButtons)['trainer'].IsEnabled -and (Field navButtons)['mods'].IsEnabled -and (Call (T Schema) Find @('settings','frame_generation')).Values -contains '6x') 'controles e opcoes do LarpCity restaurados'
    Check ([IO.File]::ReadAllText("$src\settings.ini") -match 'frame_generation = 5x' -and $cfg.Get('last_summary','') -eq 'previous') 'perfil anterior intacto'
    "multiport: $script:checks verificacoes"
} finally {
    if (Test-Path $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
