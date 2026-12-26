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
        public static string Family { get { return Selected == Chromium.Executable ? "Chromium" : "Chrome"; } }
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
            Validate(Selected);
            Major = FileVersionInfo.GetVersionInfo(Selected).FileMajorPart;
            return Selected;
        }

        public static void Validate(string path)
        {
            if (path != Path.GetFullPath(path) || path.StartsWith(@"\\") ||
                !Path.GetFileName(path).Equals("chrome.exe",StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose a local Chrome installation or repair your browser.");
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                reader.BaseStream.Position = 60;
                reader.BaseStream.Position = reader.ReadInt32();
                if (reader.ReadUInt32() != 0x4550 || reader.ReadUInt16() != 0x8664)
                    throw new IOException("Choose a Windows x64 build.");
            }
            if (path == Chromium.Executable || Chromium.IsStaged(path))
            {
                Chromium.VerifyBinary(path);
                return;
            }
            var info = FileVersionInfo.GetVersionInfo(path);
            if (info.ProductName != "Google Chrome" || info.FileMajorPart < 120)
                throw new IOException("Select a recent Google Chrome installation.");
            string shell = Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var start = new ProcessStartInfo(shell) { CreateNoWindow = true, UseShellExecute = false };
            start.EnvironmentVariables["TYMRA_CHECK"] = path;
            start.Arguments = "-NoProfile -NonInteractive -Command \"$s=Get-AuthenticodeSignature -LiteralPath $env:TYMRA_CHECK; " +
                "if($s.Status -eq 'Valid' -and $s.SignerCertificate.Subject.StartsWith('CN=Google LLC, O=Google LLC,')){exit 0}; exit 1\"";
            using (var process = Process.Start(start))
                if (!process.WaitForExit(15000) || process.ExitCode != 0)
                    throw new IOException("Chrome publisher validation failed. Repair Chrome or choose another installation.");
        }
    }
}
