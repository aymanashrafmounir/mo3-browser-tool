using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Net.Http;

namespace Switcher
{
    public static class ManagedFiles
    {
        const string Tree = "1C6EF0C4CD35238BDFE76F4BC927DE8CA7FAE24DE252947E1A93A67A7769B4FA";

        static IEnumerable<string> Files(string folder)
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked installation blocked.");
            foreach (var path in Directory.GetFiles(folder))
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked browser file blocked.");
                yield return path;
            }
            foreach (var dir in Directory.GetDirectories(folder))
                foreach (var file in Files(dir)) yield return file;
        }

        public static void Verify(string root)
        {
            using (var hash = SHA256.Create())
            using (var manifest = new MemoryStream())
            {
                var names = Files(root).Select(f => f.Substring(root.Length+1).Replace('\\','/'));
                foreach (var name in names.OrderBy(n => n,StringComparer.Ordinal))
                {
                    var key = Encoding.UTF8.GetBytes(name + "\0");
                    manifest.Write(key,0,key.Length);
                    using (var stream = File.OpenRead(Path.Combine(root,name)))
                    {
                        byte[] digest = hash.ComputeHash(stream);
                        manifest.Write(digest,0,digest.Length);
                    }
                }
                if (BitConverter.ToString(hash.ComputeHash(manifest.ToArray())).Replace("-","") != Tree)
                    throw new IOException("Unexpected Chromium files. Repair before use.");
            }
        }

        public static async Task<string> CheckUpdate()
        {
            using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
            {
                string result = await client.GetStringAsync(
                    "https://storage.googleapis.com/chromium-browser-snapshots/Win_x64/LAST_CHANGE");
                int revision;
                if (!int.TryParse(result,out revision)) throw new IOException("Invalid release response.");
                return revision > 1782511 ?
                    "A newer upstream snapshot exists. A new Tymra integrity pin is required before installation." :
                    "No newer Windows snapshot was reported.";
            }
        }
    }
}
