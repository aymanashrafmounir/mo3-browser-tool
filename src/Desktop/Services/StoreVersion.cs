using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Switcher
{
    internal static class StoreVersion
    {
        public const int Current = 2;

        public static void Prepare(string catalog)
        {
            string backup = catalog + ".before-v2";
            if (!File.Exists(catalog)) return;
            if (ProcessScan.Scan().Keys.Any(k => k.StartsWith(Profile.Root + "\\",StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Close managed browsers before upgrading this catalog.");
            if (!File.Exists(backup))
            {
                string temp = backup + "." + Guid.NewGuid().ToString("N");
                File.Copy(catalog,temp);
                File.Move(temp,backup);
            }
            SafeTree.Check(backup);
            using (var hash = SHA256.Create())
            using (var original = File.OpenRead(catalog))
            using (var saved = File.OpenRead(backup))
                if (!hash.ComputeHash(original).SequenceEqual(hash.ComputeHash(saved)))
                    throw new IOException("Metadata backup differs. Review the previous migration before continuing.");
        }
    }

    internal static class SafeTree
    {
        internal static void Check(string path)
        {
            for (string p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked storage is not supported.");
        }

        internal static string Child(string parent,string name)
        {
            if (String.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith(".") ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|AUX|PRN|NUL|COM[1-9]|LPT[1-9])(\.|$)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new InvalidDataException("Invalid storage entry.");
            return Path.Combine(parent,name);
        }

        internal static string Id(string id)
        {
            Guid parsed;
            if (!Guid.TryParseExact(id,"N",out parsed)) throw new InvalidDataException("Invalid profile identifier.");
            return parsed.ToString("N");
        }

        internal static void Inspect(string dir)
        {
            Check(dir);
            foreach (var info in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked files cannot be managed.");
                if (info is DirectoryInfo) Inspect(info.FullName);
            }
        }

        internal static void Remove(string dir)
        {
            Inspect(dir);
            Erase(dir);
        }

        static void Erase(string dir)
        {
            Check(dir);
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                Check(file);
                File.Delete(file);
            }
            foreach (var child in Directory.EnumerateDirectories(dir)) Erase(child);
            Directory.Delete(dir);
        }
    }
}
