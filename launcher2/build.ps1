# Builds Duck Launcher 2.0 with the C# compiler that ships with Windows (.NET Framework 4.x, WPF). Nothing to install.
#   -Out <path>   another output file (default: ..\DuckLauncher.exe)
param([string]$Out = '')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $here) 'DuckLauncher.exe' }
$art = Join-Path (Split-Path -Parent $here) 'launcher-src'   # the logo of launcher 3.x
$refs = @(
    'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll',
    'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.VisualBasic.dll',
    'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\WindowsBase.dll'
) | ForEach-Object { '/r:' + (Join-Path $fw $_) }
$sources = Get-ChildItem -LiteralPath $here -Filter '*.cs' | ForEach-Object FullName
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /nowarn:1591 "/out:$Out" `
    "/win32icon:$(Join-Path $art 'logo.ico')" `
    "/resource:$(Join-Path $here 'Theme.xaml'),DuckLauncher2.Theme.xaml" `
    "/resource:$(Join-Path $here 'settings-schema.tsv'),DuckLauncher2.settings-schema.tsv" `
    "/resource:$(Join-Path $art 'logo.png'),DuckLauncher2.logo.png" `
    @refs @sources
if ($LASTEXITCODE -ne 0) { throw 'falhou' }
"ok: $Out"
