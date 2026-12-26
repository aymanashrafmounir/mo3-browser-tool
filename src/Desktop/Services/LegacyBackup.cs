using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

namespace Switcher
{
    public static class LegacyBackup
    {
        public static string MutexName(string root)
        {
            return @"Local\ChromeProfileManager-" +
                (Path.GetDirectoryName(root) + "\\").ToUpperInvariant().Replace('\\','/');
        }

        static string Hash(string file)
        {
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream));
        }

        static IEnumerable<string> Metadata(string source)
        {
            foreach (var file in new[] {"organization.json","browser.txt","setup.state"})
                if (File.Exists(Path.Combine(source,file))) yield return file;
            foreach (var folder in Directory.GetDirectories(source))
            {
                Guid id;
                if (!Guid.TryParseExact(Path.GetFileName(folder),"N",out id)) continue;
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked profiles cannot be opened.");
                yield return Path.Combine(Path.GetFileName(folder),"name.txt");
            }
        }

        public static string Prepare(string source,string backups)
        {
            source = LegacyRoot.Canonical(source);
            LegacyRoot.Inspect(source);
            using (var instance = new Mutex(false,MutexName(source)))
            {
                try
                {
                    if (!instance.WaitOne(0)) throw new IOException("Close the previous manager and retry.");
                }
                catch (AbandonedMutexException) { instance.ReleaseMutex(); throw new IOException("Previous manager exited unexpectedly. Verify the catalog and retry."); }
                try
                {
                    var prefix = source + "\\";
                    if (ProcessScan.Scan().Keys.Any(k => k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Close the browsers using these profiles first.");
                    var catalog = Path.Combine(source,"organization.json");
                    if (File.Exists(catalog)) Organization.Read(catalog);
                    var files = Metadata(source).OrderBy(n => n,StringComparer.Ordinal).ToList();
                    var bytes = files.Sum(name => new FileInfo(Path.Combine(source,name)).Length);
                    if (new DriveInfo(Path.GetPathRoot(backups)).AvailableFreeSpace < bytes + 16777216)
                        throw new IOException("Free space for the profile metadata backup.");
                    var staging = Path.Combine(backups,"pending-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(staging);
                    var manifest = new List<string> { "v1",source };
                    foreach (string name in files)
                    {
                        var file = Path.Combine(source,name);
                        if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                            throw new IOException("Linked metadata blocked.");
                        var target = Path.Combine(staging,name);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(file,target);
                        var digest = Hash(target);
                        if (digest != Hash(file)) throw new IOException("Metadata changed. Close other managers and retry.");
                        manifest.Add(digest + " " + name);
                    }
                    var record = Path.Combine(staging,"snapshot.v1");
                    File.WriteAllLines(record,manifest);
                    var ready = Path.Combine(backups,Hash(record).Replace("-",""));
                    if (Directory.Exists(ready))
                    {
                        if (Hash(Path.Combine(ready,"snapshot.v1")) != Hash(record) ||
                            files.Any(n => Hash(Path.Combine(ready,n)) != Hash(Path.Combine(staging,n))))
                            throw new IOException("Existing backup does not match. Preserve it and review storage.");
                        foreach (var n in files) File.Delete(Path.Combine(staging,n));
                        File.Delete(record);
                        foreach (var dir in Directory.GetDirectories(staging)) Directory.Delete(dir);
                        Directory.Delete(staging);
                    }
                    else Directory.Move(staging,ready);
                    return ready;
                }
                finally { instance.ReleaseMutex(); }
            }
        }
    }
}
