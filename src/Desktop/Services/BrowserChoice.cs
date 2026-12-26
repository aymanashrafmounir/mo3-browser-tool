using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Switcher
{
    public static class BrowserChoice
    {
        static string FileName { get { return Path.Combine(Profile.Root,"browser.txt"); } }
        public static bool First { get { return !File.Exists(FileName); } }
        public static string Selected { get; private set; }
        public static bool Ready { get { return !string.IsNullOrEmpty(Selected); } }
        public static string Family { get { return Ready ? BrowserAdapter.FromPath(Selected).Family : "Not set"; } }
        public static int Major { get; private set; }

        public static IEnumerable<string> Discover()
        {
            var paths = new List<string>();
            foreach (string hive in new[] {"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})
            {
                var path = Registry.GetValue(hive + @"\Software\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe","",null) as string;
                if (path != null) paths.Add(path.Trim('"'));
            }
            foreach (string key in new[] {"ProgramFiles","ProgramFiles(x86)","LOCALAPPDATA"})
                foreach (string channel in new[] {"Chrome","Chrome Beta","Chrome Dev","Chrome SxS"})
                    paths.Add(Path.Combine(Environment.GetEnvironmentVariable(key),"Google",channel,"Application","chrome.exe"));
            paths.Add(Chromium.Executable);
            return Unique(paths.Concat(BrowserAdapter.All.SelectMany(a => a.Candidates())));
        }

        public static IEnumerable<string> Unique(IEnumerable<string> paths)
        {
            return paths.Where(File.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        public static void Restore()
        {
            Selected = null;
            if (First) return;
            string path = File.ReadAllText(FileName);
            if (path.Length > 0) Set(path,false);
        }

        public static void Set(string path,bool persist)
        {
            if (!string.IsNullOrEmpty(path))
            {
                Validate(path);
                Major = FileVersionInfo.GetVersionInfo(path).FileMajorPart;
            }
            if (persist) Storage.Write(FileName,path ?? "");
            Selected = path;
        }

        public static string Require()
        {
            if (!Ready) throw new IOException("Choose a browser in Browser settings.");
            try { Validate(Selected); }
            catch { Selected = null; throw; }
            Major = FileVersionInfo.GetVersionInfo(Selected).FileMajorPart;
            return Selected;
        }

        public static void Validate(string path)
        {
            if (path != Path.GetFullPath(path) || path.StartsWith(@"\\") ||
                !File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose a local browser installation or repair your browser.");
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                reader.BaseStream.Position = 60;
                reader.BaseStream.Position = reader.ReadInt32();
                if (reader.ReadUInt32() != 0x4550 || reader.ReadUInt16() != 0x8664)
                    throw new IOException("Choose a Windows x64 build.");
            }
            var adapter=BrowserAdapter.FromPath(path);
            adapter.ValidatePolicy();
            if (path == Chromium.Executable || Chromium.IsStaged(path))
            {
                Chromium.VerifyBinary(path);
                return;
            }
            var info = FileVersionInfo.GetVersionInfo(path);
            if (info.ProductName != adapter.Product || info.FileMajorPart < 120)
                throw new IOException("Select a recent signed build of "+adapter.Family+".");
            ChromePublisher.Verify(path,adapter.Publisher);
        }
    }
}
