// Duck Launcher: updating LarpCity or VODKA, when the player says yes.
//
// A new official release (github.com/larpcity/larp/releases, never a pre-release) is offered once when the launcher
// opens, and stays on the Home page's version card. Accepted, the launcher:
//   1. backs up the saves (a "safety" backup, as before a restore);
//   2. downloads the release's Windows NVIDIA FULL zip and checks it against the SHA-256 GitHub publishes for it;
//   3. unpacks it to a NEW folder beside the current one (larp-<tag>): the current install is not touched;
//   4. runs the package's own update-from-old-folder.ps1 to bring saves, settings, game folder, mods and the shader
//      cache over, and checks that the saves arrived;
//   5. only then starts using the new folder. The old one stays, to go back to (Home > Pastas > Larp...).
// Anything failing before step 5 leaves the launcher on the version it had.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace DuckLauncher2
{
    static class LarpUpdater
    {
        public const string Repo = "larpcity/larp";

        public sealed class Release
        {
            public string Tag = "", Page = "", ZipName = "", ZipUrl = "", Sha256 = "";
            public long Size;
            public bool Vodka;
            public bool Amd;   // the AMD Radeon package of the release; else the NVIDIA one
            // The folder a release is installed to, beside the current one.
            public string FolderName { get { return Vodka ? "vodka-" + Tag : "larp-" + Tag + (Amd ? "-amd" : ""); } }
            // The package can be installed by the launcher: it has the zip, and a checksum to hold it to.
            public bool Installable { get { return ZipUrl.Length > 0 && Sha256.Length == 64 && Size > 0; } }
        }

        [DataContract]
        sealed class GithubRelease
        {
            [DataMember] public string tag_name { get; set; }
            [DataMember] public bool draft { get; set; }
            [DataMember] public bool prerelease { get; set; }
            [DataMember] public Asset[] assets { get; set; }
        }

        [DataContract]
        sealed class Asset
        {
            [DataMember] public string name { get; set; }
            [DataMember] public string browser_download_url { get; set; }
            [DataMember] public string digest { get; set; }
            [DataMember] public long size { get; set; }
        }

        public static Release Latest(bool amd) { return FetchLatest(false, amd); }

        public static Release FetchLatest(bool vodka, bool amd)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + (vodka ? VodkaPort.Repo : Repo) + "/releases/latest");
            req.UserAgent = "DuckLauncher";
            req.Timeout = req.ReadWriteTimeout = 15000;
            using (var response = req.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var r = ParseRelease(reader.ReadToEnd(), vodka, amd);
                if (r.Tag.Length == 0) throw new InvalidDataException("O GitHub não retornou uma versão estável reconhecida.");
                return r;
            }
        }

        public static Release Parse(string json, bool amd) { return ParseRelease(json, false, amd); }

        // Read a single asset as a unit: never borrow a size or digest from a different asset or release notes.
        public static Release ParseRelease(string json, bool vodka, bool amd)
        {
            var r = new Release { Vodka = vodka, Amd = !vodka && amd };
            GithubRelease info;
            using (var input = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                info = (GithubRelease)new DataContractJsonSerializer(typeof(GithubRelease)).ReadObject(input);
            if (info == null || info.draft || info.prerelease || !LarpInstall.StableTag(info.tag_name)) return r;
            r.Tag = info.tag_name;
            string releases = vodka ? VodkaPort.Releases : "https://github.com/" + Repo + "/releases";
            r.Page = releases + "/tag/" + r.Tag;
            string name = vodka ? VodkaPort.ZipName : "larp-" + r.Tag + (amd ? "-amd-windows-amd-FULL.zip" : "-windows-FULL.zip");
            string url = releases + "/download/" + r.Tag + "/" + name;
            foreach (var asset in info.assets ?? new Asset[0])
            {
                if (asset == null || asset.name != name || asset.browser_download_url != url || asset.size <= 0 ||
                    !Regex.IsMatch(asset.digest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z")) continue;
                r.ZipName = name;
                r.ZipUrl = url;
                r.Size = asset.size;
                r.Sha256 = asset.digest.Substring(7).ToLowerInvariant();
                break;
            }
            return r;
        }

        public static bool Newer(Release r, LarpInstall current)
        {
            return r != null && r.Vodka == current.Vodka && r.Tag.Length > 0 &&
                (!current.Valid || LarpInstall.VersionOf(r.Tag) > LarpInstall.VersionOf(current.Version));
        }

        static long FolderSize(string dir)
        {
            try { return Directory.Exists(dir) ? new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; }
            catch { return 0; }
        }

        // Downloads, checks, unpacks beside `old` and brings the player's things over. Returns the new folder.
        // `progress`: what is happening, and how far (0..1, or -1 when it cannot be told). Throws with a message for the
        // player; whatever it had made by then is removed.
        public static string Install(Release r, LarpInstall old, Action<string, double> progress)
        {
            if (old.Vodka != r.Vodka) throw new InvalidOperationException("O pacote não corresponde ao port selecionado.");
            bool installed = old.Valid;
            if (r.Vodka)
            {
                if (!LarpInstall.StableTag(r.Tag) || r.Amd) throw new InvalidDataException("Versão do VODKA inválida.");
                if (File.Exists(old.Exe) && !installed) throw new IOException("Confira a pasta do VODKA antes de atualizar.");
                if (installed && r.Tag == old.Version)
                {
                    VodkaPort.Provision(old, progress);
                    return old.Folder;
                }
                if (!Newer(r, old) || r.ZipName != VodkaPort.ZipName || r.ZipUrl != VodkaPort.Releases + "/download/" + r.Tag + "/" + VodkaPort.ZipName)
                    throw new InvalidDataException("Use o pacote oficial de uma versão mais recente do VODKA.");
            }
            if (!r.Installable) throw new Exception("este release não traz o zip do Windows com SHA-256 publicado");
            string parent = installed ? Path.GetDirectoryName(old.Folder) : Paths.Ports;
            string target = Path.Combine(parent, r.FolderName);
            // The version already unpacked there (the Duck Launcher installer brings the newest Larp with it): used as
            // it is, and the player's things are brought over only when it has no saves of its own.
            var there = new LarpInstall(target, r.Vodka);
            if (r.Vodka && Directory.Exists(target))
                throw new IOException("Já existe a pasta " + target + ". Se quiser usar essa instalação, selecione-a em Início > Pastas > VODKA.");
            bool reuse = !r.Vodka && there.Valid && LarpInstall.VersionOf(there.Version) == LarpInstall.VersionOf(r.Tag) && there.Amd == r.Amd;
            if (Directory.Exists(target) && !reuse) throw new Exception("já existe a pasta " + target + ", e ela não é o Larp " + r.Tag + ". Renomeie-a ou escolha outra em Início > Pastas > Larp...");
            if (reuse)
            {
                if (old.Valid && SaveManager.Info(there.TitleData).Files == 0 && SaveManager.Info(old.TitleData).Files > 0)
                    Migrate(r, old, there, true, FolderSize(old.Cache), progress);
                return target;
            }
            string tmp = Path.Combine(parent, ".duck-update-" + Guid.NewGuid().ToString("N"));
            bool made = false, moved = false;
            try
            {
                Directory.CreateDirectory(tmp);
                long cache = !r.Vodka && old.Valid ? FolderSize(old.Cache) : 0;
                long free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(parent))).AvailableFreeSpace;
                if (free < r.Size * 4 + (1L << 30)) throw new Exception("pouco espaço em disco em " + Path.GetPathRoot(Path.GetFullPath(parent)) + " (livre: " + Files.Size(free) + ")");

                // the zip, held to the checksum GitHub publishes for it
                string zip = Path.Combine(tmp, r.ZipName);
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(r.ZipUrl);
                req.UserAgent = "DuckLauncher";
                req.ReadWriteTimeout = 60000;
                string sum;
                using (var sha = SHA256.Create())
                {
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var s = resp.GetResponseStream())
                    using (var f = File.Create(zip))
                    {
                        var buf = new byte[1 << 16];
                        long got = 0;
                        int n, lastShown = -1;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            f.Write(buf, 0, n);
                            sha.TransformBlock(buf, 0, n, null, 0);
                            got += n;
                            if (got > r.Size + (1 << 20)) throw new Exception("o download veio maior do que o release diz (nada foi instalado)");
                            int shown = (int)(got * 200 / r.Size);
                            if (shown != lastShown) { lastShown = shown; progress("Baixando " + r.ZipName + "  ·  " + Files.Size(got) + " de " + Files.Size(r.Size), Math.Min(1.0, (double)got / r.Size)); }
                        }
                        sha.TransformFinalBlock(buf, 0, 0);
                        if (got != r.Size) throw new Exception("o download veio incompleto (" + Files.Size(got) + " de " + Files.Size(r.Size) + "; nada foi instalado)");
                    }
                    sum = string.Concat(sha.Hash.Select(b => b.ToString("x2")));
                }
                if (sum != r.Sha256) throw new Exception("o arquivo baixado não confere com o SHA-256 publicado no release (nada foi instalado)");

                // unpacked where nothing else is, every path kept inside it
                progress("Extraindo o " + r.Tag + "...", -1);
                string x = Path.Combine(tmp, "x");
                Directory.CreateDirectory(x);
                string inside = Path.GetFullPath(x) + "\\";
                using (var za = ZipFile.OpenRead(zip))
                    foreach (var e in za.Entries)
                    {
                        string dest = Path.GetFullPath(Path.Combine(x, e.FullName.Replace('/', '\\')));
                        if (!dest.StartsWith(inside, StringComparison.OrdinalIgnoreCase)) throw new Exception("o zip tem um caminho fora da pasta (" + e.FullName + "); nada foi instalado");
                        if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(dest); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        e.ExtractToFile(dest, false);
                    }
                if (r.Vodka)
                {
                    VodkaPort.PrepareUpdate(r, installed ? old : null, new LarpInstall(x, true), progress);
                    Directory.Move(x, target);
                    try { Directory.Delete(tmp, true); } catch { }
                    return target;
                }
                string root = new[] { Path.Combine(x, "Larp"), x }.Concat(Directory.GetDirectories(x)).FirstOrDefault(d => File.Exists(Path.Combine(d, @"bin\larp.exe")));
                if (root == null) throw new Exception("o zip não tem bin\\larp.exe; nada foi instalado");
                Directory.Move(root, target);
                made = true;
                var fresh = new LarpInstall(target);
                if (!fresh.Valid) throw new Exception("a pasta nova ficou sem bin\\larp.exe");

                // the player's things, by the package's own script (it never deletes from the old folder; with Copy it
                // leaves the old cache where it is too)
                if (old.Valid)
                {
                    bool copy = free > cache + r.Size * 4 + (5L << 30);
                    moved = !copy;
                    Migrate(r, old, fresh, copy, cache, progress);
                }
                try { Directory.Delete(tmp, true); } catch { }
                return target;
            }
            catch
            {
                // back to how it was: the new folder holds only copies, unless the cache was moved into it
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
                if (made && !moved) { try { Directory.Delete(target, true); } catch { } }
                throw;
            }
        }

        // Saves, settings, game folder, mods and shader cache from `old` to `fresh`, by the package's own script, and a
        // check that the saves arrived whole. Throws with a message for the player.
        static void Migrate(Release r, LarpInstall old, LarpInstall fresh, bool copy, long cache, Action<string, double> progress)
        {
            string script = Path.Combine(fresh.Bin, "update-from-old-folder.ps1");
            if (!File.Exists(script)) throw new Exception("esta versão não traz update-from-old-folder.ps1; a troca precisa ser feita à mão");
            progress((copy ? "Copiando" : "Movendo") + " saves, opções e cache de shaders (" + Files.Size(cache) + ")...", -1);
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -From \"" + old.Folder + "\" -Mode " + (copy ? "Copy" : "Move") + " -Yes")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = fresh.Folder,
            };
            var output = new StringBuilder();
            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(90 * 60 * 1000)) { try { p.Kill(); } catch { } throw new Exception("a cópia dos seus arquivos passou de 90 minutos e foi interrompida"); }
                p.WaitForExit();
                foreach (var line in output.ToString().Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0)) Log.Write("larp " + r.Tag + ": " + line);
                if (p.ExitCode != 0) throw new Exception("o script de migração do Larp falhou (código " + p.ExitCode + "; detalhes no log do launcher)");
            }
            var before = SaveManager.Info(old.TitleData);
            var after = SaveManager.Info(fresh.TitleData);
            if (before.Files > 0 && (after.Files != before.Files || after.Bytes != before.Bytes))
                throw new Exception("os saves não chegaram inteiros à pasta nova (" + after.Files + " de " + before.Files + " arquivos); continuo na versão atual");
        }
    }

    sealed partial class MainWindow
    {
        LarpUpdater.Release latestRelease;
        Button updateButton;
        bool updating, updatePending;

        // The question, and on "yes" the update. `asked`: the launcher brought it up itself (a "no" is remembered for
        // this version, and the card keeps the button).
        async void OfferLarpUpdate(bool asked)
        {
            var r = latestRelease;
            var port = larp;
            if (updating || !LarpUpdater.Newer(r, port)) return;
            // The launcher's own question waits for a quiet moment (Poll brings it back): the game closed, no other
            // question up. (A larp.exe also runs for an instant at start-up, for the driver check.)
            if (Busy || session.Active || LarpInstall.AnyRunning())
            {
                if (asked) updatePending = true;
                else Toast("Feche o jogo antes de atualizar o " + port.PortName + ".", true);
                return;
            }
            if (overlay.Visibility == Visibility.Visible) { if (asked) updatePending = true; return; }
            if (!r.Installable)
            {
                if (!asked) { Toast("Este release não traz o zip do Windows com SHA-256: abrindo a página de versões.", true); Files.Open(r.Page.Length > 0 ? r.Page : "https://github.com/" + LarpUpdater.Repo + "/releases"); }
                return;
            }
            bool yes;
            if (r.Vodka)
            {
                string package = "O launcher baixa o ZIP oficial (" + Files.Size(r.Size) + "), confere o SHA-256 e instala em uma pasta própria.";
                yes = !port.Valid ? await Confirm("Instalar o VODKA " + r.Tag + "?", package +
                    "\n\nO perfil é separado do LarpCity. Para importar progresso, abra Saves.", "Instalar") :
                    !asked || await Confirm("Atualizar o VODKA para " + r.Tag + "?", package +
                    "\n\nAntes de atualizar, o launcher faz backup dos saves. Seus saves, configurações e cache são copiados para a nova versão. " +
                    "Para voltar à instalação anterior, use Início > Pastas > VODKA.", "Atualizar agora");
            }
            else yes = !asked || (!larp.Valid ? await Confirm("Instalar o LarpCity " + r.Tag + "?",
                "O launcher vai baixar o pacote oficial (" + Files.Size(r.Size) + "), conferir o SHA-256 e instalar em uma pasta própria.", "Instalar") :
                await Confirm("Atualizar o LarpCity para " + r.Tag + "?",
                "O launcher baixa o pacote oficial (" + Files.Size(r.Size) + ") de github.com/" + LarpUpdater.Repo + ", confere o SHA-256 e instala numa pasta nova, ao lado da atual.\n\n"
                + "Antes, faz um backup dos seus saves. Depois, copia saves, opções e o cache de shaders para a versão nova. A versão " + larp.Version + " continua instalada, para você poder voltar (Início > Pastas > Larp...).\n\n"
                + "A primeira abertura de uma versão nova costuma refazer shaders (de 10 a 30 minutos). O Duck Trainer foi feito para a versão atual: se ele não carregar na nova, volte para a anterior.",
                "Atualizar agora"));
            if (port != larp) return;
            if (!yes)
            {
                if (asked) cfg.Set("update_declined", r.Tag);
                return;
            }
            RunLarpUpdate(r);
        }

        async void RunLarpUpdate(LarpUpdater.Release r)
        {
            if (Busy || r.Vodka != larp.Vodka || session.Active || LarpInstall.AnyRunning())
            { Toast("Feche o jogo e aguarde as operações terminarem.", true); return; }
            updating = true;
            RefreshHomeCards();
            // a panel over the window while it works: nothing else should be started meanwhile
            var status = Ui.Text("Preparando...", 13.5, "Sub", false, true);
            var bar = new ProgressBar { Minimum = 0, Maximum = 1, IsIndeterminate = true, Margin = new Thickness(0, 16, 0, 0) };
            var col = new StackPanel { Width = 460 };
            col.Children.Add(Ui.Title(r.Vodka ? "Preparando VODKA " + r.Tag : "Atualizando o LarpCity para " + r.Tag, 19));
            col.Children.Add(status.M(0, 10, 0, 0));
            col.Children.Add(bar);
            col.Children.Add(Ui.Text("Não feche o launcher. A versão atual só é trocada quando tudo estiver conferido.", 12, "Dim", false, true).M(0, 14, 0, 0));
            var card = Ui.Card(col, 26);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Effect = Ui.Shadow(Colors.Black, 40, 10, 0.6);
            overlay.Children.Clear();
            overlay.Children.Add(card);
            overlay.Visibility = Visibility.Visible;
            pageHost.IsEnabled = false;
            Action<string, double> progress = (text, part) => Dispatcher.BeginInvoke((Action)(() =>
            {
                status.Text = text;
                bar.IsIndeterminate = part < 0;
                if (part >= 0) bar.Value = part;
            }));

            var old = larp;
            bool repair = r.Vodka && old.Valid && old.Version == r.Tag;
            string dir = cfg.BackupDir, folder = null, error = null;
            Log.Write(repair ? "verificação de " + old.Name : "instalação de " + old.PortName + " " + r.Tag + " (" + r.ZipUrl + ")");
            try
            {
                folder = await Task.Run(() =>
                {
                    if (!repair && old.Valid && SaveManager.Current(old).Files > 0)
                    {
                        progress("Fazendo backup dos saves...", -1);
                        SaveManager.Create(old, dir, "Antes da " + r.Tag, "safety");
                    }
                    return LarpUpdater.Install(r, old, progress);
                });
            }
            catch (Exception ex) { error = ex.GetBaseException().Message; }

            overlay.Visibility = Visibility.Collapsed;
            overlay.Children.Clear();
            pageHost.IsEnabled = true;
            updating = false;
            if (error != null)
            {
                Log.Write("instalação de " + old.PortName + " falhou: " + error);
                Toast("Falha ao preparar " + old.PortName + ": " + error, true);
                RefreshEverything();
                return;
            }
            if (old.Valid && !repair) cfg.Set(r.Vodka ? "vodka_previous" : "larp_previous", old.Folder);
            ActivatePort(new LarpInstall(folder, r.Vodka));
            Toast(repair ? "Componentes do " + old.Name + " verificados." :
                r.Vodka ? "VODKA " + r.Tag + (old.Valid ? " atualizado. Perfil copiado e versão anterior preservada." : " instalado. Para importar progresso, abra Saves.") :
                "LarpCity " + r.Tag + " instalado. A primeira abertura refaz shaders: deixe terminar.");
        }
    }
}
