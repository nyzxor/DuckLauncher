# Checks of the launcher's file code (Core.cs, Saves.cs) on throwaway folders: Larp's ini files and save backups.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests.ps1
$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$harness = @'
namespace DuckLauncher2 {
public static class Tests {
    static int checks, failed;
    static void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FALHOU: " + what); } }
    static string Read(string p) { return File.ReadAllText(p); }
    public static int Run(string dir) {
        // --- ini, as Larp's settings/file.rs
        string f = Path.Combine(dir, "settings.ini");
        File.WriteAllText(f, "[picture]\nframe_generation = off\nfirst_person = off ; kept\n", new UTF8Encoding(false));
        var d = new IniDoc(f);
        Check(d.Get("frame_generation") == "off" && d.Get("first_person") == "off" && d.Get("nope") == null, "leitura");
        d.Set("frame_rate", "30", "picture");
        d.Set("first_person", "on", "picture");
        d.Set("water_quality", "high", "untested");
        d.Save();
        Check(Read(f) == "[picture]\nframe_generation = off\nfirst_person = on ; kept\nframe_rate = 30\n\n[untested]\nwater_quality = high\n", "escrita com secoes: " + Read(f).Replace("\n", "|"));
        d.Set("frame_rate", "60", "picture"); d.Remove("water_quality"); d.Save();
        var again = new IniDoc(f);
        Check(again.Get("frame_rate") == "60" && again.Get("water_quality") == null && !again.ChangedOnDisk(), "releitura");
        File.WriteAllText(f, "x = 1\n"); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddSeconds(5));
        Check(again.ChangedOnDisk(), "mudanca no disco vista");
        // menu_style.ini: no sections, CRLF and UTF-16 kept
        string m = Path.Combine(dir, "menu_style.ini");
        File.WriteAllText(m, "display_mode = borderless\r\n", Encoding.Unicode);
        var md = new IniDoc(m);
        Check(md.Get("display_mode") == "borderless", "utf-16 lido");
        md.Set("stream_budget", "5000", null); md.Save();
        byte[] raw = File.ReadAllBytes(m);
        Check(raw[0] == 0xFF && raw[1] == 0xFE && Encoding.Unicode.GetString(raw, 2, raw.Length - 2) == "display_mode = borderless\r\nstream_budget = 5000\r\n", "utf-16 e CRLF mantidos");
        md.Remove("stream_budget"); md.Save();
        Check(new IniDoc(m).Get("stream_budget") == null, "remocao");
        var none = new IniDoc(Path.Combine(dir, "sub", "novo.ini"));
        none.Set("a", "b", "picture"); none.Save();
        Check(Read(none.FilePath) == "[picture]\na = b\n", "arquivo novo");

        // --- saves
        var larp = new LarpInstall(Path.Combine(dir, "larp"));
        string data = larp.TitleData;
        Directory.CreateDirectory(Path.Combine(data, @"saves\u\Player~x\v1"));
        Directory.CreateDirectory(Path.Combine(data, @"storage\cloud"));
        File.WriteAllText(Path.Combine(data, @"saves\u\Player~x\v1\0"), "primeiro");
        File.WriteAllText(Path.Combine(data, @"storage\cloud\c"), "cache");
        File.WriteAllText(Path.Combine(data, "settings.ini"), "[picture]\n");
        string bak = Path.Combine(dir, "backups");
        var b1 = SaveManager.Create(larp, bak, "Meu save: teste/1", "manual");
        Check(b1.Files == 2 && b1.Name == "Meu save: teste/1" && b1.Kind == "manual" && File.Exists(b1.File), "backup criado: " + b1.Files + " " + b1.Name);
        Check(Path.GetFileName(b1.File).EndsWith("-meu-save-teste-1.zip"), "nome do arquivo: " + Path.GetFileName(b1.File));
        File.WriteAllText(Path.Combine(data, @"saves\u\Player~x\v1\0"), "segundo");
        File.WriteAllText(Path.Combine(data, @"saves\u\novo"), "extra");
        System.Threading.Thread.Sleep(1100);
        var b2 = SaveManager.Create(larp, bak, "Automático", "auto");
        var list = SaveManager.List(bak);
        Check(list.Count == 2 && list[0].File == b2.File && list[0].Kind == "auto" && list[0].Files == 3, "lista, mais novo primeiro");
        SaveManager.Restore(larp, b1);
        Check(Read(Path.Combine(data, @"saves\u\Player~x\v1\0")) == "primeiro" && !File.Exists(Path.Combine(data, @"saves\u\novo"))
              && Read(Path.Combine(data, @"storage\cloud\c")) == "cache" && File.Exists(Path.Combine(data, "settings.ini")), "restauracao troca saves e storage, e so eles");
        Check(Directory.GetDirectories(data).Length == 2, "sem pastas temporarias: " + string.Join(",", Directory.GetDirectories(data).Select(Path.GetFileName)));
        Check(SaveManager.Current(larp).Files == 2, "save atual contado");
        // a zip that tries to leave the folder, and one without saves
        string evil = Path.Combine(bak, "save-20260101-000000-evil.zip");
        using (var z = ZipFile.Open(evil, ZipArchiveMode.Create)) {
            using (var w = new StreamWriter(z.CreateEntry("saves/../../fora.txt").Open())) w.Write("x");
            using (var w = new StreamWriter(z.CreateEntry("saves/ok").Open())) w.Write("y");
        }
        bool refused = false;
        try { SaveManager.Restore(larp, SaveManager.List(bak).First(x => x.File == evil)); } catch { refused = true; }
        Check(refused && !File.Exists(Path.Combine(dir, "larp", "data", "fora.txt")) && Read(Path.Combine(data, @"saves\u\Player~x\v1\0")) == "primeiro", "zip com caminho de fuga recusado, save intacto");
        File.Delete(evil);
        string empty = Path.Combine(bak, "save-20260101-000001-vazio.zip");
        using (var z = ZipFile.Open(empty, ZipArchiveMode.Create)) { using (var w = new StreamWriter(z.CreateEntry("storage/a").Open())) w.Write("x"); }
        refused = false;
        try { SaveManager.Restore(larp, SaveManager.List(bak).First(x => x.File == empty)); } catch { refused = true; }
        Check(refused && Read(Path.Combine(data, @"saves\u\Player~x\v1\0")) == "primeiro", "zip sem saves recusado, save intacto");
        File.Delete(empty);
        // pruning touches automatic ones only
        for (int i = 0; i < 3; i++) { System.Threading.Thread.Sleep(1100); SaveManager.Create(larp, bak, "Automático", "auto"); }
        SaveManager.Prune(bak, 2);
        list = SaveManager.List(bak);
        Check(list.Count(x => x.Kind == "auto") == 2 && list.Count(x => x.Kind == "manual") == 1, "limpeza dos automaticos");
        Check(SaveManager.FindTitleData(larp.Folder) == data && SaveManager.FindTitleData(data) == data && SaveManager.FindTitleData(bak) == null, "pasta de save achada");
        Check(LarpInstall.VersionOf("v1.2.10") > LarpInstall.VersionOf("LarpCity v1.2.4 - x") && LarpInstall.VersionOf("nada") == new Version(0, 0), "versoes comparadas");
        Console.WriteLine("testes: " + checks + " verificacoes, " + failed + " falharam");
        return failed;
    }
}}
'@
$code = (Get-Content -Raw (Join-Path $src 'Core.cs')) + "`n" + (Get-Content -Raw (Join-Path $src 'Gpu.cs')) + "`n" + (Get-Content -Raw (Join-Path $src 'Saves.cs')) + "`n" + $harness
# one file, so the `using` lines of each part come first
$usings = [regex]::Matches($code, '(?m)^using [\w.]+;\s*$') | ForEach-Object { $_.Value.Trim() } | Sort-Object -Unique
$code = ($usings -join "`n") + "`n" + [regex]::Replace($code, '(?m)^using [\w.]+;[ \t]*\r?\n', '')
$code = $code.Replace('sealed class', 'public sealed class').Replace("`n    static class", "`n    public static class")
$dir = Join-Path $env:TEMP ('duck-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $dir | Out-Null
try {
    Add-Type -TypeDefinition $code -ReferencedAssemblies 'System.dll', 'System.Core.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.VisualBasic.dll'
    $failed = [DuckLauncher2.Tests]::Run($dir)
} finally { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
exit $failed
