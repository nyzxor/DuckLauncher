# Builds Duck Launcher 2.0 with the C# compiler that ships with Windows (.NET Framework 4.x, WPF). Nothing to install.
#   -Out <path>   another output file (default: ..\DuckLauncher.exe)
param([string]$Out = '', [switch]$Rtx5090)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$variantArgs = @()
if ($Rtx5090) {
    $variantArgs = @('/define:RTX5090_EDITION')
    if (-not $Out) { $Out = Join-Path (Split-Path -Parent $here) 'DuckLauncher-RTX5090-FPS.exe' }
}
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $here) 'DuckLauncher.exe' }
$art = Join-Path (Split-Path -Parent $here) 'launcher-src'   # the logo of launcher 3.x
$refs = @(
    'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll',
    'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'System.Runtime.Serialization.dll', 'System.Xml.dll', 'Microsoft.VisualBasic.dll',
    'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\WindowsBase.dll'
) | ForEach-Object { '/r:' + (Join-Path $fw $_) }
# Keep local experiments outside the release even when building in a development checkout.
$sources = 'Core','Gpu','LarpUpdate','LocalLarp','MainWindow','Online','PageMods','PageSettings','PagesMore',
    'Saves','Session','Ui','VodkaBuild','VodkaPort' | ForEach-Object { Join-Path $here "$_.cs" }
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /nowarn:1591 "/out:$Out" `
    "/win32icon:$(Join-Path $art 'logo.ico')" `
    "/resource:$(Join-Path $here 'Theme.xaml'),DuckLauncher2.Theme.xaml" `
    "/resource:$(Join-Path $here 'settings-schema.tsv'),DuckLauncher2.settings-schema.tsv" `
    "/resource:$(Join-Path $here 'vodka-schema.tsv'),DuckLauncher2.vodka-schema.tsv" `
    "/resource:$(Join-Path $art 'logo.png'),DuckLauncher2.logo.png" `
    @variantArgs @refs @sources
if ($LASTEXITCODE -ne 0) { throw 'falhou' }
"ok: $Out"
