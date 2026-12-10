# Checks the launcher's side of the online counter (Online.cs) against a running counter: local (wrangler dev in
# ..\..\online) by default, or the published one with -Url.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-online.ps1 [-Url https://<worker>/online]
param([string]$Url = 'http://127.0.0.1:8787/online')
$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $PSScriptRoot
$harness = @'
namespace DuckLauncher2 {
public static class OnlineTests {
    static int checks, failed;
    static void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FALHOU: " + what); } }
    static int Get(string url) {
        using (var web = new System.Net.WebClient()) {
            var m = System.Text.RegularExpressions.Regex.Match(web.DownloadString(url), "\"online\"\\s*:\\s*(\\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : -1;
        }
    }
    // waits for a condition, up to `seconds`
    static bool Until(System.Func<bool> ok, double seconds) {
        var end = System.DateTime.UtcNow.AddSeconds(seconds);
        while (System.DateTime.UtcNow < end) { if (ok()) return true; System.Threading.Thread.Sleep(100); }
        return ok();
    }
    public static int Run(string http) {
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        string ws = System.Text.RegularExpressions.Regex.Replace(http, "^http", "ws");
        int b = Get(http);
        Check(b >= 0, "contagem inicial: " + b);

        var c = new OnlineCounter(ws);
        int raised = 0;
        c.Changed += () => System.Threading.Interlocked.Increment(ref raised);
        Check(!c.Enabled && c.Count == null, "parado antes de Start");
        c.Start();
        Check(c.Enabled, "ligado depois de Start");
        Check(Until(() => c.Count == b + 1, 15), "Start conecta e recebe a contagem com ele (" + c.Count + ")");
        Check(Get(http) == b + 1, "o servidor ve o launcher");
        Check(raised > 0, "avisa a janela quando muda");

        c.Stop();
        Check(!c.Enabled && c.Count == null && !c.Unreachable, "Stop zera o numero e desliga");
        Check(Until(() => Get(http) == b, 5), "Stop tira o launcher do contador");
        c.Start();
        Check(Until(() => c.Count == b + 1, 15), "religa");

        var d = new OnlineCounter(ws);
        d.Start();
        Check(Until(() => d.Count == b + 2, 15), "um segundo launcher conta");
        Check(Until(() => c.Count == b + 2, 5), "o primeiro fica sabendo ao vivo");
        d.Close();
        Check(Until(() => c.Count == b + 1, 5), "o primeiro fica sabendo na hora que o segundo fechou");

        var t = System.Diagnostics.Stopwatch.StartNew();
        c.Close();
        Check(t.ElapsedMilliseconds < 2500, "Close nao segura o fechamento (" + t.ElapsedMilliseconds + " ms)");
        Check(Until(() => Get(http) == b, 5), "Close tira o launcher do contador");

        // nothing behind the address: says so after the second try, and keeps trying
        var x = new OnlineCounter("ws://127.0.0.1:9/online");
        x.Start();
        Check(Until(() => x.Unreachable && x.Count == null, 20), "sem servidor: 'fora do ar'");
        x.Stop();
        Check(!x.Unreachable && !x.Enabled, "desligado nao fica 'fora do ar'");

        System.Console.WriteLine("contador (launcher): " + checks + " verificacoes, " + failed + " falharam  (" + http + ")");
        return failed;
    }
}}
'@
$code = (Get-Content -Raw (Join-Path $src 'Core.cs')) + "`n" + (Get-Content -Raw (Join-Path $src 'Gpu.cs')) + "`n" + (Get-Content -Raw (Join-Path $src 'Online.cs')) + "`n" + $harness
$usings = [regex]::Matches($code, '(?m)^using [\w.]+;\s*$') | ForEach-Object { $_.Value.Trim() } | Sort-Object -Unique
$code = ($usings -join "`n") + "`n" + [regex]::Replace($code, '(?m)^using [\w.]+;[ \t]*\r?\n', '')
$code = $code.Replace('sealed class', 'public sealed class').Replace("`n    static class", "`n    public static class")
Add-Type -TypeDefinition $code -ReferencedAssemblies 'System.dll', 'System.Core.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.VisualBasic.dll'
exit [DuckLauncher2.OnlineTests]::Run($Url)
