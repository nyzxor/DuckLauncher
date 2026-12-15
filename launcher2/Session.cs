// Duck Launcher 2.0: one run of the game. Starts larp.exe with the launcher's environment, follows its log,
// loads the Duck Trainer at the menu and, when the game ends, says how it ended and keeps its log.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DuckLauncher2
{
    enum Phase { Idle, Starting, Loading, Playing }

    sealed class SessionResult
    {
        public DateTime Started, Ended;
        public bool Crashed, Vodka;
        public string Summary = "", Detail = "", LogCopy = "";
    }

    sealed class GameSession
    {
        readonly Config cfg;
        public LarpInstall Larp;
        public GameSession(Config cfg, LarpInstall larp) { this.cfg = cfg; Larp = larp; }

        // What the window shows. Read from any thread; `Changed` and `Lines` come from a pool thread.
        public volatile Phase Phase = Phase.Idle;
        public volatile string Status = "";
        public volatile string Fps = "";
        public volatile int PipelinesLeft = -1, PipelinesTotal = -1;
        public volatile bool TrainerLoaded;
        public volatile string TrainerNote = "";
        public DateTime Started = DateTime.MinValue;
        public volatile SessionResult Last;
        public event Action Changed;
        public event Action<List<string>> Lines;
        public event Action<SessionResult> Ended;

        Process wrapper;         // cmd.exe that holds the log's redirection; null for a game found already running
        Timer timer;
        readonly object tickGate = new object();
        bool sawGame, wantTrainer, injectTried, userStop;
        DateTime menuSince = DateTime.MinValue, launched = DateTime.MinValue;
        long logPos;
        string logPending = "", fault = "";
        Decoder decoder = Encoding.UTF8.GetDecoder();
        DateTime savesBefore = DateTime.MinValue;

        public bool Active { get { return Phase != Phase.Idle; } }

        void Fire() { var c = Changed; if (c != null) c(); }
        void Say(string text) { Status = text; Log.Write(text); Fire(); }

        // ---- start

        // Null when it started; else why not.
        public string Start()
        {
            if (Active) return "O jogo já está abrindo.";
            if (!Larp.Valid || cfg.Vodka != Larp.Vodka) return "Confira a pasta e o perfil do " + Larp.PortName + ".";
            string title = Path.Combine(cfg.Game, Paths.TitleExe);
            if (cfg.Game.Length == 0 || !File.Exists(title)) return "Pasta do jogo inválida: não achei " + Paths.TitleExe + ".";
            if (LarpInstall.AnyRunning()) return "Já existe um port aberto. Feche-o antes de jogar.";
            try
            {
                if (Larp.Vodka) VodkaPort.CheckReady(Larp);
                Directory.CreateDirectory(Larp.Cache);
                Directory.CreateDirectory(Larp.Data);
                Directory.CreateDirectory(Larp.Logs);
                KeepOldLog();
                // game-dir.txt, for the package's own series-x.cmd
                string gd = Path.Combine(Larp.Folder, "game-dir.txt");
                if (!Larp.Vodka && (!File.Exists(gd) || File.ReadAllText(gd).Trim() != cfg.Game)) File.WriteAllText(gd, cfg.Game, new UTF8Encoding(false));

                string args = BuildArguments(cfg, Larp);
                string command = "\"" + Larp.Exe + "\" " + args + " > \"" + Larp.PlayLog + "\" 2>&1";
                var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/d /s /c \"" + command + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Larp.Folder,
                };
                ApplyEnvironment(psi, cfg, Larp);

                TrainerLoaded = false; TrainerNote = "";
                wantTrainer = cfg.Flag("trainer", true);
                if (wantTrainer)
                {
                    try { TrainerFiles.Sync(Larp, false); }
                    catch (Exception ex)
                    {
                        wantTrainer = false;
                        TrainerNote = ex.Message;
                        Log.Write("Não preparei o Duck Trainer: " + TrainerNote);
                    }
                }
                savesBefore = SaveManager.Current(Larp).Newest;
                sawGame = injectTried = userStop = false;
                fault = ""; Fps = "";
                PipelinesLeft = PipelinesTotal = -1;
                logPos = 0; logPending = ""; decoder = Encoding.UTF8.GetDecoder();
                menuSince = DateTime.MinValue;
                if (!Larp.Vodka && cfg.Flag("afterburner_osd", false))
                {
                    StartMonitor("RivaTuner Statistics Server", "RTSS");
                    StartMonitor("MSI Afterburner", "MSIAfterburner");
                }
                Started = launched = DateTime.Now;
                Log.Write("> " + Larp.ExeName + " " + args);
                wrapper = Process.Start(psi);
                Phase = Phase.Starting;
                Say("Abrindo o " + Larp.Name + "...");
                Watch();
                return null;
            }
            catch (Exception ex)
            {
                Phase = Phase.Idle;
                Log.Write("erro ao iniciar: " + ex);
                return "Não consegui iniciar: " + ex.Message;
            }
        }

        static void StartMonitor(string folder, string name)
        {
            try
            {
                var running = Process.GetProcessesByName(name);
                foreach (var p in running) p.Dispose();
                if (running.Length != 0) return;
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), folder);
                string exe = Path.Combine(dir, name + ".exe");
                if (!File.Exists(exe)) { Log.Write("OSD: não encontrei " + exe); return; }
                using (var p = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = true }))
                    Log.Write("OSD: iniciado " + name);
            }
            catch (Exception ex) { Log.Write("OSD: " + name + ": " + ex.Message); }
        }

        public static string BuildArguments(Config cfg, LarpInstall port)
        {
            var args = new StringBuilder("run \"" + Path.Combine(cfg.Game, Paths.TitleExe) + "\" --execute");
            if (port.Vodka)
            {
                // VODKA has no LarpCity menu_style.ini reader. Never interpolate arbitrary INI text into cmd.
                var menu = new IniDoc(port.MenuIni);
                args.Append(menu.Get("console") == "series-s" ? " --console series-s" : " --console series-x");
                foreach (string key in new[] { "stream_budget", "card_budget" })
                {
                    string value = menu.Get(key);
                    if (Regex.IsMatch(value ?? "", @"^[1-9][0-9]{0,5}$"))
                        args.Append(" --").Append(key.Replace('_', '-')).Append(' ').Append(value);
                }
            }
            if (!cfg.Flag("intro", false)) args.Append(" -- -skipToIIS");
            return args.ToString();
        }

        public static void ApplyEnvironment(ProcessStartInfo psi, Config cfg, LarpInstall port)
        {
            // Never inherit a mod directory or trainer options from another profile.
            var prefixes = new[] { "LARP_", "VODKA_", "SHVI_", "DUCK_", "OPENRAGE_", "VICERPF_", "VISE_" };
            foreach (string key in psi.EnvironmentVariables.Keys.Cast<string>().ToArray())
                if (prefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    psi.EnvironmentVariables.Remove(key);
            foreach (var kv in BuildEnv(cfg, port)) psi.EnvironmentVariables[kv.Key] = kv.Value;
        }

        public static List<KeyValuePair<string, string>> BuildEnv(Config cfg, LarpInstall larp)
        {
            var env = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => env.Add(new KeyValuePair<string, string>(k, v));
            add("LARP_CACHE_DIR", larp.Cache);
            add("LARP_DATA_DIR", larp.Data);
            add("LARP_DLSS_PATH", Path.Combine(larp.Bin, "dlss"));
            add("LARP_FSR_PATH", Path.Combine(larp.Bin, "fsr"));
            string threads = cfg.Get("threads", "auto");
            if (threads != "auto") add("LARP_PRELOAD_THREADS", threads);
            if (cfg.Flag("dred", false)) add("LARP_D3D12_DRED", "1");
            // Read by the trainer once at startup, independent of the port's native mod loader.
            if (cfg.Flag("trainer", true) && cfg.Flag("vehicle_spawn", true)) add("SHVI_EXPERIMENTAL_VEHICLE", "1");
            // Both ports scan their own mods folder. VODKA treats LARP_MODS_DIR as an additional path.
            if (!cfg.Flag("mods", true)) add("LARP_NO_MODS", "1");
            if (larp.Vodka)
            {
                var menu = new IniDoc(larp.MenuIni);
                var settings = new IniDoc(larp.SettingsIni);
                add("LARP_GAME_DIR", cfg.Game);
                add("LARP_SHADER_REPLACE", Path.Combine(larp.Bin, "shader-replace"));
                add("LARP_STREAMLINE_DIR", Path.Combine(larp.Bin, "streamline"));
                add("LARP_XESS_PATH", Path.Combine(larp.Bin, "xess"));
                add("LARP_MNK_BINDINGS", Path.Combine(larp.Data, "bindings.ini"));
                add("LARP_RT", "hardware");
                add("LARP_ULTRAWIDE", "0");
                add("LARP_LOG", "info");
                add("NO_COLOR", "1");
                string prompts = menu.Get("prompts"), panel = menu.Get("perf_overlay");
                if (new[] { "auto", "xbox", "playstation", "keys" }.Contains(prompts)) add("LARP_PROMPTS", prompts);
                if (new[] { "0", "mini", "1" }.Contains(panel)) add("LARP_PERF_OVERLAY", panel);
                string mult = settings.Get("frame_generation");
                if (settings.Get("frame_generator") == "xess" && new[] { "2x", "3x", "4x" }.Contains(mult))
                    add("LARP_XESS_FG", mult.Substring(0, 1));
                string resolution = settings.Get("resolution");
                if (VodkaPort.NativeSizes.Contains(resolution)) add("LARP_RESOLUTION", resolution);
                add("VISE_XINPUT_NO_BOOTSTRAP", "1");
                return env;
            }
            string wave = cfg.Get("wave", "auto");
            if (wave != "auto") add("LARP_HOST_MAX_WAVE", wave);
            if (cfg.Flag("hdr", false)) add("LARP_HDR", "1");
            if (cfg.Flag("mods", true) && Mods.LoaderActive(larp) && cfg.Game.Length > 0) add("OPENRAGE_GAME_DIR", cfg.Game);
            if (cfg.Flag("dev_mode", false) && cfg.Flag("duck_dev", false) && cfg.Flag("trainer", true)) add("DUCK_DEV", "1");
            foreach (var raw in cfg.ExtraEnv.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                string k = line.Substring(0, eq).Trim();
                if (k.Equals("LARP_NO_MODS", StringComparison.OrdinalIgnoreCase)) continue;
                if (Regex.IsMatch(k, @"^[A-Za-z_][A-Za-z0-9_]*$")) add(k, line.Substring(eq + 1).Trim());
            }
            return env;
        }

        // A game of this folder that was already running when the launcher opened.
        public void Adopt()
        {
            if (Active || !Larp.Valid) return;
            var running = Larp.Running();
            if (running.Length == 0) return;
            try { Started = running[0].StartTime; } catch { Started = DateTime.Now; }
            foreach (var p in running) p.Dispose();
            wrapper = null;
            sawGame = true; injectTried = true; userStop = false; wantTrainer = false; fault = "";
            launched = DateTime.Now;
            try { logPos = new FileInfo(Larp.PlayLog).Length; } catch { logPos = 0; }
            logPending = ""; decoder = Encoding.UTF8.GetDecoder();
            savesBefore = SaveManager.Current(Larp).Newest;
            Phase = Phase.Playing;
            Say("Jogo já estava aberto; acompanhando.");
            Watch();
        }

        void Watch()
        {
            if (timer != null) timer.Dispose();
            timer = new Timer(_ => Tick(), null, 500, 1000);
        }

        // ---- every second

        void Tick()
        {
            if (!Monitor.TryEnter(tickGate)) return;
            try
            {
                if (!Active) return;
                ReadLog();
                var running = Larp.Running();
                try
                {
                    if (running.Length == 0)
                    {
                        bool over = wrapper != null ? wrapper.HasExited : true;
                        if (over || (sawGame && (DateTime.Now - launched).TotalSeconds > 5 && wrapper == null)) Finish();
                        return;
                    }
                    var game = running[0];
                    sawGame = true;
                    game.Refresh();
                    string caption = "";
                    try { caption = game.MainWindowTitle ?? ""; } catch { }
                    var m = Regex.Match(caption, @"(\d+(?:\.\d+)?)\s*fps", RegexOptions.IgnoreCase);
                    Fps = m.Success ? m.Groups[1].Value : "";
                    bool atMenu = m.Success && TitleMapped(game);
                    if (atMenu && menuSince == DateTime.MinValue) menuSince = DateTime.Now;
                    if (atMenu && wantTrainer && !injectTried && (DateTime.Now - menuSince).TotalSeconds >= 5) LoadTrainer(game);

                    var before = Phase;
                    if (!atMenu) Phase = Phase.Starting;
                    else Phase = PipelinesLeft > 0 ? Phase.Loading : Phase.Playing;
                    if (Phase == Phase.Starting) Status = "Abrindo o " + Larp.Name + "...";
                    else if (Phase == Phase.Loading) Status = "Compilando pipelines: faltam " + PipelinesLeft.ToString("N0") + ". O jogo fica no menu até terminar.";
                    else Status = "Em jogo" + (Fps.Length > 0 ? "  ·  " + Fps + " fps" : "") + ".  F10: gráficos  ·  F9: desempenho" + (TrainerLoaded ? "  ·  F4: Duck Trainer" : "");
                    if (before != Phase) Log.Write("fase: " + Phase);
                    Fire();
                }
                finally { foreach (var p in running) p.Dispose(); }
            }
            catch (Exception ex) { Log.Write("monitor: " + ex.Message); }
            finally { Monitor.Exit(tickGate); }
        }

        static bool TitleMapped(Process game)
        {
            try
            {
                foreach (ProcessModule mod in game.Modules)
                    if (mod.ModuleName.StartsWith("larp-image-", StringComparison.OrdinalIgnoreCase) && mod.ModuleMemorySize > 100 * 1024 * 1024) return true;
            }
            catch { }
            return false;
        }
        static bool HasModule(Process game, string name)
        {
            try
            {
                game.Refresh();
                foreach (ProcessModule mod in game.Modules)
                    if (string.Equals(mod.ModuleName, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        void LoadTrainer(Process game)
        {
            injectTried = true;
            try
            {
                TrainerFiles.CheckProfile(Larp);
                if (HasModule(game, "duck_trainer.asi")) { TrainerLoaded = true; return; }
                Log.Write("menu detectado: carregando o Duck Trainer...");
                int rc = Injector.Load(game.Id, Larp.TrainerCore, Path.Combine(Larp.TrainerRoot, Paths.TitleExe));
                for (int i = 0; i < 20 && !TrainerLoaded; i++)
                {
                    TrainerLoaded = HasModule(game, "duck_trainer.asi");
                    if (!TrainerLoaded) Thread.Sleep(250);
                }
                if (rc != 0) TrainerNote = "o núcleo do trainer recusou o início (código " + rc + ")";
                else if (!TrainerLoaded) TrainerNote = "o núcleo carregou, mas o plugin duck_trainer.asi não apareceu";
                Log.Write(TrainerLoaded ? "Duck Trainer carregado (F4; LB + RB no controle)." : "Duck Trainer não carregou: " + TrainerNote);
            }
            catch (Exception ex)
            {
                TrainerNote = ex.Message;
                Log.Write("Duck Trainer não carregou: " + ex.Message);
            }
        }

        // ---- the log

        static readonly Regex Ansi = new Regex(@"\x1b\[[0-9;]*m", RegexOptions.Compiled);
        static readonly Regex BeingMade = new Regex(@"\((\d+) being made\)", RegexOptions.Compiled);
        static readonly Regex Listed = new Regex(@"are queued.*?listed=(\d+)", RegexOptions.Compiled);
        static readonly Regex Unhandled = new Regex(@"unhandled exception (0x[0-9a-fA-F]+) at (\S+)", RegexOptions.Compiled);

        void ReadLog()
        {
            try
            {
                if (!File.Exists(Larp.PlayLog)) return;
                var lines = new List<string>();
                using (var fs = new FileStream(Larp.PlayLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length < logPos) { logPos = 0; logPending = ""; }
                    if (fs.Length == logPos) return;
                    fs.Seek(logPos, SeekOrigin.Begin);
                    var buf = new byte[(int)Math.Min(fs.Length - logPos, 2 * 1024 * 1024)];
                    int n = fs.Read(buf, 0, buf.Length);
                    logPos += n;
                    var chars = new char[decoder.GetCharCount(buf, 0, n)];
                    int c = decoder.GetChars(buf, 0, n, chars, 0);
                    string text = logPending + new string(chars, 0, c);
                    int last = text.LastIndexOf('\n');
                    logPending = last < 0 ? text : text.Substring(last + 1);
                    if (last >= 0)
                        foreach (var raw in text.Substring(0, last).Split('\n'))
                            lines.Add(Ansi.Replace(raw.TrimEnd('\r'), ""));
                }
                foreach (var line in lines)
                {
                    var m = BeingMade.Match(line);
                    if (m.Success)
                    {
                        int left = int.Parse(m.Groups[1].Value);
                        PipelinesLeft = left;
                        if (left > PipelinesTotal) PipelinesTotal = left;
                        continue;
                    }
                    m = Listed.Match(line);
                    if (m.Success) { int t = int.Parse(m.Groups[1].Value); if (t > PipelinesTotal) PipelinesTotal = t; continue; }
                    if (line.Contains("host GPU failure")) fault = "gpu";
                    else if ((m = Unhandled.Match(line)).Success) fault = "crash " + m.Groups[1].Value + " " + m.Groups[2].Value;
                }
                var l = Lines;
                if (l != null && lines.Count > 0) l(lines);
            }
            catch (Exception ex) { Log.Write("log do jogo: " + ex.Message); }
        }

        // The log of a run this launcher did not see end.
        void KeepOldLog()
        {
            try
            {
                var f = new FileInfo(Larp.PlayLog);
                if (!f.Exists || f.Length == 0) return;
                Directory.CreateDirectory(Larp.History);
                string to = Path.Combine(Larp.History, "play-" + f.LastWriteTime.ToString("yyyyMMdd-HHmmss") + ".log");
                if (!File.Exists(to)) File.Copy(f.FullName, to);
            }
            catch { }
        }

        // ---- end

        void Finish()
        {
            if (timer != null) { timer.Dispose(); timer = null; }
            ReadLog();
            var r = new SessionResult { Started = Started, Ended = DateTime.Now, Vodka = Larp.Vodka };
            int code = 0; bool known = false;
            try { if (wrapper != null && wrapper.HasExited) { code = wrapper.ExitCode; known = true; } } catch { }
            if (wrapper != null) { wrapper.Dispose(); wrapper = null; }
            string hex = "0x" + code.ToString("X8");
            if (fault == "gpu" || (uint)code == 0x887A0005)
            {
                r.Crashed = true;
                r.Summary = "A placa de vídeo parou de responder ao jogo";
                r.Detail = "O DirectX 12 perdeu o dispositivo (DXGI_ERROR_DEVICE_REMOVED, 0x887A0005). Consulte o registro do " + Larp.PortName + ".";
            }
            else if (fault.StartsWith("crash"))
            {
                var p = fault.Split(' ');
                r.Crashed = true;
                r.Summary = "O jogo travou e fechou";
                r.Detail = "Exceção não tratada " + p[1] + " em " + p[2] + ".";
            }
            else if (!sawGame)
            {
                r.Crashed = true;
                r.Summary = "O " + Larp.PortName + " fechou antes de abrir a janela";
                r.Detail = known ? "Código de saída " + hex + ". Veja o log desta sessão." : "Veja o log desta sessão.";
            }
            else if (known && code != 0 && !userStop)
            {
                r.Crashed = true;
                r.Summary = "O jogo fechou com erro";
                r.Detail = "Código de saída " + hex + ".";
            }
            else r.Summary = "Sessão encerrada normalmente";

            // this run's log, kept
            try
            {
                if (File.Exists(Larp.PlayLog) && new FileInfo(Larp.PlayLog).Length > 0)
                {
                    Directory.CreateDirectory(Larp.History);
                    r.LogCopy = Path.Combine(Larp.History, "play-" + r.Ended.ToString("yyyyMMdd-HHmmss") + (r.Crashed ? "-falha" : "") + ".log");
                    File.Copy(Larp.PlayLog, r.LogCopy, true);
                    foreach (var old in new DirectoryInfo(Larp.History).GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).Skip(20))
                        old.Delete();
                }
            }
            catch (Exception ex) { Log.Write("log não arquivado: " + ex.Message); }

            // the save, if this run wrote one
            try
            {
                var now = SaveManager.Current(Larp);
                if (cfg.Flag("auto_backup", true) && now.Files > 0 && now.Newest > savesBefore)
                {
                    var b = SaveManager.Create(Larp, cfg.BackupDir, "Automático", "auto");
                    SaveManager.Prune(cfg.BackupDir, Math.Max(1, cfg.Int("auto_keep", 1)));
                    Log.Write("backup automático do save: " + Path.GetFileName(b.File));
                }
            }
            catch (Exception ex) { Log.Write("backup automático falhou: " + ex.Message); }

            var span = r.Ended - r.Started;
            Log.Write("-- " + r.Summary + " (" + (int)span.TotalMinutes + " min)" + (r.Detail.Length > 0 ? ": " + r.Detail : ""));
            Last = r;
            Phase = Phase.Idle;
            Fps = ""; PipelinesLeft = PipelinesTotal = -1;
            Status = r.Summary + ".";
            var e = Ended;
            if (e != null) e(r);
            Fire();
        }

        public void Stop()
        {
            var port = Larp;
            userStop = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var running = port.Running();
                try
                {
                    foreach (var p in running) { try { p.CloseMainWindow(); } catch { } }
                    var until = DateTime.Now.AddSeconds(8);
                    while (DateTime.Now < until && running.Any(p => { try { return !p.HasExited; } catch { return false; } })) Thread.Sleep(200);
                    foreach (var p in running) { try { if (!p.HasExited) p.Kill(); } catch { } }
                }
                finally { foreach (var p in running) p.Dispose(); }
            });
        }
    }

    // The trainer's files: the launcher's copy (profile\shvi) kept current in the folder the game loads from.
    static class TrainerFiles
    {
        public static bool SourcePresent
        {
            get { return File.Exists(Path.Combine(Paths.TrainerSource, "shvi_core.dll")) && File.Exists(Path.Combine(Paths.TrainerSource, @"plugins\duck_trainer.asi")); }
        }
        public static bool Available(LarpInstall port)
        {
            return SourcePresent || (!port.Vodka && File.Exists(port.TrainerCore) && File.Exists(port.TrainerPlugin));
        }

        static readonly string[] Bundled = { "shvi_core.dll", @"plugins\duck_trainer.asi", "duck_trainer.cfg",
            "trainer_vehicle_catalog.txt", "trainer_vehicle_presets.txt", @"natives\1794606036.json" };

        public static void CheckFolders(LarpInstall port)
        {
            if (!port.Vodka) return;
            if (!port.Valid) throw new IOException("Instale o VODKA antes de configurar o trainer.");
            foreach (var dir in new[] { Path.Combine(port.Folder, "mods"), port.TrainerRoot, port.TrainerDir,
                Path.Combine(port.TrainerDir, "plugins"), Path.Combine(port.TrainerDir, "natives") })
                if (Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Use uma pasta própria para o Duck Trainer no VODKA.");
        }

        public static void CheckProfile(LarpInstall port)
        {
            if (!port.Vodka) return;
            CheckFolders(port);
            if (!SourcePresent) throw new IOException("Faltam os arquivos do Duck Trainer em profile\\shvi.");
            foreach (var file in new[] { port.TrainerCore, port.TrainerPlugin })
            {
                string relative = file.Substring(port.TrainerDir.Length + 1);
                if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(Paths.TrainerSource, relative))))
                    throw new IOException("Reinstale os arquivos do Duck Trainer na aba Duck Trainer.");
            }
            foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(port.TrainerPlugin), "*.asi"))
                if (!file.Equals(port.TrainerPlugin, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Na pasta do Duck Trainer, só duck_trainer.asi é permitido. Outro plugin encontrado: " + Path.GetFileName(file));
        }

        // Copies what is missing or older there. Settings (duck_trainer.cfg) and logs are never overwritten.
        public static int Sync(LarpInstall port, bool reinstall)
        {
            int copied = 0;
            if (!SourcePresent) return 0;
            CheckFolders(port);
            string to = port.TrainerDir;
            var sources = Bundled.Select(f => Path.Combine(Paths.TrainerSource, f)).Where(File.Exists);
            foreach (var src in sources)
            {
                string name = Path.GetFileName(src).ToLowerInvariant();
                if (name.Contains(".bak") || name.EndsWith(".log")) continue;
                string dst = Path.Combine(to, src.Substring(Paths.TrainerSource.Length + 1));
                bool settings = name.EndsWith(".cfg") || name.EndsWith(".txt");
                if (File.Exists(dst) && (settings || (!reinstall && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src)))) continue;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(src, dst, true);
                    copied++;
                }
                catch (Exception ex) { Log.Write("trainer: " + name + " não copiado: " + ex.Message); }
            }
            if (copied > 0) Log.Write("trainer: " + copied + " arquivo(s) atualizados em " + to);
            return copied;
        }
    }

    // Loads ScriptHook VI's core into the running Larp and tells it where the title is mapped
    // (victory_on_title_mapped), as tools\injetar-larp.cs did.
    static class Injector
    {
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr at, UIntPtr size, uint type, uint protect);
        [DllImport("kernel32", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr at, byte[] data, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr attr, UIntPtr stack, IntPtr start, IntPtr arg, uint flags, IntPtr id);
        [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32")] static extern bool GetExitCodeThread(IntPtr h, out uint code);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
        [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);

        static IntPtr Put(IntPtr h, byte[] data)
        {
            var at = VirtualAllocEx(h, IntPtr.Zero, (UIntPtr)(uint)data.Length, 0x3000, 4);
            UIntPtr written;
            if (at == IntPtr.Zero || !WriteProcessMemory(h, at, data, (UIntPtr)(uint)data.Length, out written))
                throw new Exception("não escrevi na memória do jogo (erro " + Marshal.GetLastWin32Error() + ")");
            return at;
        }
        static uint Run(IntPtr h, IntPtr function, IntPtr arg, uint ms)
        {
            var t = CreateRemoteThread(h, IntPtr.Zero, UIntPtr.Zero, function, arg, 0, IntPtr.Zero);
            if (t == IntPtr.Zero) throw new Exception("não criei a thread no jogo (erro " + Marshal.GetLastWin32Error() + ")");
            try
            {
                if (WaitForSingleObject(t, ms) != 0) throw new Exception("o jogo não respondeu a tempo");
                uint code;
                GetExitCodeThread(t, out code);
                return code;
            }
            finally { CloseHandle(t); }
        }
        static ProcessModule Module(Process p, Func<ProcessModule, bool> test)
        {
            p.Refresh();
            return p.Modules.Cast<ProcessModule>().FirstOrDefault(test);
        }

        public static int Load(int pid, string coreDll, string fakeExe)
        {
            if (!Environment.Is64BitProcess) throw new Exception("o launcher precisa ser de 64 bits");
            if (!File.Exists(coreDll)) throw new Exception("shvi_core.dll não encontrado em " + coreDll);
            using (var p = Process.GetProcessById(pid))
            {
                var h = OpenProcess(0x043A, false, pid);
                if (h == IntPtr.Zero) throw new Exception("não abri o processo do jogo (erro " + Marshal.GetLastWin32Error() + ")");
                IntPtr local = IntPtr.Zero;
                try
                {
                    var title = p.Modules.Cast<ProcessModule>().Where(m => m.ModuleName.StartsWith("larp-image-", StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(m => m.ModuleMemorySize).FirstOrDefault();
                    if (title == null) throw new Exception("o jogo ainda não foi mapeado");
                    Func<ProcessModule, bool> isCore = m => string.Equals(m.FileName, coreDll, StringComparison.OrdinalIgnoreCase);
                    var core = Module(p, isCore);
                    if (core == null)
                    {
                        var loadLibrary = GetProcAddress(GetModuleHandleW("kernel32.dll"), "LoadLibraryW");
                        Run(h, loadLibrary, Put(h, Encoding.Unicode.GetBytes(coreDll + "\0")), 30000);
                        core = Module(p, isCore);
                        if (core == null) throw new Exception("o núcleo do trainer não carregou no jogo");
                    }
                    local = LoadLibraryExW(coreDll, IntPtr.Zero, 1);  // DONT_RESOLVE_DLL_REFERENCES: only to find the export
                    var export = local == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(local, "victory_on_title_mapped");
                    if (export == IntPtr.Zero) throw new Exception("shvi_core.dll sem victory_on_title_mapped");
                    var entry = new IntPtr(core.BaseAddress.ToInt64() + (export.ToInt64() - local.ToInt64()));
                    var exe = Put(h, Encoding.Unicode.GetBytes(fakeExe + "\0"));
                    var info = new byte[32];
                    BitConverter.GetBytes(32u).CopyTo(info, 0);
                    BitConverter.GetBytes(1u).CopyTo(info, 4);
                    BitConverter.GetBytes(title.BaseAddress.ToInt64()).CopyTo(info, 8);
                    BitConverter.GetBytes((long)title.ModuleMemorySize).CopyTo(info, 16);
                    BitConverter.GetBytes(exe.ToInt64()).CopyTo(info, 24);
                    return (int)Run(h, entry, Put(h, info), 60000);
                }
                finally
                {
                    if (local != IntPtr.Zero) FreeLibrary(local);
                    CloseHandle(h);
                }
            }
        }
    }
}
