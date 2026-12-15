# Offline: no LarpCity update request or cached package can change an installation.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$upd = $asm.GetType('DuckLauncher2.LarpUpdater'); $larpType = $asm.GetType('DuckLauncher2.LarpInstall')
function Call([string]$name, [object[]]$a) {
    $raw = New-Object object[] $a.Count
    for ($i = 0; $i -lt $a.Count; $i++) { $raw[$i] = if ($a[$i] -is [psobject]) { $a[$i].psobject.BaseObject } else { $a[$i] } }
    try { $upd.GetMethod($name, $flags).Invoke($null, $raw) } catch { throw $_.Exception.GetBaseException() }
}
$script:checks = 0; $script:failed = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if ($ok) { "ok: $what" } else { $script:failed++; "FALHOU: $what" } }
function Hashes([string]$dir) { $h = @{}; Get-ChildItem $dir -Recurse -File | ForEach-Object { $h[$_.FullName.Substring($dir.Length)] = (Get-FileHash $_.FullName).Hash }; $h }
function Same($a, $b) { if ($a.Count -ne $b.Count) { return $false }; foreach ($k in $a.Keys) { if ($a[$k] -ne $b[$k]) { return $false } }; $true }

$ports = Join-Path $env:TEMP ('duck-upd-' + [guid]::NewGuid().ToString('N'))
$old = "$ports\larp-v1.2.4"; $td = "$old\data\7952987A"
New-Item -ItemType Directory "$old\bin", "$td\saves\u\Player~x\v1", "$td\storage\cloud", "$old\cache\pipelines", "$old\mods" -Force | Out-Null
Set-Content "$old\bin\larp.exe" 'old exe'
Set-Content "$old\BUILD.txt" 'LarpCity v1.2.4 - Windows NVIDIA (FULL)'
Set-Content "$td\saves\u\Player~x\v1\0" ('save ' * 500); Set-Content "$td\saves\u\Player~x\v1\manifest" 'm'; Set-Content "$td\storage\cloud\c" 'cloud'
Set-Content "$td\settings.ini" "[picture]`nframe_rate = 30"; Set-Content "$old\game-dir.txt" 'D:\Jogo'; Set-Content "$old\cache\pipelines\p.bin" ('p' * 4000); Set-Content "$old\mods\meu.asi" 'mod'
$oldBefore = Hashes $old
$larp = [Activator]::CreateInstance($larpType, $flags, $null, @($old), $null)
$log = New-Object Collections.Generic.List[string]
$progress = [Action[string, double]] { param($text, $part) if ($log.Count -eq 0 -or $log[$log.Count - 1].Split(' ')[0] -ne $text.Split(' ')[0]) { $log.Add($text) } }
try {
    $asm.GetType('DuckLauncher2.Paths').GetField('Ports',$flags).SetValue($null,$ports)
    foreach ($amd in $false,$true) {
        $msg = ''
        try { Call 'FetchLatest' @($false,$amd) | Out-Null } catch { $msg = $_.Exception.Message }
        Check ($msg -like '*temporariamente suspensas*') "nao consulta o GitHub (AMD=$amd)"
    }

    # what GitHub's answer could go wrong with
    $json = '{"tag_name":"v9.9.9","html_url":"https://github.com/larpcity/larp/releases/tag/v9.9.9","assets":[{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/1","name":"larp-v9.9.9-amd-windows-amd-FULL.zip","size":5,"digest":"sha256:' + ('a' * 64) + '","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-amd-windows-amd-FULL.zip"},{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/2","name":"larp-v9.9.9-windows-FULL.zip","size":7,"digest":null,"browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip"}]}'
    Check (!(Call 'Parse' @($json, $false)).Sha256) 'zip sem SHA-256 publicado: nao pega o do zip AMD'
    $evil = $json.Replace('"digest":null', '"digest":"sha256:' + ('b' * 64) + '"').Replace('https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip', 'https://exemplo.invalid/larp-v9.9.9-windows-FULL.zip')
    Check (!(Call 'Parse' @($evil, $false)).ZipUrl) 'zip fora de github.com/larpcity/larp: recusado'
    Check (!(Call 'Parse' @('{"tag_name":"v2.0.0-rc.1"}', $false)).Tag) 'tag de pre-release: recusada'
    $r = Call 'Parse' @($json.Replace('"digest":null', '"digest":"sha256:' + ('b' * 64) + '"'), $false)
    Check ($r.Sha256 -eq ('b' * 64) -and !$r.Installable -and !(Call 'Newer' @($r,$larp))) 'nem um release anterior em cache gera oferta'
    $missing = [Activator]::CreateInstance($larpType,$flags,$null,@("$ports\ausente"),$null)
    foreach ($profile in $missing,$larp) {
        $msg = ''
        try { Call 'Install' @($r,$profile,$progress) | Out-Null } catch { $msg = $_.Exception.Message }
        Check ($msg -like '*temporariamente suspensas*' -and !$log.Count) "instalacao bloqueada antes de baixar ($($profile.Valid))"
    }
    Check ((Same $oldBefore (Hashes $old)) -and @(Get-ChildItem $ports -Force).Count -eq 1) 'saves, opcoes, mods, cache e pastas intactos'
} finally { Remove-Item -LiteralPath $ports -Recurse -Force -ErrorAction SilentlyContinue }
"atualizador: $script:checks verificacoes, $script:failed falharam"
exit $script:failed
