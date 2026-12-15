# Windows PowerShell: build a public launcher and its signed installer from clean inputs.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$run = Split-Path -Parent $here
$iscc = "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
if (!(Test-Path -LiteralPath $iscc)) { throw 'Inno Setup 7 nao encontrado' }
$iss = Join-Path $here 'DuckLauncher.iss'
$version = [regex]::Match([IO.File]::ReadAllText($iss), '(?m)^#define AppVersion "(\d+\.\d+\.\d+)"').Groups[1].Value
if (!$version) { throw 'AppVersion ausente' }
$stage = Join-Path $here 'stage'
New-Item -ItemType Directory -Path $stage,(Join-Path $here 'vendor') -Force | Out-Null
if ((Get-Item -LiteralPath $stage).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'stage nao pode ser um link' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Reset-Folder($dir) {
    if (Test-Path -LiteralPath $dir) {
        if ((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Link inesperado: $dir" }
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $dir | Out-Null
}

# LarpCity is local-only. Neither its downloads nor previously cached packages are build inputs.
$vodka = [regex]::Match([IO.File]::ReadAllText($iss), '(?m)^#define VodkaVersion "(v\d+\.\d+\.\d+)"').Groups[1].Value
if (!$vodka) { throw 'VodkaVersion ausente' }
$zip = Join-Path $here "vendor\vodka-$vodka-win64.zip"
$zipHash = '7470B853D01D175240AA90221274B3F174489D6C28A905CFE10DA053B3536607'
$exeHash = '515E2AF1BBC04FD883DA3E09D1CADDBEEA08D98D00512F2847443D778A55262D'
$dest = Join-Path $stage 'vodka'
if (!(Test-Path -LiteralPath $zip)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest "https://github.com/skuza-oss/vodka/releases/download/$vodka/vodka-win64.zip" -OutFile "$zip.part" -UseBasicParsing
    if ((Get-FileHash -LiteralPath "$zip.part").Hash -ne $zipHash) { throw 'Download incorreto: VODKA' }
    Move-Item -LiteralPath "$zip.part" -Destination $zip
}
if ((Get-FileHash -LiteralPath $zip).Hash -ne $zipHash) { throw 'SHA-256 do ZIP incorreto: VODKA' }
Reset-Folder $dest
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $dest)
if ((Get-FileHash -LiteralPath "$dest\vodka.exe").Hash -ne $exeHash) { throw 'Executavel diferente do oficial: VODKA' }
"verificado: VODKA Win64 $vodka"
# The public trainer profile is an allowlist, never a copy of a local installation.
$from = Join-Path $run 'profile\shvi'
$shvi = Join-Path $stage 'shvi'
Reset-Folder $shvi
foreach ($f in 'shvi_core.dll','plugins\duck_trainer.asi','natives\1794606036.json','trainer_vehicle_catalog.txt','trainer_vehicle_presets.txt') {
    $to = Join-Path $shvi $f
    New-Item -ItemType Directory (Split-Path $to) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $from $f) -Destination $to
}
# default settings: Portuguese menu, everything on, nothing from this machine
[IO.File]::WriteAllText((Join-Path $shvi 'duck_trainer.cfg'),
    "language=1`r`nmenu_left=0`r`nstatus_line=1`r`ngamepad=1`r`nsound=1`r`nexperimental=1`r`ndiscord=1`r`ndiscord_money=1`r`n", (New-Object Text.UTF8Encoding($false)))
# Always compile directly to stage, with no local or experimental build flags.
$launcher = Join-Path $stage 'DuckLauncher.exe'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $run 'launcher2\build.ps1') -Out $launcher
if ($LASTEXITCODE -ne 0) { throw 'o launcher nao compilou' }
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($launcher).FileVersion -ne "$version.0") { throw 'Versoes do launcher e do instalador divergentes' }
$sign = Join-Path $here 'sign.ps1'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sign $launcher
if ($LASTEXITCODE -ne 0) { throw 'assinatura do launcher falhou' }

# Inno signs Setup and the uninstaller with the same tool.
# (the artwork is redrawn only where the Pricedown font is at hand; otherwise the images in art\ are used as they are)
if (Test-Path (Join-Path $run 'launcher-src\pricedown.ttf')) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'art.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'arte falhou' }
}
foreach ($img in 'back.png', 'side.png', 'small.png') { if (-not (Test-Path (Join-Path $here "art\$img"))) { throw "falta art\$img" } }
& $iscc /Q ('/Sduck=powershell.exe -NoProfile -ExecutionPolicy Bypass -File $q' + $sign + '$q $f') $iss
if ($LASTEXITCODE -ne 0) { throw 'ISCC falhou' }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sign -ExportCer (Join-Path $here 'output\Slyvok-Yoshi-DuckLauncher.cer')
if ($LASTEXITCODE -ne 0) { throw 'exportacao do certificado falhou' }
$out = Get-Item -LiteralPath (Join-Path $here "output\DuckLauncher-$version-Setup.exe")
$hash = (Get-FileHash -LiteralPath $out.FullName).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($out.FullName + '.sha256', "$hash  $($out.Name)`n", [Text.Encoding]::ASCII)
'ok: {0}  ({1:N1} MiB)  SHA-256 {2}' -f $out.FullName, ($out.Length / 1MB), $hash
