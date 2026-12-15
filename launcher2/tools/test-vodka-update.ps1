# Windows PowerShell -STA. With -Source, copy just the old portable binaries and runtimes
# to a disposable profile and drive the real WPF update flow against GitHub. Never starts the game.
param([Parameter(Mandatory=$true)][string]$Exe, [string]$Source)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Instance,Static,Public,NonPublic'
$root = Join-Path $env:TEMP ('duck-vodka-' + [guid]::NewGuid().ToString('N'))
function T($name) { $asm.GetType("DuckLauncher2.$name", $true) }
function Call($obj, $name, [object[]]$values = @()) {
    $type = if ($obj -is [type]) { $obj } else { $obj.GetType() }
    $a = New-Object object[] $values.Count
    for ($i=0; $i -lt $a.Length; $i++) {
        if ($null -ne $values[$i]) { $a[$i] = $values[$i].PSObject.BaseObject }
    }
    try { $type.GetMethod($name,$flags).Invoke($obj,$a) } catch { throw $_.Exception.GetBaseException() }
}
function Field($name) { (T MainWindow).GetField($name,$flags).GetValue($w) }
function Port($dir) { (T LarpInstall).GetConstructor([type[]]@([string],[bool])).Invoke(@($dir,$true)) }
function Parse($text) { Call (T LarpUpdater) ParseRelease @($text,$true,$true) }
$script:checks = 0
function Check($ok, $text) {
    if (!$ok) { throw "FALHOU: $text" }
    $script:checks++
    "ok: $text"
}
function DispatchUntil([scriptblock]$ready, $seconds) {
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(50)
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    $timer.add_Tick({ if ((& $ready) -or [DateTime]::UtcNow -gt $deadline) { $frame.Continue = $false } })
    $timer.Start()
    try { [Windows.Threading.Dispatcher]::PushFrame($frame) } finally { $timer.Stop() }
    if (!(& $ready)) { throw 'Tempo esgotado aguardando a janela' }
}

try {
    $cfgFile = "$root\duck-launcher2.ini"
    $old = "$root\perfil-personalizado"
    $stable = "$root\larp-v1.3.1"
    New-Item -ItemType Directory "$stable\bin","$old\shader-replace","$old\data\7952987A\saves\demo","$old\cache\shaders","$old\mods\duck-trainer\shvi" -Force | Out-Null
    foreach ($entry in @{Dir=$root; ConfigFile=$cfgFile; LogFile="$root\log"; Ports=$root; TrainerSource="$root\bundle"; TrainerRoot="$root\trainer"}.GetEnumerator()) {
        (T Paths).GetField($entry.Key,$flags).SetValue($null,$entry.Value.PSObject.BaseObject)
    }
    $json = '{"tag_name":"v0.10.0","prerelease":false,"draft":false,"assets":[{"name":"other.zip","size":2,"digest":"sha256:' +
        ('a'*64) + '"},{"name":"vodka-win64.zip","browser_download_url":"https://github.com/skuza-oss/vodka/releases/download/v0.10.0/vodka-win64.zip","digest":"sha256:' + ('b'*64) + '","size":123}]}'
    $r = Parse $json
    Check ($r.Vodka -and !$r.Amd -and $r.Installable -and $r.Size -eq 123 -and $r.Sha256 -eq ('b'*64) -and $r.FolderName -eq 'vodka-v0.10.0') 'pacote Win64 exato e SHA do mesmo asset, inclusive em AMD'
    foreach ($pair in @(@('prerelease":false','prerelease":true'), @('draft":false','draft":true'), @('v0.10.0','v0.10.0-rc1'),
        @('skuza-oss/vodka','exemplo/vodka'), @('/download/v0.10.0/','/download/v9.0.0/'), @(('b'*64),'ruim'), @('size":123','size":0'))) {
        Check (!(Parse $json.Replace($pair[0],$pair[1])).Installable) "recusa $($pair[1])"
    }
    $future = "$root\vodka-v9.9.9"
    New-Item -ItemType Directory "$future\shader-replace" | Out-Null
    [IO.File]::WriteAllText("$future\vodka.exe",'fixture')
    [IO.File]::WriteAllText("$future\shader-replace\a.dxil",'shader')
    Check ((Port $future).Version -eq '') 'nome da pasta nao autentica um executavel'
    $hash = (Get-FileHash "$future\vodka.exe").Hash
    $shader = Call (T VodkaPort) ShaderHash @((Port $future))
    Call (T VodkaBuild) Register @($hash,'v0.9.9',$shader)
    Call (T VodkaPort) CheckPackage @((Port $future))
    Check ((Port $future).Version -eq 'v0.9.9' -and (Call (T LarpUpdater) Newer @($r,(Port $future)))) 'versao futura reconhecida offline e comparada numericamente'
    [IO.File]::AppendAllText("$future\vodka.exe",'changed')
    Check ((Port $future).Version -eq '') 'alterar o binario invalida o recibo'
    if ($Source) {
        if (Call (T LarpInstall) AnyRunning) { throw 'Feche o jogo antes do teste de interface.' }
        foreach ($name in 'D3D12','dlss','streamline','xess','fsr','vodka.exe','SDL3.dll','sdl3-license.txt','scripts') {
            Copy-Item -LiteralPath "$Source\$name" -Destination $old -Recurse
        }
        Copy-Item -Path "$Source\shader-replace\*" -Destination "$old\shader-replace" -Recurse
        [IO.File]::WriteAllText("$stable\bin\larp.exe",'no game')
        [IO.File]::WriteAllText("$old\data\7952987A\saves\demo\slot",'save antigo')
        [IO.File]::WriteAllText("$old\data\7952987A\settings.ini","resolution = 1920x1080`n")
        [IO.File]::WriteAllText("$old\data\bindings.ini",'bindings')
        [IO.File]::WriteAllText("$old\cache\shaders\a",'shader')
        [IO.File]::WriteAllText("$old\mods\duck-trainer\shvi\duck_trainer.cfg",'sound = 0')
        [IO.File]::WriteAllText("$old\mods\other.asi",'other')
        [IO.File]::WriteAllText($cfgFile,"larp_folder=$stable`nvodka_folder=$old`ncheck_updates=0`nonline_counter=0`nvodka_preset_default=1`nupdate_declined=v1.3.1`n")
        $app = [Windows.Application]::new()
        $app.Resources.MergedDictionaries.Add([Windows.Markup.XamlReader]::Load($asm.GetManifestResourceStream('DuckLauncher2.Theme.xaml')))
        [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
        $w = [Activator]::CreateInstance((T MainWindow),$true)
        Call $w SwitchPort @($true)
        DispatchUntil { !(Field checkingUpdate) } 35
        $release = Field latestRelease
        $port = Field larp
        $cfg = Field cfg
        Check ($port.Version -and $release.Installable -and $release.Vodka -and (Call (T LarpUpdater) Newer @($release,$port))) "consulta automatica real: $($port.Version) -> $($release.Tag)"
        Check ((Field overlay).Visibility -eq 'Visible' -and (Field updateButton).Visibility -eq 'Visible') 'pergunta automatica e botao Atualizar'
        $cancel = (Field overlay).Children[0].Child.Children[2].Children[0]
        $cancel.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        DispatchUntil { $cfg.Get('update_declined','') -eq $release.Tag } 5
        Check ((Field updateButton).Visibility -eq 'Visible' -and (Get-Content $cfgFile) -contains 'update_declined=v1.3.1') 'recusa isolada, botao continua disponivel'
        $target = "$root\$($release.FolderName)"
        $sha = $release.Sha256
        $release.Sha256 = '0'*64
        $reason = ''
        try { Call (T LarpUpdater) Install @($release,$port,([Action[string,double]]{param($t,$p)})) | Out-Null } catch { $reason = $_.Exception.Message }
        $release.Sha256 = $sha
        Check ($reason -match 'SHA-256' -and !(Test-Path $target) -and !(Get-ChildItem $root -Filter '.duck-update-*')) "SHA incorreto: sem publicacao nem restos ($reason)"
        (Field updateButton).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        DispatchUntil { !(Field updating) -and !(Field checkingUpdate) } 180
        $new = Field larp
        Check ($new.Folder -eq $target -and $new.Version -eq $release.Tag -and (Call (T Config) Load).VodkaFolder -eq $target) "atualizacao pelo cartao: $((Field toastText).Text)"
        Call (T VodkaPort) CheckReady @($new)
        Check ((Field updateButton).Visibility -eq 'Collapsed' -and (Field repairVodka).Visibility -eq 'Visible') 'sem nova oferta depois da troca; Reparar disponivel'
        Check ($cfg.LarpFolder -eq $stable -and $cfg.Get('vodka_previous','') -eq $old -and (Get-ChildItem $cfg.BackupDir -Filter '*.zip')) 'backup de seguranca, pasta anterior e LarpCity preservados'
        foreach ($name in 'data\7952987A\saves\demo\slot','data\7952987A\settings.ini','data\bindings.ini','cache\shaders\a','mods\duck-trainer\shvi\duck_trainer.cfg') {
            Check ((Get-FileHash "$old\$name").Hash -eq (Get-FileHash "$target\$name").Hash) "copia identica: $name"
        }
        Check (!(Test-Path "$target\mods\other.asi")) 'plugin extra nao foi copiado'
        $reason = ''
        try { Call (T LarpUpdater) Install @($release,$port,$null) | Out-Null } catch { $reason = $_.Exception.Message }
        Check ($reason -match 'existe a pasta' -and (Test-Path "$target\data\7952987A\saves\demo\slot")) 'recusa sobrescrever instalacao existente'
        $sidecar = Get-ChildItem "$target\shader-replace" -Filter '*.cbvs' -Recurse | Select-Object -First 1
        Remove-Item -LiteralPath $sidecar.FullName
        $reason = ''
        try { Call (T VodkaPort) CheckReady @($new) } catch { $reason = $_.Exception.Message }
        Check ($reason -match 'shaders') 'sidecar ausente bloqueia o pacote incompleto'
    }
    "vodka: $script:checks verificacoes"
} finally {
    if (Test-Path $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
