using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Switcher
{
    public static class Chromium
    {
        public const string Source = "https://storage.googleapis.com/chromium-browser-snapshots/Win_x64/1782511/chrome-win.zip";
        const string Digest = "CC71EC8AD31143BACFE455D79C7FF79989BB3B4B3E815CEAA7EC7B7B6F46FF57";
        static string Base { get { return Path.Combine(Storage.Home,"Browsers"); } }
        static string Destination { get { return Path.Combine(Base,"1782511"); } }
        public static string Executable { get { return Path.Combine(Destination,"chrome.exe"); } }
        static string stage;
        public static bool IsStaged(string path) { return stage != null && path == stage; }

        static void Check(string file,string expected)
        {
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(file))
                if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-","") != expected)
                    throw new InvalidDataException("Chromium integrity check failed. Download again.");
        }

        public static void VerifyBinary(string path)
        {
            Check(path,"9D5BB3571FF8011DF92839E7B961F79F74373726122BDF2AF656EDD472E6503C");
            ManagedFiles.Verify(Path.GetDirectoryName(path));
        }

        static void AllowSandboxRead(string build)
        {
            // Only public Chromium binaries. Never grant access to profiles or cache.
            var acl = Directory.GetAccessControl(build);
            foreach (var sid in new[] { "S-1-15-2-1", "S-1-15-2-2" })
                acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid),
                    FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,AccessControlType.Allow));
            Directory.SetAccessControl(build,acl);
        }

        static void Extract(string archive,string folder,CancellationToken token)
        {
            Check(archive,Digest);
            using (var stream = File.OpenRead(archive))
            using (var zip = new ZipArchive(stream,ZipArchiveMode.Read))
            {
                long total = 0;
                foreach (var entry in zip.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    string file = Path.GetFullPath(Path.Combine(folder,entry.FullName));
                    if (!file.StartsWith(Path.Combine(folder,"chrome-win") + "\\",StringComparison.OrdinalIgnoreCase)
                        || entry.FullName.Contains(":") || (total += entry.Length) > 1300000000)
                        throw new InvalidDataException("Invalid Chromium archive.");
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    if (entry.Name.Length == 0) continue;
                    using (var output = new FileStream(file,FileMode.CreateNew))
                    using (var input = entry.Open()) input.CopyTo(output);
                }
            }
        }

        public static void Smoke(string path,CancellationToken token)
        {
            BrowserChoice.Validate(path);
            string root = Path.Combine(Storage.Home,"Tests",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            if (BrowserAdapter.FromPath(path).Family=="Firefox")
                File.WriteAllText(Path.Combine(root,"user.js"),"user_pref(\"browser.shell.checkDefaultBrowser\",false);\n"+
                    "user_pref(\"browser.aboutwelcome.enabled\",false);\nuser_pref(\"browser.tabs.warnOnClose\",false);");
            using (var probe = new Probe("setup"))
            {
                string args = BrowserAdapter.FromPath(path).Test(root,probe.Url);
                using (var process = BrowserAdapter.StartTest(path,args,root))
                {
                    for (int i = 0; i < 150 && !process.HasExited && process.MainWindowHandle == IntPtr.Zero; i++)
                    {
                        Thread.Sleep(100);
                        process.Refresh();
                    }
                    for (int i = 0; i < 200 && !process.HasExited && !probe.Result.IsCompleted && !token.IsCancellationRequested; i++)
                        Thread.Sleep(100);
                    process.Refresh();
                    if (process.HasExited || process.MainWindowHandle == IntPtr.Zero || !process.CloseMainWindow() ||
                        !process.WaitForExit(15000))
                        throw new IOException("Browser test failed. Close the test window and retry.");
                }
                RemoveOwned(root);
                token.ThrowIfCancellationRequested();
                if (!probe.Result.IsCompleted || probe.Result.Result == null)
                    throw new IOException("Browser could not render the local test. Check installation permissions.");
            }
            token.ThrowIfCancellationRequested();
        }

        internal static void RemoveOwned(string root)
        {
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked test directory blocked.");
            foreach (string dir in Directory.GetDirectories(root)) RemoveOwned(dir);
            foreach (string file in Directory.GetFiles(root)) File.Delete(file);
            Directory.Delete(root);
        }

        public static void Uninstall()
        {
            using (var lease = File.Open(Path.Combine(Base,"install.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
            {
                if (!File.Exists(Path.Combine(Base,"1782511.installed")))
                    throw new IOException("Cannot establish installation ownership. No files removed.");
                ManagedFiles.Verify(Destination);
                string retired = Path.Combine(Base,Guid.NewGuid().ToString("N"));
                Directory.Move(Destination,retired);
                File.Delete(Path.Combine(Base,"1782511.installed"));
                if (BrowserChoice.Selected == Executable) BrowserChoice.Set(null,true);
                RemoveOwned(retired);
            }
        }

        public static async Task Install(IProgress<string> progress,CancellationToken token)
        {
            Directory.CreateDirectory(Base);
            BrowserDownload.CheckSpace(new DriveInfo(Path.GetPathRoot(Base)).AvailableFreeSpace);
            using (var lease = new StagingLease(Base))
            {
                string folder = lease.Folder;
                SetupJournal.Save(SetupStep.Download,Executable);
                string archive = Path.Combine(folder,"download.zip");
                try
                {
                    using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(15) })
                        await BrowserDownload.Fetch(client,archive,progress,token);
                    progress.Report("Checking archive and extracting…");
                    SetupJournal.Save(SetupStep.Verification,Executable);
                    Extract(archive,folder,token);
                    string build = Path.Combine(folder,"chrome-win");
                    SetupJournal.Save(SetupStep.Staging,Executable);
                    AllowSandboxRead(build);
                    stage = Path.Combine(build,"chrome.exe");
                    progress.Report("Testing Chromium…");
                    SetupJournal.Save(SetupStep.SmokeTest,Executable);
                    Smoke(stage,token);
                    token.ThrowIfCancellationRequested();
                    lease.Activate(build);
                    Storage.Write(Path.Combine(Base,"1782511.installed"),Digest);
                }
                finally
                {
                    stage = null;
                }
            }
        }
    }
}
