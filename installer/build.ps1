# Builds the Duck Launcher installer: output\DuckLauncher-<version>-Setup.exe
#   1. downloads the official Larp package to vendor\ if it is not there, checks it and unpacks it to stage\larp
#   2. stages a clean Duck Trainer profile (no logs, backups or personal settings) in stage\shvi
#   3. draws the artwork (art.ps1)   4. compiles DuckLauncher.iss with Inno Setup
# The launcher itself (..\DuckLauncher.exe) is built by ..\launcher2\build.ps1; done here when the exe is missing.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$run = Split-Path -Parent $here
$zip = Join-Path $here 'vendor\larp-v1.3.0-windows-FULL.zip'
$zipHash = '4B8E5AA91FEB90FF199679624EFEF402DC9864D11773533FC7D075D734873BE7'
$exeHash = '486050EC3B81A4688138F298DB549116249FFE67E558EEB55B51638903C4115C'
$iscc = @("$env:ProgramFiles\Inno Setup 7\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup nao encontrado' }

# 1. Larp
$larp = Join-Path $here 'stage\larp'
$exe = Join-Path $larp 'Larp\bin\larp.exe'
if (-not (Test-Path $exe) -or (Get-FileHash $exe).Hash -ne $exeHash) {
    if (-not (Test-Path $zip)) {
        # the official package, straight from LarpCity's release (about 128 MB); its SHA-256 is checked below
        'baixando o LarpCity v1.3.0...'
        New-Item -ItemType Directory (Split-Path $zip) -Force | Out-Null
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest 'https://github.com/larpcity/larp/releases/download/v1.3.0/larp-v1.3.0-windows-FULL.zip' -OutFile "$zip.part" -UseBasicParsing
        Move-Item "$zip.part" $zip -Force
    }
    if ((Get-FileHash $zip).Hash -ne $zipHash) { throw 'o zip do Larp nao e o oficial (SHA-256 diferente)' }
    if (Test-Path $larp) { Remove-Item $larp -Recurse -Force }
    Expand-Archive -LiteralPath $zip -DestinationPath $larp
    if ((Get-FileHash $exe).Hash -ne $exeHash) { throw 'larp.exe diferente do oficial' }
}

# 2. trainer
$from = Join-Path $run 'profile\shvi'
$shvi = Join-Path $here 'stage\shvi'
if (Test-Path $shvi) { Remove-Item $shvi -Recurse -Force }
foreach ($f in Get-ChildItem $from -Recurse -File) {
    if ($f.Name -match '\.bak|\.log$|\.cfg$') { continue }
    $to = Join-Path $shvi $f.FullName.Substring($from.Length + 1)
    New-Item -ItemType Directory (Split-Path $to) -Force | Out-Null
    Copy-Item $f.FullName $to
}
# default settings: Portuguese menu, everything on, nothing from this machine
[IO.File]::WriteAllText((Join-Path $shvi 'duck_trainer.cfg'),
    "language=1`r`nmenu_left=0`r`nstatus_line=1`r`ngamepad=1`r`nsound=1`r`nexperimental=1`r`ndiscord=1`r`ndiscord_money=1`r`n", (New-Object Text.UTF8Encoding($false)))
foreach ($need in 'shvi_core.dll', 'plugins\duck_trainer.asi') { if (-not (Test-Path (Join-Path $shvi $need))) { throw "falta $need" } }
if (-not (Test-Path (Join-Path $run 'DuckLauncher.exe'))) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $run 'launcher2\build.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'o launcher nao compilou' }
}

# the launcher, signed (a copy: the one in use may be open)
$sign = Join-Path $here 'sign.ps1'
Copy-Item (Join-Path $run 'DuckLauncher.exe') (Join-Path $here 'stage\DuckLauncher.exe') -Force
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sign (Join-Path $here 'stage\DuckLauncher.exe')
if ($LASTEXITCODE -ne 0) { throw 'assinatura do launcher falhou' }

# 3. art   4. installer (Inno signs Setup and the uninstaller with the same tool)
# (the artwork is redrawn only where the Pricedown font is at hand; otherwise the images in art\ are used as they are)
if (Test-Path (Join-Path $run 'launcher-src\pricedown.ttf')) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'art.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'arte falhou' }
}
foreach ($img in 'back.png', 'side.png', 'small.png') { if (-not (Test-Path (Join-Path $here "art\$img"))) { throw "falta art\$img" } }
& $iscc /Q ('/Sduck=powershell.exe -NoProfile -ExecutionPolicy Bypass -File $q' + $sign + '$q $f') (Join-Path $here 'DuckLauncher.iss')
if ($LASTEXITCODE -ne 0) { throw 'ISCC falhou' }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sign -ExportCer (Join-Path $here 'output\Slyvok-Yoshi-DuckLauncher.cer')
$out = Get-ChildItem (Join-Path $here 'output') -Filter '*-Setup.exe' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
'ok: {0}  ({1:N1} MB)  SHA-256 {2}' -f $out.FullName, ($out.Length / 1MB), (Get-FileHash $out.FullName).Hash
