// Native mods are available on both ports. LarpCity's additional tools are opt-in.
//
// Three kinds of mod, each where its loader looks for it:
//   - Native mods: .dll / .asi in <port>\mods (LarpCity also scans bin\mods and %LOCALAPPDATA%\larp\mods), which the port
//     loads at each start (apps/larp/src/mods.rs; LARP_NO_MODS=1 skips them). Off = the file renamed to <name>.off.
//   - File mods: folders in <game>\mods\<name>, served by openrage's or_loader.dll (MIT), itself a native mod. It is
//     installed here from its official GitHub release, the zip checked against the release's .sha256. Off = the
//     folder renamed to <name>.disabled. Under Larp this loader is untested: the page says so.
//   - The tools that make and inspect mods (OpenVI and others): opened, or their pages.
// Also here: the trainer's local dev server (DUCK_DEV=1), for the MCP tools of duck-trainer\tools\mcp.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DuckLauncher2
{
    // What Larp loads at start, and openrage's loader among it.
    static class Mods
    {
        public const string LoaderRepo = "ragetools/openrage";
        public const string LoaderFile = "or_loader.dll";

        // The folders Larp reads, in its own order (a file name found twice is loaded from the first).
        public static string[] NativeDirs(LarpInstall larp)
        {
            if (!larp.Valid) return new string[0];
            if (larp.Vodka) return new[] { MainDir(larp) };
            return new[]
            {
                MainDir(larp), Path.Combine(larp.Bin, "mods"), Path.Combine(Paths.Local, @"larp\mods"),
            };
        }
        public static string MainDir(LarpInstall larp)
        {
            if (!larp.Valid) throw new InvalidOperationException("Selecione uma instalação válida do " + larp.PortName + ".");
            return Path.Combine(larp.Folder, "mods");
        }
        public static string LoaderDll(LarpInstall larp) { return Path.Combine(MainDir(larp), LoaderFile); }
        static string LoaderStamp(LarpInstall larp) { return Path.Combine(MainDir(larp), "or_loader.txt"); }
        // On in any of the folders Larp reads (a switched-off one, or_loader.dll.off, does not count).
        public static bool LoaderActive(LarpInstall larp)
        {
            return larp.Valid && NativeDirs(larp).Any(d => File.Exists(Path.Combine(d, LoaderFile)));
        }
        public static string LoaderVersion(LarpInstall larp)
        {
            try
            {
                if (!File.Exists(LoaderStamp(larp))) return "";
                var m = Regex.Match(File.ReadLines(LoaderStamp(larp)).FirstOrDefault() ?? "", @"openrage\s+(\S+)");
                return m.Success ? m.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        public sealed class Native
        {
            public string File, Name, Dir;
            public bool On;
            public long Bytes;
            public DateTime Changed;
        }
        public static List<Native> ListNative(LarpInstall larp)
        {
            var list = new List<Native>();
            foreach (var dir in NativeDirs(larp))
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in new DirectoryInfo(dir).GetFiles().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    string name = f.Name;
                    bool off = name.EndsWith(".off", StringComparison.OrdinalIgnoreCase);
                    if (off) name = name.Substring(0, name.Length - 4);
                    string ext = Path.GetExtension(name).ToLowerInvariant();
                    if (ext != ".dll" && ext != ".asi") continue;
                    list.Add(new Native { File = f.FullName, Name = name, Dir = dir, On = !off, Bytes = f.Length, Changed = f.LastWriteTime });
                }
            }
            return list;
        }
        // On <-> off: <name> <-> <name>.off. Throws when the file is in use (the game is open).
        public static void SetNative(Native m, bool on)
        {
            string target = Path.Combine(m.Dir, on ? m.Name : m.Name + ".off");
            if (string.Equals(target, m.File, StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(target)) throw new IOException("já existe " + Path.GetFileName(target) + " nessa pasta");
            File.Move(m.File, target);
        }
        // Copies a .dll / .asi into <larp>\mods. Returns the copy's path.
        public static string AddNative(LarpInstall larp, string source)
        {
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext != ".dll" && ext != ".asi") throw new IOException("escolha um arquivo .dll ou .asi");
            Directory.CreateDirectory(MainDir(larp));
            string target = Path.Combine(MainDir(larp), Path.GetFileName(source));
            if (File.Exists(target) || File.Exists(target + ".off")) throw new IOException("já existe um mod com esse nome: " + Path.GetFileName(source));
            File.Copy(source, target);
            return target;
        }

        public sealed class FileMod
        {
            public string Path, Name;
            public bool On;
            public int Files;
        }
        public static string GameModsDir(string game) { return System.IO.Path.Combine(game, "mods"); }
        public static List<FileMod> ListFileMods(string game)
        {
            var list = new List<FileMod>();
            try
            {
                if (string.IsNullOrEmpty(game) || !Directory.Exists(GameModsDir(game))) return list;
                foreach (var d in new DirectoryInfo(GameModsDir(game)).GetDirectories().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (d.Name.StartsWith(".")) continue;   // the loader's own state
                    bool off = d.Name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                    int files = 0;
                    try { files = d.EnumerateFiles("*", SearchOption.AllDirectories).Take(100000).Count(); } catch { }
                    list.Add(new FileMod { Path = d.FullName, Name = off ? d.Name.Substring(0, d.Name.Length - 9) : d.Name, On = !off, Files = files });
                }
            }
            catch { }
            return list;
        }
        public static void SetFileMod(FileMod m, bool on)
        {
            string target = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(m.Path), on ? m.Name : m.Name + ".disabled");
            if (string.Equals(target, m.Path, StringComparison.OrdinalIgnoreCase)) return;
            if (Directory.Exists(target)) throw new IOException("já existe a pasta " + System.IO.Path.GetFileName(target));
            Directory.Move(m.Path, target);
        }

        static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
        static WebClient Client()
        {
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "DuckLauncher";
            return wc;
        }
        // Downloads the latest release's loader, checks the zip against its published SHA-256 and puts or_loader.dll in
        // <larp>\mods. Nothing is installed when the sum differs. Returns the release's tag.
        public static string InstallLoader(LarpInstall larp)
        {
            if (larp.Vodka) throw new InvalidOperationException("O loader do openrage só está disponível no LarpCity.");
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string json, tag, zipUrl, sums;
            using (var wc = Client()) json = wc.DownloadString("https://api.github.com/repos/" + LoaderRepo + "/releases/latest");
            tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
            zipUrl = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"(https://github\\.com/" + Regex.Escape(LoaderRepo) + "/[^\"]+/openrage-mod-loader-[^\"/]+-windows-x64\\.zip)\"").Groups[1].Value;
            if (zipUrl.Length == 0) throw new Exception("o release " + tag + " do openrage não traz o loader para Windows");
            byte[] zip;
            using (var wc = Client()) zip = wc.DownloadData(zipUrl);
            using (var wc = Client()) sums = wc.DownloadString(zipUrl + ".sha256");
            string expected = Regex.Match(sums, "[0-9a-fA-F]{64}").Value.ToLowerInvariant(), actual;
            using (var sha = SHA256.Create()) actual = Hex(sha.ComputeHash(zip));
            if (expected.Length == 0 || expected != actual) throw new Exception("o arquivo baixado não confere com o SHA-256 publicado no release (nada foi instalado)");

            string dir = MainDir(larp), dll = LoaderDll(larp), tmp = dll + ".new";
            Directory.CreateDirectory(dir);
            using (var za = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            {
                var e = za.Entries.FirstOrDefault(x => x.Name.Equals(LoaderFile, StringComparison.OrdinalIgnoreCase));
                if (e == null) throw new Exception("o zip do release não tem " + LoaderFile);
                using (var s = e.Open())
                using (var f = File.Create(tmp)) s.CopyTo(f);
            }
            string dllSum;
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(tmp)) dllSum = Hex(sha.ComputeHash(f));
            if (File.Exists(dll)) File.Delete(dll);
            if (File.Exists(dll + ".off")) File.Delete(dll + ".off");
            File.Move(tmp, dll);
            File.WriteAllText(LoaderStamp(larp), "openrage " + tag + "\r\n" + LoaderFile + " sha256 " + dllSum + "\r\nzip sha256 " + actual + "\r\nde " + zipUrl +
                "\r\ninstalado em " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\nlicença MIT (OpenRage contributors)\r\n", new UTF8Encoding(false));
            return tag;
        }
        public static void RemoveLoader(LarpInstall larp)
        {
            foreach (var f in new[] { LoaderDll(larp), LoaderDll(larp) + ".off", LoaderStamp(larp), Path.Combine(MainDir(larp), "oml.log") })
                if (File.Exists(f)) File.Delete(f);
        }
        // The loader's log: beside the DLL or in the game's folder, the newer of the two. Empty when it never ran.
        public static string LoaderLog(LarpInstall larp, string game)
        {
            return new[] { Path.Combine(MainDir(larp), "oml.log"), string.IsNullOrEmpty(game) ? "" : Path.Combine(game, "oml.log") }
                .Where(p => p.Length > 0 && File.Exists(p)).OrderByDescending(p => File.GetLastWriteTime(p)).FirstOrDefault() ?? "";
        }
    }

    sealed partial class MainWindow
    {
        CheckBox swMods, swDuckDev;
        StackPanel devMods, viceRows;
        bool viceBusy;
        StackPanel nativeList, fileModList;
        TextBlock loaderState, loaderNote, nativeCaption, fileModCaption;
        Button loaderInstall, loaderRemove, loaderLog, openViButton;
        bool loaderBusy;

        // Where mods are found: PortWatch's catalogue (every entry a public GitHub repository), and the index of tools.
        const string ModsSite = "https://portwatch-vi.xyz/mods";
        const string ToolsList = "https://github.com/Ahmet-Dedeler/awesome-gta6-reverse-engineering";
        static string OpenViExe { get { return Path.Combine(Paths.Local, @"OpenVI\openvi.exe"); } }
        bool DevMode { get { return !larp.Vodka && cfg.Flag("dev_mode", false); } }

        FrameworkElement BuildMods()
        {
            StackPanel col, rows;
            var page = Ui.Page(out col);
            col.Children.Add(Header("Mods · " + larp.PortName, "Adicione seus arquivos .dll ou .asi com o jogo fechado. As alterações valem na próxima partida."));
            col.Children.Add(Section("Ao abrir o jogo", Glyph.Play, out rows));
            swMods = Ui.Switch(cfg.Flag("mods", true), on => { cfg.Set("mods", on); RefreshMods(); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Carregar os mods", "Desligue para iniciar o " + larp.PortName + " sem os plugins da lista. O Duck Trainer tem seu próprio interruptor.", swMods));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("Pasta de mods", larp.Valid ? Mods.MainDir(larp) : "Selecione a pasta do " + larp.PortName + " no Início.",
                Ui.Btn("Abrir pasta", Glyph.Folder, "Btn", (s, e) => {
                    try { Files.Open(Directory.CreateDirectory(Mods.MainDir(larp)).FullName); }
                    catch (Exception ex) { Toast(ex.Message, true); }
                })));
            if (larp.Vodka)
                rows.Children.Add(Ui.Text("Ao atualizar o VODKA, os plugins ficam na versão anterior. Confira a compatibilidade antes de adicioná-los à nova pasta.", 12, "Sub", false, true).M(0, 8, 0, 0));

            nativeCaption = Ui.Caps("Mods nativos");
            nativeCaption.VerticalAlignment = VerticalAlignment.Center;
            var head = Ui.Columns("*", "auto");
            head.Children.Add(nativeCaption.M(4, 0, 0, 0).At(0, 0));
            head.Children.Add(Ui.H(
                Ui.Btn("Adicionar mod...", Glyph.Add, "BtnPrimary", (s, e) => AddNativeMod()),
                Ui.Btn("Atualizar lista", Glyph.Refresh, "BtnGhost", (s, e) => { RefreshMods(); RefreshEnvPreview(); }).M(4, 0, 0, 0)).At(0, 1));
            col.Children.Add(head.M(0, 6, 0, 8));
            nativeList = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            col.Children.Add(nativeList);

            devMods = null;
            if (!larp.Vodka)
            {
                devMods = new StackPanel();
                BuildDevMods(devMods);
                col.Children.Add(devMods);
            }
            return page;
        }

        void BuildDevMods(StackPanel col)
        {
            StackPanel rows;

            // the easy way in: where mods are found
            var find = Ui.Btn("Abrir o catálogo de mods", Glyph.Globe, "BtnPrimary", (s, e) => Files.Open(ModsSite));
            find.Height = 44;
            find.Padding = new Thickness(20, 0, 22, 0);
            find.Tip(ModsSite);
            var tools = Ui.Btn("Lista de ferramentas", Glyph.Open, "Btn", (s, e) => Files.Open(ToolsList));
            tools.Height = 44;
            tools.Tip(ToolsList);
            var findIcon = new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(15), Background = Ui.B("Accent"), Child = Ui.Icon(Glyph.Mods, 22, "Text") };
            ((TextBlock)findIcon.Child).HorizontalAlignment = HorizontalAlignment.Center;
            var findGrid = Ui.Columns("auto", "*", "auto");
            findGrid.Children.Add(findIcon.At(0, 0));
            findGrid.Children.Add(Ui.V(Ui.Caps("Achar mods"), Ui.Title("Catálogo do PortWatch", 20).M(0, 3, 0, 0),
                Ui.Text("Launchers, menus, multiplayer e correções para as versões de PC, com o código de cada um no GitHub.", 12.5, "Sub", false, true).M(0, 3, 0, 0)).M(16, 0, 16, 0).At(0, 1));
            findGrid.Children.Add(Ui.H(find, tools.M(10, 0, 0, 0)).At(0, 2));
            var findCard = Ui.Card(findGrid, 20);
            findCard.Margin = new Thickness(0, 0, 0, 14);
            col.Children.Add(findCard);

            col.Children.Add(Section("Desenvolvedor", Glyph.Tune, out rows));
            swDuckDev = Ui.Switch(false, on => { cfg.Set("duck_dev", on); RefreshEnvPreview(); });
            rows.Children.Add(Ui.Row("Servidor de dev do trainer", "DUCK_DEV=1: o Duck Trainer abre uma porta só neste PC (127.0.0.1:47777) para as ferramentas de desenvolvimento lerem e escreverem na memória do jogo. Deixe desligado para jogar.", swDuckDev));

            viceRows = null;
            if (File.Exists(ViceExe)) col.Children.Add(Section("ViceRPF · pacotes RPF9", Glyph.Mods, out viceRows));

            // openrage's loader and the file mods it serves
            col.Children.Add(Section("Loader de mods de arquivos  ·  openrage", Glyph.Download, out rows));
            loaderState = Ui.Text("", 14, "Text", true);
            loaderNote = Ui.Text("", 12, "Sub", false, true);
            loaderInstall = Ui.Btn("Instalar", Glyph.Download, "BtnPrimary", (s, e) => InstallLoader());
            loaderInstall.Padding = new Thickness(16, 0, 18, 0);
            loaderRemove = Ui.Btn("Remover", Glyph.Delete, "Btn", (s, e) => RemoveLoader());
            loaderLog = Ui.Btn("Log", Glyph.Open, "BtnGhost", (s, e) =>
            {
                string log = Mods.LoaderLog(larp, cfg.Game);
                if (log.Length > 0) Files.Open(log); else Toast("O loader ainda não escreveu um log.", true);
            });
            var top = Ui.Columns("*", "auto");
            top.Children.Add(Ui.V(loaderState, loaderNote.M(0, 4, 0, 0)).M(0, 0, 18, 0).At(0, 0));
            top.Children.Add(Ui.H(loaderInstall, loaderRemove.M(8, 0, 0, 0), loaderLog.M(4, 0, 0, 0)).At(0, 1));
            rows.Children.Add(top);
            rows.Children.Add(Ui.Text("Serve ao jogo arquivos soltos de uma pasta por mod, sem alterar nada do jogo: dados (.meta, .xml, .ymt...), filmes Scaleform e arquivos inteiros. O or_loader.dll vem do release oficial do openrage (licença MIT), com o SHA-256 conferido. No LarpCity este loader ainda não foi testado: se o jogo não abrir com ele, remova-o aqui.", 12, "Dim", false, true).M(0, 12, 0, 0));
            rows.Children.Add(Ui.Line());
            fileModCaption = Ui.Caps("Mods de arquivos");
            fileModCaption.VerticalAlignment = VerticalAlignment.Center;
            var fhead = Ui.Columns("*", "auto");
            fhead.Children.Add(fileModCaption.At(0, 0));
            fhead.Children.Add(Ui.Btn("Pasta de mods do jogo", Glyph.Folder, "BtnGhost", (s, e) =>
            {
                if (cfg.Game.Length == 0 || !Directory.Exists(cfg.Game)) { Toast("Escolha a pasta do jogo na página Início.", true); return; }
                Directory.CreateDirectory(Mods.GameModsDir(cfg.Game));
                Files.Open(Mods.GameModsDir(cfg.Game));
            }).At(0, 1));
            rows.Children.Add(fhead);
            fileModList = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            rows.Children.Add(fileModList);

            // tools
            col.Children.Add(Section("Ferramentas", Glyph.Tune, out rows));
            openViButton = Ui.Btn("OpenVI", Glyph.Search, "Btn", (s, e) =>
            {
                if (File.Exists(OpenViExe)) Files.Open(OpenViExe); else Files.Open("https://github.com/TheoBIET/OpenVI/releases");
            });
            rows.Children.Add(Ui.Row("OpenVI", "Navega e cataloga os arquivos do jogo (só leitura): modelos, texturas, dados.", openViButton));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("openrage", "Monta mods de arquivos soltos; é o projeto do loader acima.", Ui.Btn("Página", Glyph.Open, "Btn", (s, e) => Files.Open("https://github.com/" + Mods.LoaderRepo))));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("ViceRPF", "Abre e reconstrói arquivos RPF do jogo.", Ui.Btn("Página", Glyph.Open, "Btn", (s, e) => Files.Open("https://github.com/0x000NULL/vicerpf"))));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("SixNG", "Outra ferramenta para explorar os arquivos e dados do jogo.", Ui.Btn("Página", Glyph.Open, "Btn", (s, e) => Files.Open("https://github.com/holdmysocks/SixNG"))));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("gta6-explorer", "Explorador dos arquivos do jogo no navegador.", Ui.Btn("Página", Glyph.Open, "Btn", (s, e) => Files.Open("https://github.com/HolyRoses/gta6-explorer"))));
            rows.Children.Add(Ui.Line());
            rows.Children.Add(Ui.Row("ScriptHook VI", "O runtime de scripts que o Duck Trainer usa; a pasta dos plugins (.asi) dele.",
                Ui.Btn("Plugins", Glyph.Folder, "Btn", (s, e) => { string p = Path.Combine(Paths.TrainerRoot, @"shvi\plugins"); if (Directory.Exists(p)) Files.Open(p); else Toast("O trainer ainda não foi instalado (abra o jogo uma vez).", true); })));
        }

        void RefreshDevMode()
        {
            if (devMods != null) devMods.Visibility = DevMode ? Visibility.Visible : Visibility.Collapsed;
        }

        void RefreshMods()
        {
            swMods.IsChecked = cfg.Flag("mods", true);
            nativeList.Children.Clear();
            List<Mods.Native> native;
            try { native = Mods.ListNative(larp); }
            catch (Exception ex)
            {
                nativeCaption.Text = "MODS NATIVOS";
                nativeList.Children.Add(Ui.Card(Ui.Text("Não consegui ler a pasta: " + ex.Message, 13, "Warn", false, true), 20));
                return;
            }
            nativeCaption.Text = ("Mods nativos  ·  " + native.Count + (swMods.IsChecked == true ? "" : "  ·  carregamento desligado")).ToUpperInvariant();
            if (native.Count == 0)
                nativeList.Children.Add(Ui.Card(Ui.Text(larp.Valid
                    ? "Nenhum mod nativo. Use “Adicionar mod...” para copiar plugins. Se o mod incluir pastas de dados, copie-as também pelo botão “Abrir pasta”."
                    : larp.PortName + " não encontrado.", 13, "Sub", false, true), 20));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in native)
            {
                // Larp loads a name once: the first folder that has it
                bool shadowed = m.On && !seen.Add(m.Name);
                nativeList.Children.Add(NativeRow(m, shadowed));
            }

            if (!DevMode) return;
            if (viceRows != null) RefreshVice();
            swDuckDev.IsChecked = cfg.Flag("duck_dev", false);

            // loader
            bool have = larp.Valid && File.Exists(Mods.LoaderDll(larp)), parked = larp.Valid && File.Exists(Mods.LoaderDll(larp) + ".off");
            string version = Mods.LoaderVersion(larp);
            loaderState.Text = loaderBusy ? "Baixando..." : have ? "Instalado" + (version.Length > 0 ? "  ·  openrage " + version : "") : parked ? "Instalado, mas desligado" : "Não instalado";
            loaderState.Foreground = Ui.B(have && !loaderBusy ? "Good" : "Text");
            string log = larp.Valid ? Mods.LoaderLog(larp, cfg.Game) : "";
            loaderNote.Text = have ? Mods.LoaderDll(larp) + (log.Length > 0 ? "\nÚltimo log: " + File.GetLastWriteTime(log).ToString("dd/MM/yyyy HH:mm") : "\nAinda não rodou: entra na próxima abertura do jogo.")
                : "Um clique baixa o or_loader.dll do último release de github.com/" + Mods.LoaderRepo + " para a pasta mods do Larp.";
            ((TextBlock)((StackPanel)loaderInstall.Content).Children[1]).Text = have || parked ? "Atualizar" : "Instalar";
            loaderInstall.IsEnabled = !loaderBusy && larp.Valid;
            loaderRemove.Visibility = have || parked ? Visibility.Visible : Visibility.Collapsed;
            loaderLog.Visibility = log.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            // file mods
            var fileMods = Mods.ListFileMods(cfg.Game);
            fileModCaption.Text = ("Mods de arquivos  ·  " + fileMods.Count).ToUpperInvariant();
            fileModList.Children.Clear();
            if (fileMods.Count == 0)
                fileModList.Children.Add(Ui.Text("Nenhum. Cada mod é uma pasta em <jogo>\\mods\\<nome>, com data\\<device>\\<caminho>, stream\\ ou files\\ dentro.", 12.5, "Sub", false, true));
            foreach (var m in fileMods) fileModList.Children.Add(FileModRow(m, have));

            ((TextBlock)((StackPanel)openViButton.Content).Children[1]).Text = File.Exists(OpenViExe) ? "Abrir o OpenVI" : "Baixar o OpenVI";
        }

        static string ViceExe { get { return Path.Combine(Paths.Dir, @"tools\vicerpf\vicerpf.exe"); } }

        void RefreshVice()
        {
            viceRows.Children.Clear();
            if (!larp.Valid || !File.Exists(ViceExe))
            {
                viceRows.Children.Add(Ui.Text("Larp ou tools\\vicerpf\\vicerpf.exe não encontrado.", 13, "Sub", false, true));
                return;
            }
            if (viceBusy) { viceRows.Children.Add(Ui.Text("ViceRPF trabalhando…", 13, "Text")); return; }
            var mods = Mods.MainDir(larp);
            var packages = Path.Combine(mods, @"vicerpf\packages");
            var enabled = cfg.Flag("mods", true) && File.Exists(Path.Combine(mods, "vicerpf_mods.dll"));
            viceRows.Children.Add(Ui.Text(enabled
                ? "Loader habilitado. Instalação não confirma leitura em jogo. Use Verificar leitura após jogar."
                : "Loader desativado ou ausente. Confira Carregar os mods e vicerpf_mods.dll em Mods nativos.", 12.5, "Sub", false, true));
            var add = Ui.Btn("Instalar pacote", Glyph.Add, "Btn", (s, e) =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "ViceRPF|vicerpf-mod.json" };
                if (dialog.ShowDialog(this) == true && Path.GetFileName(dialog.FileName) == "vicerpf-mod.json")
                    RunVice("install", Path.GetDirectoryName(dialog.FileName));
            });
            var reads = Ui.Btn("Verificar leitura", Glyph.Search, "Btn", (s, e) => RunVice("reads", null));
            viceRows.Children.Add(Ui.H(add, reads.M(8, 0, 0, 0)).M(0, 10, 0, 6));
            if (!Directory.Exists(packages)) return;
            foreach (var dir in Directory.GetDirectories(packages))
            {
                if (!File.Exists(Path.Combine(dir, "vicerpf-mod.json"))) continue;
                string name = Path.GetFileName(dir);
                var remove = Ui.Btn("Remover", Glyph.Delete, "Btn", async (s, e) =>
                {
                    if (await Confirm("Remover pacote ViceRPF?", name + "\nO ViceRPF vai reconstruir as cópias na pasta mods.", "Remover", true))
                        RunVice("uninstall", name);
                });
                viceRows.Children.Add(Ui.Row(name, "Instalado em mods\\vicerpf", remove));
            }
        }

        async void RunVice(string action, string value)
        {
            if (larp.Vodka || Busy || !larp.Valid || GameOpenForMods()) return;
            string game = cfg.Game, mods = Mods.MainDir(larp);
            if (!File.Exists(Path.Combine(game, Paths.TitleExe))) { Toast("Escolha a pasta do jogo.", true); return; }
            viceBusy = true;
            RefreshVice();
            try
            {
                await Task.Run(() =>
                {
                    if (action == "install") ViceCommand("check", game, value, mods);
                    ViceCommand(action, game, value, mods);
                });
                Toast(action == "reads" ? "Leituras do ViceRPF disponíveis em Registro." : "Pacotes ViceRPF atualizados.");
            }
            catch (Exception ex) { Toast(ex.GetBaseException().Message, true); }
            finally { viceBusy = false; RefreshMods(); }
        }

        static void ViceCommand(string action, string game, string value, string mods)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(ViceExe) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            Func<string, string> quote = s => "\"" + s.TrimEnd('\\') + "\"";
            psi.Arguments = "mod " + action + " " + quote(game) + (value == null ? "" : " " + quote(value)) + " --mods " + quote(mods);
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                var stdout = p.StandardOutput.ReadToEndAsync();
                var stderr = p.StandardError.ReadToEndAsync();
                p.WaitForExit();
                string result = (stdout.Result + "\n" + stderr.Result).Trim();
                Log.Write("ViceRPF " + action + ": " + result);
                if (p.ExitCode != 0)
                    throw new IOException(result.Contains("no reads of rebuilt archives")
                        ? "Sem leitura registrada dos RPF modificados na última sessão."
                        : "ViceRPF: consulte o erro em Registro.");
            }
        }

        bool GameOpenForMods()
        {
            if (!larp.Valid) { Toast("Selecione a pasta do " + larp.PortName + " no Início.", true); return true; }
            if (Busy) { Toast("Aguarde a operação terminar.", true); return true; }
            if (!session.Active && !LarpInstall.AnyRunning()) return false;
            Toast("Feche o jogo antes de mexer nos mods: os arquivos estão em uso.", true);
            return true;
        }

        Border NativeRow(Mods.Native m, bool shadowed)
        {
            bool loader = !larp.Vodka && m.Name.Equals(Mods.LoaderFile, StringComparison.OrdinalIgnoreCase);
            var icon = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Background = Ui.B("Field"), Child = Ui.Icon(loader ? Glyph.Download : Glyph.Chip, 16, m.On ? "Orange" : "Sub") };
            ((TextBlock)icon.Child).HorizontalAlignment = HorizontalAlignment.Center;
            string where = m.Dir.StartsWith(larp.Folder, StringComparison.OrdinalIgnoreCase) ? m.Dir.Substring(larp.Folder.Length).TrimStart('\\') : m.Dir;
            string line = (loader ? "loader de mods de arquivos (openrage)  ·  " : "") + Files.Size(m.Bytes) + "  ·  " + m.Changed.ToString("dd/MM/yyyy HH:mm") + "  ·  " + where
                + (shadowed ? "  ·  não é carregado: há outro com o mesmo nome antes" : "");
            var sw = Ui.Switch(m.On, null);
            sw.Click += (s, e) =>
            {
                bool want = sw.IsChecked == true;
                if (GameOpenForMods()) { sw.IsChecked = !want; return; }
                try { Mods.SetNative(m, want); Log.Write("mod " + m.Name + (want ? " ligado" : " desligado")); }
                catch (Exception ex) { Toast("Não mudei: " + ex.Message, true); }
                RefreshMods();
                RefreshEnvPreview();
            };
            var delete = Ui.Btn(null, Glyph.Delete, "BtnGhost", async (s, e) =>
            {
                if (GameOpenForMods()) return;
                if (!await Confirm("Remover este mod?", "\"" + m.Name + "\" vai para a Lixeira.", "Remover", true)) return;
                if (GameOpenForMods()) return;
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(m.File, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    Log.Write("mod " + m.Name + " removido (Lixeira)");
                }
                catch (Exception ex) { Toast("Não removi: " + ex.Message, true); }
                RefreshMods();
                RefreshEnvPreview();
            }).Tip("Remover (vai para a Lixeira)");
            var g = Ui.Columns("auto", "*", "auto");
            g.Children.Add(icon.At(0, 0));
            g.Children.Add(Ui.V(Ui.Text(m.Name, 14.5, m.On ? "Text" : "Sub", true), Ui.Text(line, 12, shadowed ? "Warn" : "Sub").M(0, 3, 0, 0)).M(14, 0, 14, 0).At(0, 1));
            g.Children.Add(Ui.H(sw, delete.M(8, 0, 0, 0)).At(0, 2));
            var card = Ui.Card(g, 14);
            card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }

        Grid FileModRow(Mods.FileMod m, bool loaderInstalled)
        {
            var sw = Ui.Switch(m.On, null);
            sw.Click += (s, e) =>
            {
                bool want = sw.IsChecked == true;
                if (GameOpenForMods()) { sw.IsChecked = !want; return; }
                try { Mods.SetFileMod(m, want); Log.Write("mod de arquivos " + m.Name + (want ? " ligado" : " desligado")); }
                catch (Exception ex) { Toast("Não mudei: " + ex.Message, true); }
                RefreshMods();
            };
            string hint = m.Files + (m.Files == 1 ? " arquivo" : " arquivos") + (m.On && !loaderInstalled ? "  ·  precisa do loader instalado" : "");
            var open = Ui.Btn(null, Glyph.Folder, "BtnGhost", (s, e) => { if (Directory.Exists(m.Path)) Files.Open(m.Path); }).Tip("Abrir a pasta do mod");
            return Ui.Row(m.Name, hint, Ui.H(open.M(0, 0, 8, 0), sw));
        }

        void AddNativeMod()
        {
            if (GameOpenForMods()) return;
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Escolha o mod (.dll ou .asi)", Filter = "Mods nativos (*.dll;*.asi)|*.dll;*.asi", Multiselect = true };
            if (d.ShowDialog(this) != true || GameOpenForMods()) return;
            int added = 0;
            foreach (var f in d.FileNames)
            {
                try { Mods.AddNative(larp, f); added++; Log.Write("mod adicionado: " + Path.GetFileName(f)); }
                catch (Exception ex) { Toast("Não adicionei " + Path.GetFileName(f) + ": " + ex.Message, true); }
            }
            if (added > 0) Toast(added + (added == 1 ? " mod adicionado." : " mods adicionados.") + (cfg.Flag("mods", true) ? "" : " Ative “Carregar os mods” para usar."));
            RefreshMods();
            RefreshEnvPreview();
        }

        async void InstallLoader()
        {
            if (loaderBusy || !larp.Valid) return;
            if (GameOpenForMods()) return;
            loaderBusy = true;
            RefreshMods();
            var install = larp;
            string tag = null, error = null;
            Log.Write("mods: baixando o loader do openrage (github.com/" + Mods.LoaderRepo + ", último release)...");
            try { tag = await Task.Run(() => Mods.InstallLoader(install)); }
            catch (Exception ex) { error = ex.GetBaseException().Message; }
            loaderBusy = false;
            if (error == null) { Log.Write("mods: loader instalado (openrage " + tag + ") em " + Mods.LoaderDll(install)); Toast("Loader do openrage " + tag + " instalado. Entra na próxima abertura do jogo."); }
            else { Log.Write("mods: loader não instalado: " + error); Toast("Não instalei o loader: " + error, true); }
            RefreshMods();
            RefreshEnvPreview();
        }

        async void RemoveLoader()
        {
            if (GameOpenForMods()) return;
            if (!await Confirm("Remover o loader do openrage?", "Os mods de arquivos continuam na pasta do jogo, mas deixam de ser carregados.", "Remover", true)) return;
            try { Mods.RemoveLoader(larp); Log.Write("mods: loader do openrage removido"); Toast("Loader removido."); }
            catch (Exception ex) { Toast("Não removi: " + ex.Message, true); }
            RefreshMods();
            RefreshEnvPreview();
        }
    }
}
