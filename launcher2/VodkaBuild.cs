// Identify portable VODKA installations offline by content, not the name of their folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DuckLauncher2
{
    sealed class VodkaBuild
    {
        public readonly string Tag, Shaders;
        VodkaBuild(string tag, string shaders) { Tag = tag; Shaders = shaders; }

        // Official packages that can already be installed without a Duck Launcher receipt.
        const string Promoted = "CD4A1E842D7CF235DE447848E08DC4F69C4099274F797A1EB639D1F66526F94C";
        static readonly Dictionary<string, VodkaBuild> Known = new Dictionary<string, VodkaBuild> {
            { "BEEED5C182CEB16B501BD7661A7FD0D35A83AB5BC13F46F888CE18E9DFB32D6F", new VodkaBuild("v0.7.1", "F5A9A8F9EDC25439764D79E00F51C8EDFCBA3F0551EABD72E43FFC4DAF6DBE2F") },
            { "67E17F06BF85B15328FCFB97B35B876DB046D1CAAD3280DAC6B161842B96CCC4", new VodkaBuild("v0.7.2", Promoted) },
            { "B5D150E3F97633A6B64A05BA97E9824BAB82CC91BC17BD7743F9A9AC42DFCDCB", new VodkaBuild("v0.7.3", Promoted) },
            { "306825C6F8C9197D6AD7A2BBA7AFA89EFE2220D10FEDA395C043F3854685179C", new VodkaBuild("v0.7.4", Promoted) },
            { "515E2AF1BBC04FD883DA3E09D1CADDBEEA08D98D00512F2847443D778A55262D", new VodkaBuild("v0.7.5", Promoted) }
        };

        public static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
        }

        static string Receipt(string hash) { return Path.Combine(Paths.Ports, ".vodka-releases", hash + ".txt"); }

        public static VodkaBuild Identify(string hash)
        {
            VodkaBuild build;
            if (Known.TryGetValue(hash, out build)) return build;
            string path = Receipt(hash);
            if (!File.Exists(path)) return null;
            string[] lines = File.ReadAllLines(path);
            return lines.Length == 2 && LarpInstall.StableTag(lines[0]) && lines[1].Length == 64 ? new VodkaBuild(lines[0], lines[1]) : null;
        }

        // Only a fully verified ZIP can register a new build. Never trust a receipt supplied inside a ZIP.
        public static void Register(string exeHash, string tag, string shaders)
        {
            var build = Identify(exeHash);
            if (build != null)
            {
                if (build.Tag != tag || build.Shaders != shaders) throw new IOException("O pacote não corresponde ao VODKA " + tag + ".");
                return;
            }
            if (!LarpInstall.StableTag(tag) || Known.Values.Any(b => b.Tag == tag)) throw new IOException("Versão do VODKA inválida ou alterada.");
            string path = Receipt(exeHash);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Files.WriteAtomic(path, Encoding.UTF8.GetBytes(tag + "\n" + shaders));
        }

        public static string InstalledVersion(LarpInstall port)
        {
            var build = Identify(Hash(port.Exe));
            return build == null ? "" : build.Tag;
        }

        public static string Detect()
        {
            try
            {
                if (Directory.Exists(Paths.Ports))
                {
                    var newest = Directory.EnumerateDirectories(Paths.Ports, "vodka-v*")
                        .Select(d => new LarpInstall(d, true)).Where(p => p.Valid && p.Version.Length > 0)
                        .OrderByDescending(p => LarpInstall.VersionOf(p.Version)).FirstOrDefault();
                    if (newest != null) return newest.Folder;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Path.Combine(Paths.Ports, "vodka");
        }
    }
}
