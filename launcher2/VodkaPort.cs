// Portable Windows releases only. Keep the runtime installer pinned separately from the port.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DuckLauncher2
{
    static class VodkaPort
    {
        public const string Repo = "skuza-oss/vodka";
        public const string Releases = "https://github.com/" + Repo + "/releases";
        public const string ZipName = "vodka-win64.zip";
        // Other output sizes start the built-in VI-Ultrawide mod even with LARP_NO_MODS=1.
        public static readonly string[] NativeSizes = { "3840x2160", "2560x1440", "1920x1080", "1664x936", "1280x720" };
        const string Components = "D3D12,SDL3,DLSS,Streamline,FSR,XeSS,DLSSRR";
        // v0.7.5 added optional DLSSLATEWARP. Pin the reviewed script for each generation.
        static string ScriptHash(string tag)
        {
            return LarpInstall.VersionOf(tag) >= new Version(0, 7, 5)
                ? "BA11AD8E0DF025809F53A8430F3A46BA0D16D83BB72892432857B888B22389D2"
                : "E66CE7A7B1CB8355D909D739F9B1F049CA7A0E3A6C9EAFD31247703C2AF6647B";
        }
        static readonly string[] RuntimeFiles = {
            "SDL3.dll", @"D3D12\D3D12Core.dll", @"dlss\nvngx_dlss.dll", @"dlss\nvngx_dlssd.dll",
            @"streamline\sl.interposer.dll", @"streamline\sl.common.dll", @"streamline\sl.reflex.dll", @"streamline\sl.pcl.dll",
            @"streamline\sl.dlss_g.dll", @"streamline\nvngx_dlssg.dll", @"fsr\amd_fidelityfx_loader_dx12.dll",
            @"fsr\amd_fidelityfx_upscaler_dx12.dll", @"fsr\amd_fidelityfx_framegeneration_dx12.dll",
            @"xess\libxess.dll", @"xess\libxess_fg.dll", @"xess\libxell.dll"
        };

        static void CheckHash(string file, string expected)
        {
            if (VodkaBuild.Hash(file) != expected)
                throw new IOException(Path.GetFileName(file) + " não corresponde ao componente verificado do VODKA.");
        }

        static void RequireLocal(FileSystemInfo item)
        {
            if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("O perfil do VODKA contém um link para outro local: " + item.FullName);
        }

        static IEnumerable<string> ShaderFiles(DirectoryInfo dir)
        {
            RequireLocal(dir);
            foreach (var file in dir.EnumerateFiles()) { RequireLocal(file); yield return file.FullName; }
            foreach (var sub in dir.EnumerateDirectories())
                foreach (var file in ShaderFiles(sub)) yield return file;
        }

        // Include every sidecar, not just .dxil: 0.7.2 added binding tables that 0.7.1 didn't have.
        static string ShaderHash(LarpInstall port)
        {
            var root = new DirectoryInfo(Path.Combine(port.Bin, "shader-replace"));
            if (!root.Exists) throw new IOException("Faltam os shaders do pacote oficial do VODKA.");
            var files = ShaderFiles(root).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            if (!files.Any(f => f.EndsWith(".dxil", StringComparison.OrdinalIgnoreCase))) throw new IOException("Pacote de shaders vazio.");
            var entries = files.Select(f => f.Substring(root.FullName.Length + 1).Replace('\\', '/') + ":" + VodkaBuild.Hash(f));
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", entries)))).Replace("-", "");
        }

        public static void CheckPackage(LarpInstall port)
        {
            if (!port.Vodka || !port.Valid)
                throw new IOException("Escolha uma pasta exclusiva do VODKA com vodka.exe e dados locais.");
            // VISE's XInput proxy starts independently of the native mod switch.
            foreach (var file in Directory.EnumerateFiles(port.Bin))
            {
                string name = Path.GetFileName(file);
                if (name.Equals("SDL3.dll", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Retire " + name + " da raiz do VODKA. Use a aba Mods para escolher os complementos.");
            }
            var build = VodkaBuild.Identify(VodkaBuild.Hash(port.Exe));
            if (build == null) throw new IOException("vodka.exe não reconhecido. Use o pacote oficial instalado pelo Duck Launcher.");
            if (ShaderHash(port) != build.Shaders)
                throw new IOException("Os shaders não correspondem ao VODKA " + build.Tag + ". Confira a pasta shader-replace do ZIP completo.");
        }

        static string MissingRuntime(LarpInstall port)
        {
            return RuntimeFiles.FirstOrDefault(file => !File.Exists(Path.Combine(port.Bin, file)));
        }

        // The official portable ZIP ships the runtime downloader, not the runtime DLLs.
        public static bool NeedsSetup(LarpInstall port)
        {
            return port.Vodka && port.Valid && port.Version.Length > 0 && MissingRuntime(port) != null;
        }

        public static void CheckReady(LarpInstall port)
        {
            CheckPackage(port);
            string size = new IniDoc(port.SettingsIni).Get("resolution");
            if (!string.IsNullOrEmpty(size) && size != "default" && !NativeSizes.Contains(size))
                throw new IOException("Essa resolução exige o mod Ultrawide. Selecione uma resolução nativa em Gráficos.");
            string missing = MissingRuntime(port);
            if (missing != null) throw new IOException("Falta " + missing + ". Clique em Preparar no Início.");
            CheckHash(Path.Combine(port.Bin, "SDL3.dll"), "66844F10251CC1C10619ED5D8E4E3224F564900EE6D69BA87D63DE782ADDAE40");
        }

        static void CopyIfPresent(string from, string to, string relative)
        {
            var file = new FileInfo(Path.Combine(from, relative));
            string dest = Path.Combine(to, relative);
            if (!file.Exists || File.Exists(dest)) return;
            RequireLocal(file.Directory);
            RequireLocal(file);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            file.CopyTo(dest);
        }

        static long TreeSize(DirectoryInfo dir)
        {
            if (!dir.Exists) return 0;
            RequireLocal(dir);
            long size = 0;
            foreach (var item in dir.EnumerateFileSystemInfos())
            {
                RequireLocal(item);
                size += item is DirectoryInfo ? TreeSize((DirectoryInfo)item) : ((FileInfo)item).Length;
            }
            return size;
        }

        static void CopyTree(DirectoryInfo from, string to, bool verify, Action<long> copied)
        {
            if (!from.Exists) return;
            RequireLocal(from);
            Directory.CreateDirectory(to);
            foreach (var item in from.EnumerateFileSystemInfos())
            {
                RequireLocal(item);
                string dest = Path.Combine(to, item.Name);
                if (item is DirectoryInfo) CopyTree((DirectoryInfo)item, dest, verify, copied);
                else
                {
                    File.Copy(item.FullName, dest);
                    if (verify) CheckHash(dest, VodkaBuild.Hash(item.FullName));
                    if (copied != null) copied(((FileInfo)item).Length);
                }
            }
        }

        // Only called in an empty staging folder after the full archive matched GitHub's size and SHA-256.
        public static void PrepareUpdate(LarpUpdater.Release release, LarpInstall old, LarpInstall fresh, Action<string, double> progress)
        {
            if (!fresh.Valid || !fresh.Vodka) throw new IOException("O ZIP não contém uma instalação portátil do VODKA.");
            CheckHash(Path.Combine(fresh.Bin, @"scripts\get-runtimes.ps1"), ScriptHash(release.Tag));
            VodkaBuild.Register(VodkaBuild.Hash(fresh.Exe), release.Tag, ShaderHash(fresh));

            if (old != null)
            {
                if (!old.Vodka || !old.Valid) throw new IOException("A pasta anterior do VODKA não está disponível.");
                progress("Reaproveitando componentes do VODKA…", -1);
                // Provision rechecks publisher hashes and signatures. Never carry arbitrary plugins or root DLLs over.
                foreach (var file in RuntimeFiles.Concat(new[] { "sdl3-license.txt", @"D3D12\LICENSE.txt", @"D3D12\LICENSE-CODE.txt",
                    @"dlss\LICENSE.txt", @"xess\LICENSE.txt", @"fsr\LICENSE.md", @"streamline\license.txt",
                    @"streamline\3rd-party-licenses.md", @"streamline\nvngx_dlss.license.txt", @"streamline\reflex.license.txt" }))
                    CopyIfPresent(old.Bin, fresh.Bin, file);
            }
            Provision(fresh, progress);
            if (old == null) return;
            progress("Conferindo espaço para o perfil e o cache…", -1);
            var data = new DirectoryInfo(old.Data);
            var cache = new DirectoryInfo(old.Cache);
            long total = TreeSize(cache);
            long required = total + TreeSize(data);
            if (new DriveInfo(cache.Root.FullName).AvailableFreeSpace < required + (256L << 20))
                throw new IOException("Espaço insuficiente para copiar o perfil e o cache (" + Files.Size(required) + ").");
            var before = SaveManager.Current(old);
            progress("Copiando e conferindo saves e configurações…", -1);
            CopyTree(data, fresh.Data, true, null);
            var after = SaveManager.Current(fresh);
            if (before.Files != after.Files || before.Bytes != after.Bytes)
                throw new IOException("A cópia dos saves do VODKA ficou incompleta.");
            TrainerFiles.CheckFolders(old);
            foreach (var file in new[] { "duck_trainer.cfg", "trainer_vehicle_catalog.txt", "trainer_vehicle_presets.txt" })
                CopyIfPresent(old.TrainerDir, fresh.TrainerDir, file);
            progress("Copiando o cache de shaders e pipelines…", 0);
            var clock = Stopwatch.StartNew();
            long done = 0;
            CopyTree(cache, fresh.Cache, false, bytes => {
                done += bytes;
                if (clock.ElapsedMilliseconds < 500) return;
                progress("Copiando cache  ·  " + Files.Size(done) + " de " + Files.Size(total), total > 0 ? (double)done / total : -1);
                clock.Restart();
            });
            if (done != total || !old.Valid) throw new IOException("A pasta anterior mudou durante a cópia. Tente novamente.");
            CheckReady(fresh);
        }

        // The pinned script checks each publisher's hashes and signatures. Its default list also
        // includes a third-party unlocker, so always pass the explicit runtime-only list.
        public static void Provision(LarpInstall port, Action<string, double> progress)
        {
            CheckPackage(port);
            string script = Path.Combine(port.Bin, @"scripts\get-runtimes.ps1");
            CheckHash(script, ScriptHash(port.Version));
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" -Components " + Components)
            {
                WorkingDirectory = port.Bin, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            progress("Baixando e verificando os componentes gráficos e de controle…", -1);
            using (var p = Process.Start(psi))
            {
                var output = p.StandardOutput.ReadToEndAsync();
                var errors = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(20 * 60 * 1000))
                {
                    try { p.Kill(); } catch { }
                    throw new IOException("Tempo esgotado ao baixar os componentes do VODKA.");
                }
                if (p.ExitCode != 0)
                {
                    Log.Write("VODKA: " + output.Result + "\n" + errors.Result);
                    throw new IOException("Não foi possível validar os componentes do VODKA. Veja o Registro e tente novamente.");
                }
            }
            CheckReady(port);
            Directory.CreateDirectory(port.TitleData);
            Directory.CreateDirectory(port.Cache);
            Directory.CreateDirectory(port.Logs);
        }
    }
}
