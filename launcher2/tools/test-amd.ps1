# Checks the launcher's AMD Radeon support on the built exe (by reflection): the card picked, the package a Larp
# folder is, and the updater taking the AMD package of the real release (downloaded into a throwaway folder).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-amd.ps1 -Exe <DuckLauncher.exe> [-Download]
param([string]$Exe, [switch]$Download)
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$gpu = $asm.GetType('DuckLauncher2.Gpu'); $cardType = $asm.GetType('DuckLauncher2.Gpu+Card')
$upd = $asm.GetType('DuckLauncher2.LarpUpdater'); $larpType = $asm.GetType('DuckLauncher2.LarpInstall')
$script:checks = 0; $script:failed = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if ($ok) { "ok: $what" } else { $script:failed++; "FALHOU: $what" } }
function Card([string]$name, [string]$vendor, [long]$mb) { $c = [Activator]::CreateInstance($cardType); $c.Name = $name; $c.Vendor = $vendor; $c.VramMb = $mb; $c }
function Pick([object[]]$cards) {
    $list = [Activator]::CreateInstance(([System.Collections.Generic.List`1]).MakeGenericType($cardType))
    foreach ($c in $cards) { $list.Add($c.psobject.BaseObject) }
    $a = New-Object object[] 1; $a[0] = $list
    $gpu.GetMethod('Pick', $flags).Invoke($null, $a)
}
function Larp([string]$dir) { [Activator]::CreateInstance($larpType, $flags, $null, @($dir), $null) }
function Call([string]$name, [object[]]$a) {
    $raw = New-Object object[] $a.Count
    for ($i = 0; $i -lt $a.Count; $i++) { $raw[$i] = if ($a[$i] -is [psobject]) { $a[$i].psobject.BaseObject } else { $a[$i] } }
    try { $upd.GetMethod($name, $flags).Invoke($null, $raw) } catch { throw $_.Exception.GetBaseException() }
}

# --- the card
$vendorOf = $gpu.GetMethod('VendorOf', $flags)
Check ($vendorOf.Invoke($null, @('pci\ven_10de&dev_2c05')) -eq 'nvidia' -and $vendorOf.Invoke($null, @('PCI\VEN_1002&DEV_164E')) -eq 'amd' -and $vendorOf.Invoke($null, @('PCI\VEN_8086&DEV_1')) -eq 'intel' -and $vendorOf.Invoke($null, @('Root\Parsec\VDA')) -eq '') 'fabricante pelo id do dispositivo'
Check ((Pick @((Card 'AMD Radeon(TM) Graphics' 'amd' 512), (Card 'NVIDIA GeForce RTX 5070 Ti' 'nvidia' 16303), (Card 'Parsec Virtual Display Adapter' '' 0))).Vendor -eq 'nvidia') 'placa NVIDIA ao lado do video integrado do Ryzen: NVIDIA'
Check ((Pick @((Card 'Intel(R) UHD Graphics 770' 'intel' 1024), (Card 'AMD Radeon RX 9060 XT' 'amd' 16311))).Name -eq 'AMD Radeon RX 9060 XT') 'Radeon ao lado do video integrado da Intel: Radeon'
Check ((Pick @((Card 'Intel(R) UHD Graphics' 'intel' 8192), (Card 'AMD Radeon RX 6600' 'amd' 8176))).Vendor -eq 'amd') 'NVIDIA ou AMD vem antes, mesmo com menos memoria'
Check ((Pick @()).Name -eq '') 'sem placa lida: vazio, sem erro'
$best = $gpu.GetProperty('Best', $flags).GetValue($null, $null)
"  este PC: $($best.Name) | $($best.Vendor) | $($best.VramMb) MB"
Check ($best.Name.Length -gt 0) 'a placa deste PC foi lida'

# --- which package a folder is
$dir = Join-Path $env:TEMP ('duck-amd-' + [guid]::NewGuid().ToString('N'))
try {
    foreach ($p in @('n', 'LarpCity v1.3.0 - Windows NVIDIA (FULL)'), @('a', 'LarpCity v1.3.0-amd - Windows AMD (FULL)')) {
        New-Item -ItemType Directory "$dir\$($p[0])\bin" -Force | Out-Null; Set-Content "$dir\$($p[0])\bin\larp.exe" 'x'; Set-Content "$dir\$($p[0])\BUILD.txt" $p[1]
    }
    $n = Larp "$dir\n"; $a = Larp "$dir\a"
    Check (-not $n.Amd -and $n.Name -eq 'LarpCity v1.3.0') "pacote NVIDIA reconhecido ($($n.Name))"
    Check ($a.Amd -and $a.Name -like 'LarpCity v1.3.0*AMD' -and $a.Name -notlike '*-amd*') "pacote AMD reconhecido ($($a.Name))"
    Set-Content "$dir\a\BUILD.txt" 'LarpCity v1.3.1 - Windows AMD (FULL)'
    $newAmd = Larp "$dir\a"
    Check ($newAmd.Amd -and $newAmd.Name -like 'LarpCity v1.3.1*AMD') 'pacote AMD 1.3.1 reconhecido sem sufixo no numero'
    Check ($larpType.GetMethod('VersionOf', $flags).Invoke($null, @($a.Version)) -eq $larpType.GetMethod('VersionOf', $flags).Invoke($null, @($n.Version))) 'os dois sao a mesma versao'

    # --- the updater: the AMD asset of a release, not the NVIDIA one
    $json = '{"tag_name":"v9.9.9","assets":[' +
        '{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/1","name":"larp-v9.9.9-amd-windows-amd-FULL.zip","size":5,"digest":"sha256:' + ('a' * 64) + '","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-amd-windows-amd-FULL.zip"},' +
        '{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/2","name":"larp-v9.9.9-windows-FULL.zip","size":7,"digest":"sha256:' + ('b' * 64) + '","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip"}]}'
    $ra = Call 'Parse' @($json, $true); $rn = Call 'Parse' @($json, $false)
    Check ($ra.Amd -and $ra.ZipName -eq 'larp-v9.9.9-amd-windows-amd-FULL.zip' -and $ra.Sha256 -eq ('a' * 64) -and $ra.FolderName -eq 'larp-v9.9.9-amd') 'release: pacote AMD escolhido, pasta larp-<versao>-amd'
    Check (-not $rn.Amd -and $rn.ZipName -eq 'larp-v9.9.9-windows-FULL.zip' -and $rn.Sha256 -eq ('b' * 64) -and $rn.FolderName -eq 'larp-v9.9.9') 'release: pacote NVIDIA continua o mesmo'

    if ($Download) {
        # an older AMD install with a save, updated from the real release
        $old = "$dir\ports\larp-v1.2.4-amd"; $td = "$old\data\7952987A"
        New-Item -ItemType Directory "$old\bin", "$td\saves\u\v1" -Force | Out-Null
        Set-Content "$old\bin\larp.exe" 'old'; Set-Content "$old\BUILD.txt" 'LarpCity v1.2.4-amd - Windows AMD (FULL)'; Set-Content "$td\saves\u\v1\0" ('save ' * 200); Set-Content "$old\game-dir.txt" 'D:\Jogo'
        $r = Call 'Latest' @($true)
        "  release: $($r.Tag)  $($r.ZipName)  $($r.Size) bytes"
        Check ($r.Installable -and $r.ZipName -eq "larp-$($r.Tag)-amd-windows-amd-FULL.zip") 'o release real traz o zip AMD com SHA-256'
        Check (Call 'Newer' @($r, (Larp $old))) 'e mais novo que a 1.2.4 AMD'
        $progress = [Action[string, double]] { param($t, $p) }
        $new = Call 'Install' @($r, (Larp $old), $progress)
        $fresh = Larp $new
        Check ($new -eq "$dir\ports\larp-$($r.Tag)-amd" -and $fresh.Amd) "instalado em $(Split-Path $new -Leaf), e e o pacote AMD ($($fresh.Name))"
        Check ((Get-Content "$new\BUILD.txt" -TotalCount 1) -like '*Windows AMD*') 'BUILD.txt do pacote AMD'
        Check ((Get-FileHash "$new\data\7952987A\saves\u\v1\0").Hash -eq (Get-FileHash "$td\saves\u\v1\0").Hash) 'o save foi junto, identico'
        Check ((Get-Content "$old\bin\larp.exe") -eq 'old') 'a instalacao antiga ficou intacta'
        "  larp.exe AMD: $((Get-FileHash "$new\bin\larp.exe").Hash)"
    }
} finally { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
"amd: $script:checks verificacoes, $script:failed falharam"
exit $script:failed
