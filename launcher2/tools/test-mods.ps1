# Checks the launcher's Mods code (by reflection on the built exe) on a throwaway Larp folder and game folder.
param([string]$Exe, [switch]$Download)
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$T = { param($n) $asm.GetType("DuckLauncher2.$n") }
$mods = & $T 'Mods'; $larpType = & $T 'LarpInstall'; $cfgType = & $T 'Config'; $sess = & $T 'GameSession'
function Call([string]$name, [object[]]$a) { $raw = New-Object object[] $a.Count; for ($i = 0; $i -lt $a.Count; $i++) { $raw[$i] = if ($a[$i] -is [psobject]) { $a[$i].psobject.BaseObject } else { $a[$i] } }; try { $mods.GetMethod($name, $flags).Invoke($null, $raw) } catch { throw $_.Exception.GetBaseException() } }
$script:checks = 0; $script:failed = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if (-not $ok) { $script:failed++; "FALHOU: $what" } }

$dir = Join-Path $env:TEMP ('duck-mods-' + [guid]::NewGuid().ToString('N'))
$root = "$dir\larp"; $game = "$dir\game"
New-Item -ItemType Directory "$root\bin", "$root\mods", "$root\bin\mods", "$game\mods\carros\data", "$game\mods\velho.disabled", "$game\mods\.state" -Force | Out-Null
Set-Content "$root\bin\larp.exe" 'x'; Set-Content "$game\mods\carros\data\a.meta" 'x'; Set-Content "$game\mods\carros\b.xml" 'x'
Set-Content "$root\mods\menu.dll" 'aa'; Set-Content "$root\mods\velho.asi.off" 'b'; Set-Content "$root\mods\leia.txt" 'c'; Set-Content "$root\bin\mods\menu.dll" 'dup'
$larp = [Activator]::CreateInstance($larpType, $flags, $null, @($root), $null)
try {
    # --- native mods
    $list = Call 'ListNative' @($larp)
    Check ($list.Count -eq 3) "lista: 3 mods nativos, o .txt fica de fora ($($list.Count))"
    $menu = $list | Where-Object { $_.Name -eq 'menu.dll' -and $_.Dir -eq "$root\mods" }
    $old = $list | Where-Object { $_.Name -eq 'velho.asi' }
    Check ($menu.On -and -not $old.On) 'ligado e desligado lidos pelo nome do arquivo'
    Call 'SetNative' @($menu, $false)
    Check ((Test-Path "$root\mods\menu.dll.off") -and -not (Test-Path "$root\mods\menu.dll")) 'desligar renomeia para .off'
    $menu = (Call 'ListNative' @($larp)) | Where-Object { $_.Name -eq 'menu.dll' -and $_.Dir -eq "$root\mods" }
    Call 'SetNative' @($menu, $true)
    Check ((Test-Path "$root\mods\menu.dll") -and -not (Test-Path "$root\mods\menu.dll.off") -and (Get-Content "$root\mods\menu.dll") -eq 'aa') 'ligar devolve o nome, mesmo conteudo'
    Call 'SetNative' @($old, $true)
    Check (Test-Path "$root\mods\velho.asi") 'ligar um .asi desligado'
    Set-Content "$dir\novo.asi" 'novo'; Set-Content "$dir\nao.exe" 'x'
    Check ((Call 'AddNative' @($larp, "$dir\novo.asi")) -eq "$root\mods\novo.asi" -and (Test-Path "$dir\novo.asi")) 'adicionar copia para <larp>\mods e mantem o original'
    $refused = $false; try { Call 'AddNative' @($larp, "$dir\novo.asi") } catch { $refused = $true }
    Check $refused 'adicionar de novo o mesmo nome: recusado, sem sobrescrever'
    $refused = $false; try { Call 'AddNative' @($larp, "$dir\nao.exe") } catch { $refused = $true }
    Check ($refused -and -not (Test-Path "$root\mods\nao.exe")) 'so .dll e .asi entram'

    # --- file mods
    $fm = Call 'ListFileMods' @($game)
    Check ($fm.Count -eq 2) "mods de arquivos: 2 (a pasta .state fica de fora) ($($fm.Count))"
    $cars = $fm | Where-Object { $_.Name -eq 'carros' }; $velho = $fm | Where-Object { $_.Name -eq 'velho' }
    Check ($cars.On -and $cars.Files -eq 2 -and -not $velho.On) 'ligado, contagem de arquivos e .disabled'
    Call 'SetFileMod' @($cars, $false)
    Check ((Test-Path "$game\mods\carros.disabled\data\a.meta") -and -not (Test-Path "$game\mods\carros")) 'desligar renomeia a pasta para .disabled, conteudo intacto'
    $cars = (Call 'ListFileMods' @($game)) | Where-Object { $_.Name -eq 'carros' }
    Call 'SetFileMod' @($cars, $true)
    Check (Test-Path "$game\mods\carros\b.xml") 'ligar devolve o nome'
    Check ((Call 'ListFileMods' @("$dir\nada")).Count -eq 0) 'pasta de jogo sem mods: lista vazia, sem erro'

    # --- what the game is started with
    $build = $sess.GetMethod('BuildEnv', $flags); $map = $cfgType.GetField('map', $flags)
    function Env([hashtable]$values) {
        $cfg = [Activator]::CreateInstance($cfgType, $true); $d = $map.GetValue($cfg); foreach ($k in $values.Keys) { $d[$k] = $values[$k] }
        $r = @{}; foreach ($kv in $build.Invoke($null, @($cfg, $larp))) { $r[$kv.Key] = $kv.Value }; $r
    }
    # while the Mods page is "Em breve" (MainWindow.ModsPageReady false), none of its switches reaches the game
    $ready = [bool]$asm.GetType('DuckLauncher2.MainWindow').GetProperty('ModsPageReady', $flags).GetValue($null, $null)
    "pagina de mods pronta: $ready"
    $e = Env @{ game = $game }
    Check (-not $e.ContainsKey('LARP_NO_MODS') -and -not $e.ContainsKey('DUCK_DEV') -and -not $e.ContainsKey('OPENRAGE_GAME_DIR')) 'padrao: nada de mods nem de dev no ambiente'
    Check ((Env @{ mods = '0'; game = $game }).ContainsKey('LARP_NO_MODS') -eq $ready) 'mods desligados: LARP_NO_MODS=1 so com a pagina pronta'
    Check (-not (Env @{ duck_dev = '1' }).ContainsKey('DUCK_DEV')) 'servidor de dev sem o modo dev: nao vai'
    Check ((Env @{ duck_dev = '1'; dev_mode = '1' }).ContainsKey('DUCK_DEV') -eq $ready) 'modo dev + servidor de dev: DUCK_DEV=1 so com a pagina pronta'
    Check (-not (Env @{ duck_dev = '1'; dev_mode = '1'; trainer = '0' }).ContainsKey('DUCK_DEV')) 'sem trainer nao ha servidor de dev'
    Set-Content "$root\mods\or_loader.dll" 'loader'
    Check ((Env @{ game = $game })['OPENRAGE_GAME_DIR'] -eq $game) 'com o loader: OPENRAGE_GAME_DIR aponta para o jogo'
    Check ((Env @{ game = $game; mods = '0' }).ContainsKey('OPENRAGE_GAME_DIR') -eq (-not $ready)) 'mods desligados: sem OPENRAGE_GAME_DIR (com a pagina pronta)'
    Rename-Item "$root\mods\or_loader.dll" 'or_loader.dll.off'
    Check (-not (Env @{ game = $game }).ContainsKey('OPENRAGE_GAME_DIR')) 'loader desligado nao conta'
    Remove-Item "$root\mods\or_loader.dll.off"

    # --- the loader, from its real release
    if ($Download) {
        $tag = Call 'InstallLoader' @($larp)
        $dll = "$root\mods\or_loader.dll"
        $bytes = [IO.File]::ReadAllBytes($dll)
        Check ($tag -and $bytes.Length -gt 20000 -and $bytes[0] -eq 0x4D -and $bytes[1] -eq 0x5A) "loader baixado do release $tag e e uma DLL ($($bytes.Length) bytes)"
        Check ((Call 'LoaderVersion' @($larp)) -eq $tag -and (Call 'LoaderActive' @($larp))) 'versao gravada e loader ativo'
        $stamp = Get-Content "$root\mods\or_loader.txt" -Raw
        Check ($stamp -match 'zip sha256 [0-9a-f]{64}' -and $stamp -match ('sha256 ' + (Get-FileHash $dll).Hash.ToLower())) 'o carimbo traz os SHA-256 do zip e da DLL'
        "  loader: openrage $tag, $($bytes.Length) bytes"
        Call 'RemoveLoader' @($larp)
        Check (-not (Test-Path $dll) -and -not (Test-Path "$root\mods\or_loader.txt") -and (Test-Path "$root\mods\menu.dll")) 'remover tira so o loader'
    }
} finally { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
"mods: $script:checks verificacoes, $script:failed falharam"
exit $script:failed
