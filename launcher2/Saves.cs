// Duck Launcher 2.0: the game's saves (data\<title>\saves and storage) and their backups, one zip each.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DuckLauncher2
{
    sealed class SaveInfo
    {
        public int Files;
        public long Bytes;
        public DateTime Newest = DateTime.MinValue;
    }

    sealed class SaveBackup
    {
        public string File = "", Name = "", Kind = "manual", Larp = "";
        public DateTime Created, Newest = DateTime.MinValue;
        public int Files;
        public long Bytes;
    }

    static class SaveManager
    {
        // What a backup holds, under data\<title id>.
        static readonly string[] Roots = { "saves", "storage" };

        static IEnumerable<string> FilesOf(string titleData)
        {
            foreach (var root in Roots)
            {
                string dir = Path.Combine(titleData, root);
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) yield return f;
            }
        }
        public static SaveInfo Current(LarpInstall larp) { return Info(larp.TitleData); }
        public static SaveInfo Info(string titleData)
        {
            var info = new SaveInfo();
            try
            {
                foreach (var f in FilesOf(titleData))
                {
                    var fi = new FileInfo(f);
                    info.Files++;
                    info.Bytes += fi.Length;
                    // the save containers say when the game last saved; storage holds caches too
                    if (f.IndexOf(@"\saves\", StringComparison.OrdinalIgnoreCase) >= 0 && fi.LastWriteTime > info.Newest) info.Newest = fi.LastWriteTime;
                }
            }
            catch { }
            return info;
        }

        static string Slug(string name)
        {
            string s = Regex.Replace((name ?? "").Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            return s.Length > 40 ? s.Substring(0, 40).Trim('-') : s;
        }

        public static SaveBackup Create(LarpInstall larp, string backupDir, string name, string kind)
        {
            return CreateFrom(larp.TitleData, backupDir, name, kind, larp.Name);
        }

        // A zip of `titleData`'s saves and storage, read back and compared before it counts.
        public static SaveBackup CreateFrom(string titleData, string backupDir, string name, string kind, string origin)
        {
            var files = FilesOf(titleData).ToList();
            if (files.Count == 0) throw new Exception("Não há save nessa pasta.");
            Directory.CreateDirectory(backupDir);
            var info = Info(titleData);
            var now = DateTime.Now;
            string slug = Slug(name);
            string path = Path.Combine(backupDir, "save-" + now.ToString("yyyyMMdd-HHmmss") + (slug.Length > 0 ? "-" + slug : "") + ".zip");
            string tmp = path + ".tmp";
            try
            {
                var hashes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                using (var fs = new FileStream(tmp, FileMode.Create))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    foreach (var f in files)
                    {
                        string rel = f.Substring(titleData.TrimEnd('\\').Length + 1).Replace('\\', '/');
                        var e = zip.CreateEntry(rel, CompressionLevel.Optimal);
                        e.LastWriteTime = System.IO.File.GetLastWriteTime(f);
                        using (var src = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (var dst = e.Open())
                        using (var sha = SHA256.Create())
                        using (var hashed = new CryptoStream(dst, sha, CryptoStreamMode.Write))
                        {
                            src.CopyTo(hashed);
                            hashed.FlushFinalBlock();
                            hashes.Add(rel, sha.Hash);
                        }
                    }
                    var meta = zip.CreateEntry("backup.txt");
                    using (var w = new StreamWriter(meta.Open(), new UTF8Encoding(false)))
                    {
                        w.Write("name=" + (name ?? "").Trim() + "\r\nkind=" + kind + "\r\nlarp=" + origin + "\r\ncreated=" + now.ToString("s")
                              + "\r\nnewest=" + info.Newest.ToString("s") + "\r\nfiles=" + files.Count + "\r\n");
                    }
                }
                using (var zip = ZipFile.OpenRead(tmp))
                {
                    foreach (var kv in hashes)
                    {
                        var e = zip.GetEntry(kv.Key);
                        if (e == null) throw new Exception("Arquivo ausente no backup: " + kv.Key);
                        using (var sha = SHA256.Create())
                        using (var input = e.Open())
                            if (!sha.ComputeHash(input).SequenceEqual(kv.Value)) throw new Exception("O backup não conferiu (" + kv.Key + ").");
                    }
                }
                System.IO.File.Move(tmp, path);
            }
            finally { try { if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp); } catch { } }
            return Read(path);
        }

        static SaveBackup Read(string path)
        {
            var fi = new FileInfo(path);
            var b = new SaveBackup { File = path, Created = fi.LastWriteTime, Bytes = fi.Length };
            var m = Regex.Match(fi.Name, @"^save-(\d{8})-(\d{6})(?:-(.*))?\.zip$", RegexOptions.IgnoreCase);
            DateTime t;
            if (m.Success && DateTime.TryParseExact(m.Groups[1].Value + m.Groups[2].Value, "yyyyMMddHHmmss", null, System.Globalization.DateTimeStyles.None, out t)) b.Created = t;
            b.Name = m.Success ? m.Groups[3].Value.Replace('-', ' ') : Path.GetFileNameWithoutExtension(fi.Name);
            using (var zip = ZipFile.OpenRead(path))
            {
                foreach (var e in zip.Entries)
                {
                    if (e.FullName == "backup.txt")
                    {
                        using (var r = new StreamReader(e.Open(), Encoding.UTF8))
                        {
                            for (string line = r.ReadLine(); line != null; line = r.ReadLine())
                            {
                                int eq = line.IndexOf('=');
                                if (eq <= 0) continue;
                                string k = line.Substring(0, eq), v = line.Substring(eq + 1).Trim();
                                if (k == "name" && v.Length > 0) b.Name = v;
                                else if (k == "kind") b.Kind = v;
                                else if (k == "larp") b.Larp = v;
                                else if (k == "newest" && DateTime.TryParse(v, out t)) b.Newest = t;
                            }
                        }
                    }
                    else if (!e.FullName.EndsWith("/")) b.Files++;
                }
            }
            if (b.Name.Length == 0) b.Name = b.Kind == "auto" ? "Automático" : "Backup";
            return b;
        }

        public static List<SaveBackup> List(string backupDir)
        {
            var list = new List<SaveBackup>();
            if (!Directory.Exists(backupDir)) return list;
            foreach (var f in Directory.GetFiles(backupDir, "*.zip"))
            {
                try { var b = Read(f); if (b.Files > 0) list.Add(b); }
                catch (Exception ex) { Log.Write("backup ilegível " + Path.GetFileName(f) + ": " + ex.Message); }
            }
            return list.OrderByDescending(b => b.Created).ToList();
        }

        // Puts a backup's saves in place of the folder's. The caller has closed the game and kept the current save.
        public static void Restore(LarpInstall larp, SaveBackup backup)
        {
            string data = larp.TitleData;
            Directory.CreateDirectory(data);
            string stage = Path.Combine(data, ".restaurando-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string aside = Path.Combine(data, ".anterior-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            bool committed = false;
            try
            {
                int n = 0;
                string stageFull = Path.GetFullPath(stage) + "\\";
                using (var zip = ZipFile.OpenRead(backup.File))
                {
                    foreach (var e in zip.Entries)
                    {
                        string rel = e.FullName.Replace('/', '\\');
                        if (rel.EndsWith("\\") || !Roots.Any(r => rel.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase))) continue;
                        string to = Path.GetFullPath(Path.Combine(stage, rel));
                        if (!to.StartsWith(stageFull, StringComparison.OrdinalIgnoreCase) || rel.Split('\\').Contains("..") || rel.Contains(":"))
                            throw new Exception("Backup com caminho inválido: " + e.FullName);
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        e.ExtractToFile(to, false);
                        n++;
                    }
                }
                if (n == 0 || !Directory.Exists(Path.Combine(stage, "saves"))) throw new Exception("Esse backup não tem a pasta saves.");
                Directory.CreateDirectory(aside);
                var placed = new List<string>();
                try
                {
                    foreach (var root in Roots)
                    {
                        string cur = Path.Combine(data, root);
                        if (Directory.Exists(cur)) Directory.Move(cur, Path.Combine(aside, root));
                    }
                    foreach (var root in Roots)
                    {
                        string from = Path.Combine(stage, root);
                        if (!Directory.Exists(from)) continue;
                        Directory.Move(from, Path.Combine(data, root));
                        placed.Add(root);
                    }
                    committed = true;
                }
                catch
                {
                    // back to what was there
                    foreach (var root in Roots)
                    {
                        string cur = Path.Combine(data, root), old = Path.Combine(aside, root);
                        try { if (placed.Contains(root)) Directory.Move(cur, Path.Combine(stage, root)); } catch { }
                        try { if (Directory.Exists(old)) Directory.Move(old, cur); } catch { }
                    }
                    // Delete only an empty rollback folder. Keep any old files if Windows locked a move.
                    try { Directory.Delete(aside); } catch { }
                    throw;
                }
            }
            finally
            {
                try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch { }
                try { if (committed && Directory.Exists(aside)) Directory.Delete(aside, true); } catch { }
            }
        }

        // The data\<title> folder of what the player picked: a Larp folder, its data folder, or a folder with saves in it.
        public static string FindTitleData(string picked)
        {
            foreach (var candidate in new[] { picked, Path.Combine(picked, Paths.TitleId), Path.Combine(picked, @"data\" + Paths.TitleId) })
                if (Directory.Exists(Path.Combine(candidate, "saves"))) return candidate;
            return null;
        }

        public static void Delete(SaveBackup b)
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(b.File, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }

        // Keeps the newest `keep` automatic backups; manual ones are never removed.
        public static void Prune(string backupDir, int keep)
        {
            foreach (var b in List(backupDir).Where(b => b.Kind == "auto").Skip(keep))
            {
                try { System.IO.File.Delete(b.File); } catch { }
            }
        }
    }
}
