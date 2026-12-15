# Checks the Graphics page's presets on the built exe (by reflection): every line names an option Larp has, with a
# value it accepts, and PresetHeld tells which preset a set of files holds.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-presets.ps1 -Exe <DuckLauncher.exe>
param([string]$Exe)
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile($Exe)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$schema = $asm.GetType('DuckLauncher2.Schema'); [void]$schema.GetMethod('Load', $flags).Invoke($null, $null)
$win = $asm.GetType('DuckLauncher2.MainWindow')
$script:checks = 0; $script:failed = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if (-not $ok) { $script:failed++; "FALHOU: $what" } }
$names = 'PresetStable', 'PresetSmooth', 'PresetSmoothAmd', 'PresetTopCard'
if ($win.GetField('Preset5070Ti', $flags)) { $names += 'Preset5070Ti' }
if ($win.GetField('Preset5090Light', $flags)) { $names += 'Preset5090Light', 'Preset5090Balanced', 'Preset5090Quality' }
$sets = @{}; foreach ($n in $names) { $sets[$n] = [string[]]$win.GetField($n, $flags).GetValue($null) }

# 1. every line is an option of the schema, with one of its values (empty = back to default)
foreach ($n in $names) {
    foreach ($e in $sets[$n]) {
        $slash = $e.IndexOf('/'); $eq = $e.IndexOf('=')
        $o = $schema.GetMethod('Find', $flags).Invoke($null, [object[]]@($e.Substring(0, $slash), $e.Substring($slash + 1, $eq - $slash - 1)))
        $val = $e.Substring($eq + 1)
        Check ($null -ne $o -and ($val -eq '' -or $o.Values -contains $val)) "${n}: $e"
    }
}

# 2. which preset is held, from what the files say
$list = New-Object 'System.Collections.Generic.List[string[]]'
foreach ($n in $names) { $list.Add($sets[$n]) }; $list.Add($null)   # null: "Padrão do Larp"
$held = $win.GetMethod('PresetHeld', $flags)
$none = $win.GetField('NoPreset', $flags).GetValue($null)
function Held([hashtable]$files) {
    $read = [Func[string, string, string]] { param($store, $key) $v = $files["$store/$key"]; if ($null -eq $v) { '' } else { $v } }
    $a = New-Object object[] 2; $a[0] = $list.psobject.BaseObject; $a[1] = $read.psobject.BaseObject
    @{ v = $held.Invoke($null, $a) }
}
function AsFiles([string[]]$lines) { $h = @{}; foreach ($e in $lines) { $eq = $e.IndexOf('='); if ($e.Substring($eq + 1)) { $h[$e.Substring(0, $eq)] = $e.Substring($eq + 1) } }; $h }
Check ($null -eq (Held @{}).v) 'tudo no padrao: Padrao do Larp'
foreach ($n in $names) { Check ([object]::ReferenceEquals((Held (AsFiles $sets[$n])).v, $sets[$n])) "arquivos como o preset ${n}: e ele" }
$mixed = AsFiles $sets['PresetTopCard']; $mixed['settings/frame_generation'] = '2x'
Check ([object]::ReferenceEquals((Held $mixed).v, $none)) 'uma opcao do preset mudada a mao: nenhum marcado'
$extra = AsFiles $sets['PresetStable']; $extra['settings/resolution'] = '1920x1080'; $extra['settings/motion_blur'] = 'off'
Check ([object]::ReferenceEquals((Held $extra).v, $sets['PresetStable'])) 'Estavel com a resolucao do jogador: continua Estavel'
$after = AsFiles $sets['PresetTopCard']; foreach ($e in $sets['PresetStable']) { $eq = $e.IndexOf('='); if ($e.Substring($eq + 1)) { $after[$e.Substring(0, $eq)] = $e.Substring($eq + 1) } else { $after.Remove($e.Substring(0, $eq)) } }
Check ([object]::ReferenceEquals((Held $after).v, $sets['PresetStable'])) 'do RTX 5090 para o Estavel: fica o Estavel, nao os dois'
Check ($after['settings/upscaler_mode'] -eq $null -and $after['settings/frame_generation'] -eq 'off') 'e o Estavel desfaz o DLAA e a geracao de quadros'
"presets: $script:checks verificacoes, $script:failed falharam"
exit $script:failed
