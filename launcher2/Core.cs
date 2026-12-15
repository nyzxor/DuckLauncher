// Duck Launcher 2.0: paths, the launcher's own settings, Larp's ini files and its option tables.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DuckLauncher2
{
    static class Paths
    {
        public const string TitleId = "7952987A";
        public const string TitleExe = "game_scarlett_master.exe";
        public static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static readonly string ConfigFile = Path.Combine(Dir, "duck-launcher2.ini");
        public static readonly string LegacyConfig = Path.Combine(Dir, "duck-launcher.ini");
        public static readonly string LogFile = Path.Combine(Dir, "duck-launcher2.log");
        public static readonly string Ports = Path.Combine(Local, @"HZDuck\ports");
        public static readonly string TrainerSource = Path.Combine(Dir, @"profile\shvi");
        public static readonly string TrainerRoot = Path.Combine(Local, @"larp\duck-shvi");
    }

    static class Log
    {
        static readonly object Gate = new object();
        static string file = Paths.LogFile;
        public static void SelectPort(bool vodka)
        {
            lock (Gate) file = vodka ? Path.Combine(Paths.Dir, "duck-launcher2-vodka.log") : Paths.LogFile;
        }
        public static event Action<string> Written;
        public static void Write(string text)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + text;
            lock (Gate)
            {
                try
                {
                    var f = new FileInfo(file);
                    if (f.Exists && f.Length > 2000000) File.Delete(file);
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd ") + line + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
            var w = Written;
            if (w != null) w(line);
        }
    }

    // The launcher's own settings: key=value lines.
    sealed class Config
    {
        readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static Config Load()
        {
            var c = new Config();
            if (File.Exists(Paths.ConfigFile)) c.Read(Paths.ConfigFile, null);
            else if (File.Exists(Paths.LegacyConfig)) c.Read(Paths.LegacyConfig, new[] { "game", "larp_folder" });  // from launcher 3.x
            // Import only the setup fields. Keep working profiles (and their saves) until the player updates.
            string setup = Path.Combine(Paths.Dir, "duck-setup.ini");
            if (File.Exists(setup))
            {
                var fields = new List<string> { "game", "port" };
                if (!new LarpInstall(c.LarpFolder).Valid) fields.Add("larp_folder");
                if (!new LarpInstall(c.Get("vodka_folder", ""), true).Valid) fields.Add("vodka_folder");
                c.Read(setup, fields.ToArray());
                if (c.TrySave()) try { File.Delete(setup); } catch { }
            }
            // The old launcher can still write its session after an unused installation was removed.
            bool changed = false;
            foreach (var key in new[] { "larp_previous", "vodka_previous" })
            {
                string previous;
                if (c.map.TryGetValue(key, out previous) && !Directory.Exists(previous))
                    changed |= c.map.Remove(key);
            }
            if (!new LarpInstall(c.LarpFolder).Valid)
            {
                string folder = "";
                if (File.Exists(Paths.LegacyConfig))
                {
                    var legacy = new Config();
                    legacy.Read(Paths.LegacyConfig, new[] { "larp_folder" });
                    if (new LarpInstall(legacy.LarpFolder).Valid) folder = legacy.LarpFolder;
                }
                if (folder.Length == 0 && new LarpInstall(c.Get("larp_previous", "")).Valid)
                    folder = c.Get("larp_previous", "");
                if (folder.Length == 0) folder = LarpInstall.Detect();
                if (folder.Length > 0) { c.map["larp_folder"] = folder; changed = true; }
                else if (!c.Vodka) { c.map["port"] = "vodka"; changed = true; }
            }
            if (changed) c.Save();
            return c;
        }
        void Read(string path, string[] only)
        {
            try
            {
                foreach (var raw in File.ReadAllLines(path))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0 || raw.TrimStart().StartsWith("#")) continue;
                    string k = raw.Substring(0, eq).Trim();
                    if (only == null || only.Contains(k)) map[k] = raw.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex) { Log.Write("config não lida: " + ex.Message); }
        }
        public void Save() { TrySave(); }
        bool TrySave()
        {
            try
            {
                var sb = new StringBuilder("# Duck Launcher\r\n");
                foreach (var kv in map.OrderBy(k => k.Key)) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                Files.WriteAtomic(Paths.ConfigFile, new UTF8Encoding(false).GetBytes(sb.ToString()));
                return true;
            }
            catch (Exception ex) { Log.Write("config não salva: " + ex.Message); return false; }
        }
        // Unprefixed settings are the original LarpCity profile. External tools also read larp_folder.
        public bool Vodka
        {
            get { string port; return map.TryGetValue("port", out port) && port == "vodka"; }
            set { Set("port", value ? "vodka" : "larp"); }
        }
        string Key(string key)
        {
            if (!Vodka || key == "port" || key == "game" || key.StartsWith("online_") ||
                key.StartsWith("larp_") || key.StartsWith("vodka_")) return key;
            return "vodka_" + key;
        }
        public string Get(string key, string fallback) { string v; return map.TryGetValue(Key(key), out v) ? v : fallback; }
        public bool Flag(string key, bool fallback)
        {
            if (Vodka && (key == "dev_mode" || key == "duck_dev")) return false;
            // Older private builds used a third, non-boolean trainer choice.
            string value = Get(key, fallback ? "1" : "0");
            if (Vodka && key == "trainer" && value != "1" && value != "0") return fallback;
            return value == "1";
        }
        public int Int(string key, int fallback) { int n; return int.TryParse(Get(key, ""), out n) ? n : fallback; }
        public void Set(string key, string value) { map[Key(key)] = value ?? ""; Save(); }
        public void Set(string key, bool value) { Set(key, value ? "1" : "0"); }
        public void SaveSession(bool vodka, string summary, string detail, DateTime end, int minutes, bool crashed, string log)
        {
            // The UI may have switched profiles by the time the dispatcher receives Ended.
            string prefix = vodka ? "vodka_last_" : "last_";
            map[prefix + "summary"] = summary;
            map[prefix + "detail"] = detail;
            map[prefix + "end"] = end.ToString("s");
            map[prefix + "minutes"] = minutes.ToString();
            map[prefix + "crash"] = crashed ? "1" : "0";
            map[prefix + "log"] = log;
            Save();
        }

        public string Game { get { return Get("game", ""); } set { Set("game", value); } }
        public string LarpFolder { get { return Get("larp_folder", ""); } set { Set("larp_folder", value); } }
        public string VodkaFolder
        {
            get
            {
                string folder = Get("vodka_folder", "");
                return folder.Length > 0 ? folder : VodkaBuild.Detect();
            }
            set { Set("vodka_folder", value); }
        }
        public string BackupDir
        {
            get
            {
                string dir;
                if (!map.TryGetValue("backup_dir", out dir) || string.IsNullOrWhiteSpace(dir)) dir = Path.Combine(Paths.Dir, "save-backups");
                return Vodka ? Path.Combine(dir, "vodka") : dir;
            }
        }
        // Environment lines of the Advanced page: "NAME=value", one a line, kept with ¦ between them.
        public string ExtraEnv { get { return Get("extra_env", "").Replace("¦", "\r\n"); } set { Set("extra_env", (value ?? "").Replace("\r", "").Replace("\n", "¦")); } }
    }

    static class Files
    {
        public static void WriteAtomic(string path, byte[] bytes)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }
        public static string Size(long bytes)
        {
            if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString("0.0") + " GB";
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("0.0") + " MB";
            return Math.Max(1, bytes / 1024) + " KB";
        }
        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "agora mesmo";
            if (d.TotalMinutes < 60) return "há " + (int)d.TotalMinutes + " min";
            if (d.TotalHours < 24) return "há " + (int)d.TotalHours + " h";
            if (d.TotalDays < 30) return "há " + (int)d.TotalDays + " dia" + ((int)d.TotalDays == 1 ? "" : "s");
            return t.ToString("dd/MM/yyyy");
        }
        public static void Open(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Write("não abriu " + path + ": " + ex.Message); }
        }
    }

    // An ini kept as its lines, as Larp keeps settings.ini (crates/larp-hle/src/settings/file.rs): a changed
    // value replaces its one line, every comment and unknown line stays.
    sealed class IniDoc
    {
        public readonly string FilePath;
        List<string> lines = new List<string>();
        Encoding encoding = new UTF8Encoding(false);
        string newline = "\n";
        DateTime stamp = DateTime.MinValue;
        public IniDoc(string path) { FilePath = path; Reload(); }

        public bool Exists { get { return File.Exists(FilePath); } }
        public bool ChangedOnDisk()
        {
            try { return (File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue) != stamp; }
            catch { return false; }
        }
        public void Reload()
        {
            lines = new List<string>();
            stamp = DateTime.MinValue;
            try
            {
                if (!File.Exists(FilePath)) return;
                byte[] b = File.ReadAllBytes(FilePath);
                stamp = File.GetLastWriteTimeUtc(FilePath);
                string text;
                if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { encoding = new UnicodeEncoding(false, true); text = Encoding.Unicode.GetString(b, 2, b.Length - 2); }
                else if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { encoding = new UTF8Encoding(true); text = Encoding.UTF8.GetString(b, 3, b.Length - 3); }
                else { encoding = new UTF8Encoding(false); text = Encoding.UTF8.GetString(b); }
                newline = text.Contains("\r\n") ? "\r\n" : "\n";
                lines = text.Replace("\r\n", "\n").Split('\n').ToList();
                if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            }
            catch (Exception ex) { Log.Write(Path.GetFileName(FilePath) + " não lido: " + ex.Message); }
        }

        static bool Entry(string line, out string key, out string value)
        {
            key = value = null;
            string t = line.Trim();
            if (t.Length == 0 || t[0] == ';' || t[0] == '#' || t[0] == '[') return false;
            int eq = t.IndexOf('=');
            if (eq < 0) return false;
            key = t.Substring(0, eq).Trim();
            string v = t.Substring(eq + 1);
            int c = v.IndexOfAny(new[] { ';', '#' });
            value = (c >= 0 ? v.Substring(0, c) : v).Trim();
            return true;
        }
        int Find(string key)
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                string k, v;
                if (Entry(lines[i], out k, out v) && string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }
        public string Get(string key)
        {
            int i = Find(key);
            if (i < 0) return null;
            string k, v;
            Entry(lines[i], out k, out v);
            return v;
        }
        // `section` null: a file without sections (the key goes at the end).
        public void Set(string key, string value, string section)
        {
            string line = key + " = " + value;
            int i = Find(key);
            if (i >= 0)
            {
                string old = lines[i];
                int eq = old.IndexOf('=');
                int c = eq >= 0 ? old.IndexOfAny(new[] { ';', '#' }, eq) : -1;
                lines[i] = c >= 0 ? line + " " + old.Substring(c).TrimEnd() : line;
                return;
            }
            if (section == null) { lines.Add(line); return; }
            string header = "[" + section + "]";
            int start = lines.FindIndex(l => l.Trim() == header);
            if (start < 0)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(header);
                lines.Add(line);
                return;
            }
            int end = lines.FindIndex(start + 1, l => l.Trim().StartsWith("["));
            if (end < 0) end = lines.Count;
            int after = start;
            for (int j = end - 1; j > start; j--)
            {
                string k, v;
                if (Entry(lines[j], out k, out v)) { after = j; break; }
            }
            lines.Insert(after + 1, line);
        }
        public void Remove(string key)
        {
            for (int i = Find(key); i >= 0; i = Find(key)) lines.RemoveAt(i);
        }
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string text = string.Join(newline, lines) + newline;
            byte[] body = encoding.GetBytes(text);
            byte[] pre = encoding.GetPreamble();
            Files.WriteAtomic(FilePath, pre.Concat(body).ToArray());
            stamp = File.GetLastWriteTimeUtc(FilePath);
        }
    }

    // One option of Larp's files, from its own tables (settings-schema.tsv, made by tools\gen-schema.py).
    sealed class Opt
    {
        public string Store;   // settings (settings.ini), menu (menu_style.ini), controls (controls.ini)
        public string Key, Page, Label, About, When, Env;
        public string[] Values;
        public string Id { get { return Store + "/" + Key; } }
    }

    static class Schema
    {
        public static readonly List<Opt> All = new List<Opt>();
        public static void Load() { SelectPort(false); }
        public static void SelectPort(bool vodka)
        {
            All.Clear();
            using (var s = typeof(Schema).Assembly.GetManifestResourceStream(vodka ? "DuckLauncher2.vodka-schema.tsv" : "DuckLauncher2.settings-schema.tsv"))
            using (var r = new StreamReader(s, Encoding.UTF8))
            {
                for (string line = r.ReadLine(); line != null; line = r.ReadLine())
                {
                    var c = line.Split('\t');
                    if (c.Length < 8) continue;
                    All.Add(new Opt { Store = c[0], Key = c[1], Page = c[2], Label = c[3], About = c[4], Values = c[5].Split('|'), When = c[6], Env = c[7] });
                }
            }
            // The console of the menu's own file (larp-hle settings.rs, chosen_console).
            All.Add(new Opt { Store = "menu", Key = "console", Page = "start", Label = "console", About = "", Values = new[] { "series-x", "series-s" }, When = "start", Env = "--console" });
        }
        public static Opt Find(string store, string key) { return All.FirstOrDefault(o => o.Store == store && o.Key == key); }
    }

    // A portable installation. Explicit type: a missing executable must never select the other port.
    sealed class LarpInstall
    {
        public readonly string Folder;
        public readonly bool Vodka;
        public LarpInstall(string folder) : this(folder, false) { }
        public LarpInstall(string folder, bool vodka) { Folder = (folder ?? "").TrimEnd('\\'); Vodka = vodka; }
        public string PortName { get { return Vodka ? "VODKA" : "LarpCity"; } }
        public string ExeName { get { return Vodka ? "vodka.exe" : "larp.exe"; } }
        public string Exe { get { return Path.Combine(Bin, ExeName); } }
        public string Bin { get { return Vodka ? Folder : Path.Combine(Folder, "bin"); } }
        public string Cache { get { return Path.Combine(Folder, "cache"); } }
        public string Data { get { return Path.Combine(Folder, "data"); } }
        public string TitleData { get { return Path.Combine(Folder, @"data\" + Paths.TitleId); } }
        public string SettingsIni { get { return Path.Combine(TitleData, "settings.ini"); } }
        public string MenuIni { get { return Path.Combine(TitleData, Vodka ? "duck-launch.ini" : "menu_style.ini"); } }
        public string Logs { get { return Path.Combine(Folder, "logs"); } }
        public string PlayLog { get { return Path.Combine(Folder, @"logs\play.log"); } }
        public string History { get { return Path.Combine(Folder, @"logs\history"); } }
        // ScriptHook loads every ASI in its own plugins folder. Never share that folder between ports.
        public string TrainerRoot { get { return Vodka ? Path.Combine(Folder, @"mods\duck-trainer") : Paths.TrainerRoot; } }
        public string TrainerDir { get { return Path.Combine(TrainerRoot, "shvi"); } }
        public string TrainerCore { get { return Path.Combine(TrainerDir, "shvi_core.dll"); } }
        public string TrainerPlugin { get { return Path.Combine(TrainerDir, @"plugins\duck_trainer.asi"); } }
        public string TrainerCfg { get { return Path.Combine(TrainerDir, "duck_trainer.cfg"); } }
        public string TrainerLog { get { return Path.Combine(TrainerDir, "shvi.log"); } }
        public bool Valid
        {
            get
            {
                if (Folder.Length == 0 || Folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !File.Exists(Exe)) return false;
                if (!Vodka) return !File.Exists(Path.Combine(Folder, "vodka.exe"));
                if (!Path.IsPathRooted(Folder) || File.Exists(Path.Combine(Folder, @"bin\larp.exe"))) return false;
                // A junction to LarpCity's data/cache would silently defeat profile isolation.
                try
                {
                    foreach (var path in new[] { Folder, Data, TitleData, SettingsIni, MenuIni, Cache, Logs, History, PlayLog,
                        Path.Combine(TitleData, "saves"), Path.Combine(TitleData, "storage"), Path.Combine(Folder, "mods") })
                        if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
                    return true;
                }
                catch { return false; }
            }
        }

        string version;
        public string Version
        {
            get
            {
                if (version != null) return version;
                version = "";
                try
                {
                    if (Vodka) return version = Valid ? VodkaBuild.InstalledVersion(this) : "";
                    string build = Path.Combine(Folder, "BUILD.txt");
                    if (File.Exists(build))
                    {
                        string header = File.ReadLines(build).FirstOrDefault() ?? "";
                        var m = Regex.Match(header, @"v\d+(\.\d+)+[\w.\-]*");
                        if (m.Success) version = m.Value;
                        // v1.3.1 moved the GPU marker from the version suffix to "Windows AMD (FULL)".
                        if (version.Length > 0 && version.IndexOf("amd", StringComparison.OrdinalIgnoreCase) < 0 &&
                            Regex.IsMatch(header, @"\bWindows\s+AMD\b", RegexOptions.IgnoreCase)) version += "-amd";
                    }
                    if (version.Length == 0)
                    {
                        var m = Regex.Match(Path.GetFileName(Folder), @"v?\d+(\.\d+)+");
                        if (m.Success) version = m.Value.StartsWith("v") ? m.Value : "v" + m.Value;
                    }
                }
                catch { }
                return version;
            }
        }
        // The AMD Radeon package (its BUILD.txt says "v1.3.0-amd"); otherwise the NVIDIA one.
        public bool Amd { get { return Version.IndexOf("amd", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public string Name
        {
            get
            {
                if (Vodka) return Version.Length > 0 ? "VODKA " + Version : Valid ? "VODKA (versão desconhecida)" : "VODKA";
                if (Version.Length == 0) return "LarpCity (versão desconhecida)";
                return Amd ? "LarpCity " + Regex.Replace(Version, "-?amd", "", RegexOptions.IgnoreCase) + "  ·  AMD" : "LarpCity " + Version;
            }
        }

        // The newest package under %LOCALAPPDATA%\HZDuck\ports.
        public static string Detect()
        {
            try
            {
                if (!Directory.Exists(Paths.Ports)) return "";
                return Directory.GetDirectories(Paths.Ports)
                    .Where(d => !Path.GetFileName(d).StartsWith(".") && new LarpInstall(d).Valid)
                    .OrderByDescending(d => VersionOf(new LarpInstall(d).Version))
                    .ThenByDescending(d => new LarpInstall(d).Amd == (Gpu.Best.Vendor == "amd"))   // of two of a version, the one for this PC's card
                    .FirstOrDefault() ?? "";
            }
            catch { return ""; }
        }
        public static bool StableTag(string tag)
        {
            Version v;
            return Regex.IsMatch(tag ?? "", @"\Av[0-9]+(\.[0-9]+){1,3}\z") && System.Version.TryParse(tag.Substring(1), out v);
        }
        public static Version VersionOf(string text)
        {
            var m = Regex.Match(text ?? "", @"\d+(\.\d+){1,3}");
            Version v;
            return m.Success && System.Version.TryParse(m.Value, out v) ? v : new Version(0, 0);
        }
        public Process[] Running()
        {
            var list = new List<Process>();
            foreach (var p in Process.GetProcessesByName(Vodka ? "vodka" : "larp"))
            {
                try { if (string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) { list.Add(p); continue; } }
                catch { }
                p.Dispose();
            }
            return list.ToArray();
        }
        public static bool AnyRunning()
        {
            foreach (var name in new[] { "larp", "larp-rpf", "vodka", "hzducknvidia-enhanced", "hzducknvidia", "victory" })
            {
                var open = Process.GetProcessesByName(name);
                foreach (var p in open) p.Dispose();
                if (open.Length > 0) return true;
            }
            return false;
        }
        // Output of a short larp.exe command (nv-profile).
        public string Run(string args, int timeoutMs)
        {
            var psi = new ProcessStartInfo(Exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Bin,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            using (var p = Process.Start(psi))
            {
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                return (o + "\n" + err.Result).Trim();
            }
        }
    }
}
