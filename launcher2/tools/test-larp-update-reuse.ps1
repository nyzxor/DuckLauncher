param([string]$Exe)
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFile($Exe); $flags=[Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$upd=$asm.GetType('DuckLauncher2.LarpUpdater'); $larpType=$asm.GetType('DuckLauncher2.LarpInstall')
$script:fail=0; function Check([bool]$ok,[string]$what){ if($ok){"ok: $what"}else{$script:fail++;"FALHOU: $what"} }
function Hashes([string]$dir){ $h=@{}; Get-ChildItem $dir -Recurse -File | % { $h[$_.FullName.Substring($dir.Length)]=(Get-FileHash $_.FullName).Hash }; $h }
function Same($a,$b){ if($a.Count -ne $b.Count){return $false}; foreach($k in $a.Keys){ if($a[$k] -ne $b[$k]){return $false} }; $true }
$ports=Join-Path $env:TEMP ('duck-upd-'+[guid]::NewGuid().ToString('N')); $old="$ports\larp-v1.2.4"; $new="$ports\larp-v9.9.9"; $td="$old\data\7952987A"
New-Item -ItemType Directory "$old\bin","$td\saves\u\v1","$td\storage\c","$old\cache","$new\bin" -Force | Out-Null
Set-Content "$old\bin\larp.exe" 'old'; Set-Content "$old\BUILD.txt" 'LarpCity v1.2.4 - Windows NVIDIA (FULL)'; Set-Content "$td\saves\u\v1\0" ('save '*300); Set-Content "$td\storage\c\x" 'st'; Set-Content "$td\settings.ini" '[picture]'; Set-Content "$old\game-dir.txt" 'D:\Jogo'; Set-Content "$old\cache\p.bin" 'cache'
# the newer version, as the installer leaves it: the package, no saves
Set-Content "$new\bin\larp.exe" 'new'; Set-Content "$new\BUILD.txt" 'LarpCity v9.9.9 - Windows NVIDIA (FULL)'
$installed=Join-Path $PSScriptRoot '..\..\installer\stage\larp\Larp'
if (!(Test-Path -LiteralPath "$installed\bin\update-from-old-folder.ps1")) { $installed=$larpType.GetMethod('Detect',$flags).Invoke($null,$null) }
Copy-Item -LiteralPath (Join-Path $installed 'bin\update-from-old-folder.ps1') -Destination "$new\bin\"
$json='{"tag_name":"v9.9.9","assets":[{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/2","name":"larp-v9.9.9-windows-FULL.zip","size":7,"digest":"sha256:'+('b'*64)+'","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip"}]}'
$r=$upd.GetMethod('Parse',$flags).Invoke($null,[object[]]@($json, $false))
$larp=[Activator]::CreateInstance($larpType,$flags,$null,@($old),$null)
$steps=New-Object Collections.Generic.List[string]; $progress=[Action[string,double]]{ param($a,$b) $steps.Add($a) }
function Install { try { $upd.GetMethod('Install',$flags).Invoke($null,@($r,$larp,$progress)) } catch { throw $_.Exception.GetBaseException() } }
try {
  $oldBefore=Hashes $old
  $got=Install
  Check ($got -eq $new) 'pasta da versao ja instalada: usada como esta, sem baixar'
  Check (Same (Hashes "$td\saves") (Hashes "$new\data\7952987A\saves")) 'os saves foram levados para ela'
  Check ((Test-Path "$new\cache\p.bin") -and (Get-Content "$new\game-dir.txt" -Raw).Trim() -eq 'D:\Jogo') 'cache e pasta do jogo tambem'
  Check ((Get-Content "$new\bin\larp.exe") -eq 'new') 'o programa dela nao foi trocado'
  Check (Same $oldBefore (Hashes $old)) 'a instalacao antiga ficou intacta'
  Set-Content "$new\data\7952987A\saves\u\v1\0" 'jogado na versao nova'; $steps.Clear()
  $got=Install
  Check ($got -eq $new -and (Get-Content "$new\data\7952987A\saves\u\v1\0") -eq 'jogado na versao nova' -and $steps.Count -eq 0) 'de novo, ja com saves la: nada e copiado por cima'
  Remove-Item "$new" -Recurse -Force; New-Item -ItemType Directory "$new\outra" -Force | Out-Null
  $msg=''; try { Install | Out-Null } catch { $msg=$_.Exception.Message }
  Check ($msg -like '*existe a pasta*' -and (Test-Path "$new\outra")) 'pasta com esse nome que nao e o Larp: recusa, sem mexer nela'
} finally { Remove-Item $ports -Recurse -Force -ErrorAction SilentlyContinue }
exit $script:fail
