# Checks the counter against a running copy: local (wrangler dev) by default, or the published one with -Url.
#   powershell -ExecutionPolicy Bypass -File test.ps1 [-Url https://<worker>/online] [-QuietSeconds 4]
# -QuietSeconds: the QUIET_SECONDS the copy runs with; when small (local test), also checks that a socket that
# stops pinging is dropped.
param([string]$Url = 'http://127.0.0.1:8787/online', [int]$QuietSeconds = 0)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$wsUrl = $Url -replace '^http', 'ws'
$script:checks = 0; $script:failed = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if (-not $ok) { $script:failed++; "FALHOU: $what" } }
function Count { (Invoke-RestMethod $Url).online }
function Status([string]$method, [string]$u) {
    try { Invoke-WebRequest $u -Method $method -UseBasicParsing | Out-Null; 200 } catch { [int]$_.Exception.Response.StatusCode }
}

# a socket and its one pending receive
function Open-Socket {
    $ws = New-Object System.Net.WebSockets.ClientWebSocket
    if (-not $ws.ConnectAsync([Uri]$wsUrl, [Threading.CancellationToken]::None).Wait(15000)) { throw 'sem conexao' }
    @{ ws = $ws; buf = (New-Object byte[] 1024); pending = $null }
}
function Receive($s, [int]$ms = 5000) {
    if (-not $s.pending) { $s.pending = $s.ws.ReceiveAsync((New-Object 'ArraySegment[byte]' (, $s.buf)), [Threading.CancellationToken]::None) }
    try { if (-not $s.pending.Wait($ms)) { return $null } } catch { $s.pending = $null; return '(erro)' }
    $r = $s.pending.Result; $s.pending = $null
    if ($r.MessageType -eq 'Close') { return "(fechado $([int]$r.CloseStatus))" }
    [Text.Encoding]::UTF8.GetString($s.buf, 0, $r.Count)
}
function Online([string]$msg) { if ($msg -match '"online"\s*:\s*(\d+)') { [int]$Matches[1] } else { -1 } }
function Send($s, [string]$text) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($text)
    [void]$s.ws.SendAsync((New-Object 'ArraySegment[byte]' (, $bytes)), 'Text', $true, [Threading.CancellationToken]::None).Wait(5000)
}
function Close-Socket($s) { try { [void]$s.ws.CloseOutputAsync('NormalClosure', 'bye', [Threading.CancellationToken]::None).Wait(3000) } catch {}; $s.ws.Dispose() }

$base = Count
Check ($base -ge 0) "GET devolve um numero ($base)"
$a = Open-Socket
Check ((Online (Receive $a)) -eq $base + 1) 'quem conecta recebe a contagem, ja com ele'
$b = Open-Socket
Check ((Online (Receive $b)) -eq $base + 2) 'o segundo tambem'
Check ((Online (Receive $a 4000)) -eq $base + 2) 'o primeiro fica sabendo do segundo, ao vivo'
Send $a 'ping'
Check ((Receive $a) -eq 'pong') 'ping -> pong'
Check ((Count) -eq $base + 2) 'GET ve os dois'
Close-Socket $b
Check ((Online (Receive $a 4000)) -eq $base + 1) 'quem fica sabe na hora que o outro saiu'
Check ((Count) -eq $base + 1) 'GET ve um'
Close-Socket $a
Start-Sleep -Milliseconds 1500
Check ((Count) -eq $base) 'de volta ao inicio'
if ($QuietSeconds -gt 0) {
    # one that pings and one that goes quiet: the quiet one is dropped, and the other is told
    $c = Open-Socket; [void](Receive $c)
    $d = Open-Socket; [void](Receive $d); [void](Receive $c 3000)
    $until = (Get-Date).AddSeconds($QuietSeconds * 3 + 6); $told = $false; $closed = $false
    while ((Get-Date) -lt $until -and -not ($told -and $closed)) {
        Send $c 'ping'
        $m = Receive $c 1000
        if ((Online $m) -eq $base + 1) { $told = $true }
        if (-not $closed) { $dm = Receive $d 200; if ($dm -like '(fechado 4000)*') { $closed = $true } }
    }
    Check $closed 'o socket calado foi fechado pelo contador'
    Check $told 'quem pinga ficou sabendo que o calado saiu'
    Check ((Count) -eq $base + 1) 'GET conta so o que pinga'
    Close-Socket $c; $d.ws.Dispose()
    Start-Sleep -Milliseconds 1500
    Check ((Count) -eq $base) 'de volta ao inicio (2)'
}
Check ((Status 'POST' $Url) -eq 405) 'POST recusado'
Check ((Status 'GET' ($Url -replace '/online$', '/nada')) -eq 404) 'caminho desconhecido: 404'
"contador: $script:checks verificacoes, $script:failed falharam  ($Url)"
exit $script:failed
