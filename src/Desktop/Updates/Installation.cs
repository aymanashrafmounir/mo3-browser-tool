using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;
using System.Windows;

namespace Switcher
{
    internal static class Installation
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Tymra";
        const string Identity = "Tymra.Windows.x64";
        static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Tymra.lnk");
        internal static readonly string Root = Path.GetDirectoryName(typeof(Installation).Assembly.Location);

        internal static bool Valid(string root)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) ||
                File.Exists(Path.Combine(root, "portable.flag"))) return false;
            string exe = Path.Combine(root, "Tymra.exe");
            if (!File.Exists(exe) || !File.Exists(Path.Combine(root, "Uninstall.exe"))) return false;
            try
            {
                var marker = Path.Combine(root, "Tymra.install");
                if (File.Exists(marker) && File.ReadAllText(marker) != Identity) return false;
                return AssemblyName.GetAssemblyName(exe).Name == "Tymra" &&
                    FileVersionInfo.GetVersionInfo(exe).ProductName == "Tymra" &&
                    File.Exists(Path.Combine(root, "Lucide-LICENSE.txt")) && File.Exists(Path.Combine(root, "Notices.md"));
            }
            catch { return false; }
        }

        static HashSet<string> Candidates(out bool registered)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var key = Registry.CurrentUser.OpenSubKey(Key))
            {
                registered = key != null;
                if (registered)
                {
                    paths.Add(key.GetValue("InstallLocation") as string);
                    foreach (string name in new[] { "DisplayIcon", "UninstallString" })
                    {
                        var value = key.GetValue(name) as string;
                        if (value != null) paths.Add(Path.GetDirectoryName(value.Trim('"')));
                    }
                }
            }
            if (File.Exists(Shortcut)) paths.Add(Path.GetDirectoryName(AppShortcut.Read(Shortcut)));
            paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Tymra"));
            paths.RemoveWhere(x => !Valid(x));
            return paths;
        }

        internal static void Refresh()
        {
            if (!Valid(Root)) return;
            bool registered;
            var candidates = Candidates(out registered);
            if (candidates.All(p => String.Equals(p, Root, StringComparison.OrdinalIgnoreCase)))
                Register(Root, UpdateRelease.Current);
        }

        internal static void Register(string root, Version version)
        {
            string exe = Path.Combine(root, "Tymra.exe");
            AppShortcut.Save(Shortcut, exe, root);
            using (var key = Registry.CurrentUser.CreateSubKey(Key))
            {
                key.SetValue("DisplayName", "Tymra");
                key.SetValue("DisplayVersion", version.ToString());
                key.SetValue("InstallLocation", root);
                key.SetValue("DisplayIcon", exe);
                key.SetValue("UninstallString", "\"" + Path.Combine(root, "Uninstall.exe") + "\"");
                key.SetValue("Identity", Identity);
            }
        }

        static string Choose(string requested, bool silent)
        {
            bool registered;
            var candidates = Candidates(out registered);
            if (Valid(requested)) candidates.Add(requested);
            if (candidates.Count == 1) return candidates.Single();
            if (!registered && candidates.Count == 0)
            {
                if (silent) return requested;
                var choice = MessageBox.Show("Install Tymra here?\n" + requested +
                    "\n\nChoose No to locate an existing installation.", "Tymra", MessageBoxButton.YesNoCancel);
                if (choice == MessageBoxResult.Cancel) throw new OperationCanceledException();
                if (choice == MessageBoxResult.Yes) return requested;
            }
            if (silent) throw new IOException("Locate the existing installation first.");
            using (var picker = new System.Windows.Forms.FolderBrowserDialog())
            {
                picker.Description = "Locate existing installation · Select your installed Tymra folder";
                if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) throw new OperationCanceledException();
                if (!Valid(picker.SelectedPath)) throw new IOException("Not an installed Tymra folder.");
                return picker.SelectedPath;
            }
        }

        internal static void Install(string requested, bool silent)
        {
            string root = Path.GetFullPath(Choose(requested, silent));
            bool upgrade = Valid(root);
            if (!upgrade && Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
                throw new IOException("Choose an empty installation directory.");
            if (upgrade)
            {
                string exe = Path.Combine(root, "Tymra.exe");
                var old = Version.Parse(AssemblyName.GetAssemblyName(exe).Version.ToString(3));
                if (old > UpdateRelease.Current) throw new IOException("A newer version is installed.");
                string verb = old == UpdateRelease.Current ? "Repair" : "Update";
                if (!silent && MessageBox.Show(verb + " Tymra " + old + " in " + root + "?\nYour profiles will be preserved.",
                    "Tymra", MessageBoxButton.OKCancel) != MessageBoxResult.OK) throw new OperationCanceledException();
                for (;;)
                {
                    try { using (File.Open(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) break; }
                    catch (IOException)
                    {
                        if (silent || System.Windows.Forms.MessageBox.Show("Close Tymra safely and retry.", "Tymra",
                            System.Windows.Forms.MessageBoxButtons.RetryCancel) != System.Windows.Forms.DialogResult.Retry) throw;
                    }
                }
            }
            if (File.Exists(Path.Combine(Root, "portable.flag")) || !File.Exists(Path.Combine(Root, "Uninstall.exe")) ||
                String.Equals(root, Root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            Storage.Write(Path.Combine(Root, "Tymra.install"), Identity);
            Replacement.Apply(root, Root, UpdateRelease.Current, false);
        }
    }
}
