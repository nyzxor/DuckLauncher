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
# Another local version must not be silently selected or filled with the first one's saves.
Set-Content "$new\bin\larp.exe" 'new'; Set-Content "$new\BUILD.txt" 'LarpCity v9.9.9 - Windows NVIDIA (FULL)'
$json='{"tag_name":"v9.9.9","assets":[{"url":"https://api.github.com/repos/larpcity/larp/releases/assets/2","name":"larp-v9.9.9-windows-FULL.zip","size":7,"digest":"sha256:'+('b'*64)+'","browser_download_url":"https://github.com/larpcity/larp/releases/download/v9.9.9/larp-v9.9.9-windows-FULL.zip"}]}'
$r=$upd.GetMethod('Parse',$flags).Invoke($null,[object[]]@($json, $false))
$larp=[Activator]::CreateInstance($larpType,$flags,$null,@($old),$null)
$steps=New-Object Collections.Generic.List[string]; $progress=[Action[string,double]]{ param($a,$b) $steps.Add($a) }
function Install { try { $upd.GetMethod('Install',$flags).Invoke($null,@($r,$larp,$progress)) } catch { throw $_.Exception.GetBaseException() } }
try {
  $before=Hashes $ports
  $msg=''; try { Install | Out-Null } catch { $msg=$_.Exception.Message }
  Check ($msg -like '*temporariamente suspensas*' -and !$steps.Count) 'nem um destino pronto permite migracao automatica'
  Check (Same $before (Hashes $ports)) 'nenhum dado copiado entre perfis'
  $ini="$ports\duck-launcher2.ini"
  $legacy="$ports\duck-launcher.ini"
  foreach ($entry in @{Dir=$ports;Ports=$ports;ConfigFile=$ini;LegacyConfig=$legacy;LogFile="$ports\test.log"}.GetEnumerator()) {
    $asm.GetType('DuckLauncher2.Paths').GetField($entry.Key,$flags).SetValue($null,$entry.Value.PSObject.BaseObject)
  }
  function Load { $asm.GetType('DuckLauncher2.Config').GetMethod('Load',$flags).Invoke($null,$null) }
  [IO.File]::WriteAllText($ini,"port=larp`nlarp_folder=$old`nlarp_duck_phone=1`n")
  $cfg=Load
  Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $old) 'pasta configurada tem prioridade sobre versao maior'
  [IO.File]::WriteAllText($ini,"port=larp`nlarp_folder=$ports\ausente`nlarp_previous=$old`nlarp_duck_phone=1`n")
  $cfg=Load
  Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $old) 'recupera perfil anterior ainda instalado'
  [IO.File]::WriteAllText($ini,"port=larp`nlarp_folder=$ports\ausente`nlarp_duck_phone=1`n")
  [IO.File]::WriteAllText($legacy,"larp_folder=$old`n")
  $cfg=Load
  Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $old) 'caminho legado valido tem prioridade sobre busca automatica'
  Remove-Item -LiteralPath "$old\bin\larp.exe"
  $cfg=Load
  Check (!$cfg.Vodka -and $cfg.LarpFolder -eq $new) 'descobre outra instalacao quando o caminho fica obsoleto'
  [IO.File]::WriteAllText("$new\vodka.exe",'mixed')
  New-Item -ItemType Directory "$ports\.duck-update-temp\bin" -Force | Out-Null
  [IO.File]::WriteAllText("$ports\.duck-update-temp\bin\larp.exe",'partial')
  $cfg=Load
  Check ($cfg.Vodka -and (Get-Content $ini) -contains 'port=vodka') 'instalacao mista e extracao temporaria nao habilitam o LarpCity'
  Check ($cfg.Flag('larp_duck_phone',$false) -and (Test-Path "$td\saves\u\v1\0")) 'preferencias e saves preservados mesmo sem o executavel'
  Remove-Item -LiteralPath "$new\vodka.exe"
  $cfg=Load
  Check ($cfg.Vodka -and $cfg.LarpFolder -eq $new) 'o retorno do LarpCity nao forca a troca do VODKA'
  Remove-Item -LiteralPath $ini,$legacy,"$new\bin\larp.exe"
  $cfg=Load
  Check ($cfg.Vodka -and (Get-Content $ini) -contains 'port=vodka') 'sem configuracao e sem LarpCity tambem inicia no VODKA'
} finally { Remove-Item $ports -Recurse -Force -ErrorAction SilentlyContinue }
exit $script:fail
