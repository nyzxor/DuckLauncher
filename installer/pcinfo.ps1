# Reads what the installer shows on its "Seu PC" page and writes it as key=value lines (ASCII) to -Out:
#   gpu, vendor (nvidia | amd | intel | other), vram_mb, cpu, cores, ram_gb
# The card: an NVIDIA or AMD one before anything else, and of those the one with the most memory (so a
# processor's built-in graphics does not win over the card beside it). Memory comes from the driver's 64-bit
# registry value: WMI's AdapterRAM stops at 4 GB. Nothing leaves the PC.
param([string]$Out)
$ErrorActionPreference = 'SilentlyContinue'
$cards = @()
$class = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}'
foreach ($k in Get-ChildItem $class) {
    if ($k.PSChildName -notmatch '^\d{4}$') { continue }
    $p = Get-ItemProperty $k.PSPath
    if (-not $p.DriverDesc) { continue }
    [int64]$bytes = 0
    $q = $p.'HardwareInformation.qwMemorySize'
    if ($q -is [byte[]] -and $q.Length -ge 8) { $bytes = [BitConverter]::ToInt64($q, 0) }
    elseif ($null -ne $q) { $bytes = [int64]$q }
    else {
        $m = $p.'HardwareInformation.MemorySize'
        if ($m -is [byte[]] -and $m.Length -ge 4) { $bytes = [BitConverter]::ToUInt32($m, 0) }
        elseif ($null -ne $m) { $bytes = [int64]([uint32]$m) }
    }
    $id = ([string]$p.MatchingDeviceId).ToLower()
    $vendor = if ($id -match 'ven_10de') { 'nvidia' } elseif ($id -match 'ven_1002') { 'amd' } elseif ($id -match 'ven_8086') { 'intel' } else { 'other' }
    $cards += [pscustomobject]@{ Name = ([string]$p.DriverDesc).Trim(); Vendor = $vendor; Mb = [int64][Math]::Floor([Math]::Max([int64]0, [int64]$bytes) / 1MB); Dedicated = ($vendor -eq 'nvidia' -or $vendor -eq 'amd') }
}
$best = $cards | Sort-Object @{ Expression = 'Dedicated'; Descending = $true }, @{ Expression = 'Mb'; Descending = $true } | Select-Object -First 1
$cpu = (Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0').ProcessorNameString
$ram = 0
try { $ram = [int][Math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB) } catch { }
# (each line in its own parentheses: a comma binds tighter than +)
$lines = @(
    ('gpu=' + $(if ($best) { $best.Name } else { '' })),
    ('vendor=' + $(if ($best) { $best.Vendor } else { 'other' })),
    ('vram_mb=' + $(if ($best) { $best.Mb } else { 0 })),
    ('cpu=' + ([string]$cpu -replace '\s+', ' ').Trim()),
    ('cores=' + [Environment]::ProcessorCount),
    ('ram_gb=' + $ram)
)
[IO.File]::WriteAllLines($Out, $lines, [Text.Encoding]::ASCII)
