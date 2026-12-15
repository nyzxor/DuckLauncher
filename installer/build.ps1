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

# Only the verified ZIPs are cached. A previous extraction may contain extra files.
$release = 'v1.3.1'
$vodka = 'v0.7.4'
$packages = @(
    @{ Name = 'LarpCity NVIDIA'; Zip = "larp-$release-windows-FULL.zip"; Stage = 'larp'
       ZipHash = '646510D49837CAD8B7EFC6ADB5B48A7E1ABCAD36DA95A07BEE05CDE66E6DD7A8'; ExeHash = '8E0461E4868939D031B71E47AA9490D1A5B1C22535F41941280DB9664EA2DA96' },
    @{ Name = 'LarpCity AMD'; Zip = "larp-$release-amd-windows-amd-FULL.zip"; Stage = 'larp-amd'
       ZipHash = 'CC0A6FC2A5E7551D432A38A36B60C4F24F2ACA9F9630CE2B7064AAB55F50FA50'; ExeHash = 'A50D13ED91163236030E2C72CCB65831ED09431790933973930877D6AFB95B96' },
    @{ Name = 'VODKA Win64'; Zip = "vodka-$vodka-win64.zip"; Stage = 'vodka'
       ZipHash = '68840B0AB0DFD82E68D96279DC5F6E663BF672932FBD152AFBE37AD07D847E4B'; ExeHash = '306825C6F8C9197D6AD7A2BBA7AFA89EFE2220D10FEDA395C043F3854685179C' }
)
foreach ($p in $packages) {
    $zip = Join-Path $here ('vendor\' + $p.Zip)
    $dest = Join-Path $stage $p.Stage
    $url = "https://github.com/larpcity/larp/releases/download/$release/$($p.Zip)"
    $exe = Join-Path $dest 'Larp\bin\larp.exe'
    if ($p.Stage -eq 'vodka') {
        $url = "https://github.com/skuza-oss/vodka/releases/download/$vodka/vodka-win64.zip"
        $exe = Join-Path $dest 'vodka.exe'
    }
    if (!(Test-Path -LiteralPath $zip)) {
        "baixando $($p.Name)..."
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest $url -OutFile "$zip.part" -UseBasicParsing
        if ((Get-FileHash -LiteralPath "$zip.part").Hash -ne $p.ZipHash) { throw "Download incorreto: $($p.Name)" }
        Move-Item -LiteralPath "$zip.part" -Destination $zip
    }
    if ((Get-FileHash -LiteralPath $zip).Hash -ne $p.ZipHash) { throw "SHA-256 do ZIP incorreto: $($p.Name)" }
    Reset-Folder $dest
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $dest)
    if ((Get-FileHash -LiteralPath $exe).Hash -ne $p.ExeHash) { throw "Executavel diferente do oficial: $($p.Name)" }
    "verificado: $($p.Name)"
}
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
