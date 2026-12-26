using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Security.Cryptography;
using System.Text;

namespace Switcher
{
    internal static class Replacement
    {
        static readonly string[] Files = { "LICENSE", "Notices.md", "Lucide-LICENSE.txt", "Tymra.exe" };
        static readonly string[] Installed = Files.Concat(new[] { "Uninstall.exe", "Tymra.install" }).ToArray();

        internal static void Extract(Stream package, string stage)
        {
            using (var zip = new ZipArchive(package, ZipArchiveMode.Read, true))
            {
                var expected = Files.Concat(new[] { "portable.flag" }).ToArray();
                if (zip.Entries.Count != expected.Length) throw new InvalidDataException();
                foreach (var name in expected)
                {
                    var entry = zip.Entries.Single(e => e.FullName == name);
                    if (entry.Length > 67108864) throw new InvalidDataException();
                    if (name == "portable.flag") continue;
                    using (var source = entry.Open())
                    using (var target = File.Open(Path.Combine(stage, name), FileMode.CreateNew))
                    {
                        byte[] bytes = new byte[65536];
                        int count;
                        while ((count = source.Read(bytes, 0, bytes.Length)) > 0)
                        {
                            if (target.Length + count > entry.Length) throw new InvalidDataException();
                            target.Write(bytes, 0, count);
                        }
                        if (target.Length != entry.Length) throw new InvalidDataException();
                    }
                }
            }
        }

        static void Put(string from, string to)
        {
            string next = to + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(from, next);
                if (File.Exists(to)) File.Replace(next, to, null);
                else File.Move(next, to);
            }
            finally { File.Delete(next); }
        }

        static byte[] Entropy(string root) { return Encoding.UTF8.GetBytes(root.ToUpperInvariant()); }

        static string Hash(string path)
        {
            using (var file = File.OpenRead(path)) return UpdateRelease.Digest(file);
        }

        static void Restore(string root, string backup, string[] files)
        {
            string journal = Path.Combine(backup, "pending");
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(journal), Entropy(root), DataProtectionScope.CurrentUser);
            var hashes = Encoding.ASCII.GetString(bytes).Split('|');
            if (hashes.Length != files.Length) throw new InvalidDataException();
            for (int i = 0; i < files.Length; i++)
            {
                string saved = Path.Combine(backup, files[i]);
                string path = Path.Combine(root, files[i]);
                if (hashes[i] == "-") File.Delete(path);
                else
                {
                    if (Hash(saved) != hashes[i]) throw new InvalidDataException();
                    if (!File.Exists(path) || Hash(path) != hashes[i]) Put(saved, path);
                }
            }
            if (files == Installed && Installation.Valid(root))
                Installation.Register(root, Version.Parse(AssemblyName.GetAssemblyName(Path.Combine(root,"Tymra.exe")).Version.ToString(3)));
            File.Delete(journal);
        }

        internal static void Apply(string root, string stage, Version expected, bool portable)
        {
            Directory.CreateDirectory(root);
            var files = portable ? Files : Installed;
            if (File.Exists(Path.Combine(root, "portable.flag")) != portable) throw new InvalidDataException();
            using (var gate = new Mutex(false, @"Local\Tymra.Replace." + UpdateRelease.Digest(new MemoryStream(Entropy(root)))))
            {
                try { if (!gate.WaitOne(0)) throw new IOException("An update is already running."); }
                catch (AbandonedMutexException) { }
                try
                {
                    string backup = Path.Combine(root, ".tymra-rollback");
                    string journal = Path.Combine(backup, "pending");
                    if (Directory.Exists(backup) && (File.GetAttributes(backup) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Linked backup directories are not supported.");
                    if (File.Exists(journal))
                    {
                        Restore(root, backup, files);
                        foreach (var name in files) File.Delete(Path.Combine(backup, name));
                    }
                    if (Directory.Exists(backup) && Directory.EnumerateFileSystemEntries(backup).Any())
                        throw new IOException("Preserve and move the previous rollback folder before retrying.");
                    UpdateFeed.Space(root, files.Sum(n => new FileInfo(Path.Combine(stage,n)).Length) * 2 + 16777216);
                    Directory.CreateDirectory(backup);
                    try
                    {
                        var hashes = files.Select(name =>
                        {
                            var path = Path.Combine(root, name);
                            if (!File.Exists(path)) return "-";
                            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException();
                            var copy = Path.Combine(backup, name);
                            File.Copy(path, copy);
                            return Hash(copy);
                        }).ToArray();
                        File.WriteAllBytes(journal, ProtectedData.Protect(Encoding.ASCII.GetBytes(String.Join("|", hashes)),
                            Entropy(root), DataProtectionScope.CurrentUser));
                        try
                        {
                            foreach (var name in files) Put(Path.Combine(stage,name), Path.Combine(root,name));
                            var exe = Path.Combine(root, "Tymra.exe");
                            if (AssemblyName.GetAssemblyName(exe).Version.ToString(3) != expected.ToString() ||
                                Hash(exe) != Hash(Path.Combine(stage,"Tymra.exe"))) throw new InvalidDataException();
                            if (!portable) Installation.Register(root, expected);
                            File.Delete(journal);
                        }
                        catch
                        {
                            Restore(root, backup, files);
                            throw;
                        }
                    }
                    finally
                    {
                        if (!File.Exists(journal))
                        {
                            foreach (var name in files) File.Delete(Path.Combine(backup, name));
                            Directory.Delete(backup);
                        }
                    }
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}
