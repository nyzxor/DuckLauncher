# Runs the launcher's own Larp updater (by reflection on the built exe) against the real release, in a throwaway
# "ports" folder with a made-up old install. Nothing of the real install is touched.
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
    $r = Call 'Latest' @($false)
    "release: $($r.Tag)  $($r.ZipName)  $($r.Size) bytes  sha256 $($r.Sha256)"
    Check ($r.Installable -and $r.ZipUrl -like "https://github.com/larpcity/larp/releases/download/$($r.Tag)/larp-$($r.Tag)-windows-FULL.zip") 'o release traz o zip do Windows NVIDIA, com tamanho e SHA-256'
    Check (Call 'Newer' @($r, $larp)) 'e mais novo que a 1.2.4'

    # what GitHub's answer could go wrong with
    $json = '{"tag_name":"v9.9.9","html_url":"https://github.com/larpcity/larp/releases/tag/v9.9.9","assets":[{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/1","name":"larp-v9.9.9-amd-windows-amd-FULL.zip","size":5,"digest":"sha256:' + ('a' * 64) + '","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-amd-windows-amd-FULL.zip"},{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/2","name":"larp-v9.9.9-windows-FULL.zip","size":7,"digest":null,"browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip"}]}'
    Check (-not (Call 'Parse' @($json, $false)).Installable) 'zip sem SHA-256 publicado: nao instala sozinho (e nao pega o do zip AMD)'
    $evil = $json.Replace('"digest":null', '"digest":"sha256:' + ('b' * 64) + '"').Replace('https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip', 'https://exemplo.invalid/larp-v9.9.9-windows-FULL.zip')
    Check (-not (Call 'Parse' @($evil, $false)).Installable) 'zip fora de github.com/larpcity/larp: recusado'
    Check (-not (Call 'Parse' @('{"tag_name":"v2.0.0-rc.1"}', $false)).Installable) 'tag de pre-release: recusada'

    # a download that does not match its checksum: nothing installed
    $good = $r.Sha256
    $r.GetType().GetField('Sha256').SetValue($r, ('0' * 64))
    $msg = ''; try { Call 'Install' @($r, $larp, $progress) | Out-Null } catch { $msg = $_.Exception.Message }
    Check ($msg -like '*SHA-256*' -and -not (Test-Path "$ports\larp-$($r.Tag)") -and -not (Test-Path "$ports\.duck-update")) "SHA-256 errado: recusado, sem pasta nova nem restos ($msg)"
    Check (Same $oldBefore (Hashes $old)) 'a instalacao antiga ficou intacta depois da recusa'
    $r.GetType().GetField('Sha256').SetValue($r, $good)

    # the real thing
    $log.Clear()
    $new = Call 'Install' @($r, $larp, $progress)
    "etapas: " + ($log -join ' | ')
    Check ($new -eq "$ports\larp-$($r.Tag)" -and (Test-Path "$new\bin\larp.exe") -and (Get-Item "$new\bin\larp.exe").Length -gt 5MB) "instalado em $new"
    $fresh = [Activator]::CreateInstance($larpType, $flags, $null, @($new), $null)
    Check ($fresh.Version -eq $r.Tag) "a pasta nova se identifica como $($fresh.Version)"
    Check (Same (Hashes "$td\saves") (Hashes "$new\data\7952987A\saves")) 'saves identicos na pasta nova'
    Check (Same (Hashes "$td\storage") (Hashes "$new\data\7952987A\storage")) 'storage identico'
    Check ((Get-Content "$new\data\7952987A\settings.ini" -Raw) -eq (Get-Content "$td\settings.ini" -Raw)) 'settings.ini veio junto'
    Check ((Get-Content "$new\game-dir.txt" -Raw).Trim() -eq 'D:\Jogo') 'pasta do jogo veio junto'
    Check (Test-Path "$new\cache\pipelines\p.bin") 'cache de shaders copiado'
    Check (Test-Path "$new\mods\meu.asi") 'mods vieram junto'
    Check (Same $oldBefore (Hashes $old)) 'a instalacao antiga continua intacta (nada movido nem apagado)'
    Check (-not (Test-Path "$ports\.duck-update")) 'sem restos do download'
    "larp.exe novo: $((Get-FileHash "$new\bin\larp.exe").Hash)"; Get-Content "$new\BUILD.txt" | Select-Object -First 7

    $again = Call 'Install' @($r, $larp, $progress)
    Check ($again -eq $new) 'pedido de novo com a versao ja instalada: usa a pasta, sem baixar'
} finally { Remove-Item -LiteralPath $ports -Recurse -Force -ErrorAction SilentlyContinue }
"atualizador: $script:checks verificacoes, $script:failed falharam"
exit $script:failed
