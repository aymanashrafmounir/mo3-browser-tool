using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

namespace Switcher
{
    internal static class UpdateHandoff
    {
        internal static bool Dispatch(string[] args, Application app)
        {
            if (args.Length != 3 || (args[0] != "--setup" && args[0] != "--replace")) return false;
            try
            {
                if (args[0] == "--setup") Installation.Install(args[1], args[2] == "silent");
                else Replace(Path.GetFullPath(args[1]), int.Parse(args[2]));
                app.Shutdown(0);
            }
            catch (Exception error)
            {
                if (args[2] != "silent" && !(error is OperationCanceledException))
                    MessageBox.Show(error.Message + "\nPlease retry or run the official installer.", "Tymra");
                app.Shutdown(1);
            }
            return true;
        }

        internal static void Start(UpdateFeed feed)
        {
            string runner = Path.Combine(feed.Folder, "worker-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(typeof(UpdateHandoff).Assembly.Location, runner);
            Process.Start(new ProcessStartInfo(runner, "--replace \"" + Installation.Root + "\" " +
                Process.GetCurrentProcess().Id) { UseShellExecute = false, WorkingDirectory = feed.Folder }).Dispose();
        }

        static void Replace(string root, int pid)
        {
            Process parent = null;
            try { parent = Process.GetProcessById(pid); }
            catch (ArgumentException) { }
            if (parent != null)
                using (parent)
                {
                    var handle = parent.Handle;
                    if (!parent.WaitForExit(60000) || parent.ExitCode != 0) throw new IOException("Tymra is still open.");
                    GC.KeepAlive(handle);
                }
            string exe = Path.Combine(root, "Tymra.exe");
            var feed = new UpdateFeed(root);
            using (var gate = File.Open(Path.Combine(feed.Folder, "transfer.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                if (!feed.Portable && !Installation.Valid(root)) throw new IOException("Locate the installed copy first.");
                using (var current = File.OpenRead(exe))
                using (var worker = File.OpenRead(typeof(UpdateHandoff).Assembly.Location))
                    if (UpdateRelease.Digest(current) != UpdateRelease.Digest(worker)) throw new InvalidDataException();
                var release = feed.Pending();
                if (release == null) throw new InvalidDataException();
                string path = Path.Combine(feed.Folder, release.Name);
                using (var package = File.OpenRead(path))
                {
                    release.Verify(feed.Folder, package);
                    if (feed.Portable)
                    {
                        string stage = Directory.CreateDirectory(Path.Combine(feed.Folder, Guid.NewGuid().ToString("N"))).FullName;
                        try
                        {
                            Replacement.Extract(package, stage);
                            Replacement.Apply(root, stage, release.Version, true);
                        }
                        finally { Directory.Delete(stage, true); }
                    }
                    else
                    {
                        using (var setup = Process.Start(new ProcessStartInfo(path, "/S /D=" + root)
                            { UseShellExecute = false, WorkingDirectory = feed.Folder }))
                        {
                            setup.WaitForExit();
                            if (setup.ExitCode != 0) throw new IOException("Setup could not complete.");
                        }
                    }
                }
                if (AssemblyName.GetAssemblyName(exe).Version.ToString(3) != release.Version.ToString())
                    throw new IOException("Unexpected version after installation.");
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = root }).Dispose();
                File.Delete(Path.Combine(feed.Folder, "pending.json"));
                File.Delete(path);
            }
        }
    }
}
