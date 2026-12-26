using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Switcher
{
    public sealed class Profile
    {
        public static readonly string Root = Path.Combine(Path.GetDirectoryName(typeof(Profile).Assembly.Location), "Profiles");
        public readonly string Folder;
        public string Name { get; private set; }
        public string Data { get { return Path.Combine(Folder, "UserData"); } }
        public string Cache { get { return Path.Combine(Folder, "Cache"); } }
        public int Pid;
        public bool Closing;
        public DateTime Requested;
        public string Error;
        private Process started;

        static void CheckPath(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked folders are blocked.");
        }

        public static List<Profile> Load()
        {
            Directory.CreateDirectory(Root);
            CheckPath(Root);
            var profiles = new List<Profile>();
            foreach (string dir in Directory.GetDirectories(Root))
            {
                Guid id;
                if (!Guid.TryParseExact(Path.GetFileName(dir), "N", out id)) continue;
                CheckPath(dir);
                string file = Path.Combine(dir, "name.txt");
                if (File.Exists(file)) profiles.Add(new Profile(dir, File.ReadAllText(file)));
            }
            return profiles.OrderBy(p => p.Name).ToList();
        }

        private Profile(string dir, string name)
        {
            Folder = dir;
            Name = name;
        }

        public static Profile Create(string name)
        {
            CheckPath(Root);
            string dir = Path.Combine(Root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "name.txt"), name);
            return new Profile(dir, name);
        }

        public void Rename(string name)
        {
            if (Name == name) return;
            CheckPath(Folder);
            string file = Path.Combine(Folder, "name.txt");
            CheckPath(file);
            string temp = file + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, name);
                File.Replace(temp, file, null);
                Name = name;
            }
            finally { File.Delete(temp); }
        }

        static string Chrome()
        {
            foreach (var key in new[] { "ProgramFiles", "ProgramFiles(x86)", "LOCALAPPDATA" })
            {
                string path = Path.Combine(Environment.GetEnvironmentVariable(key), @"Google\Chrome\Application\chrome.exe");
                if (File.Exists(path)) return path;
            }
            throw new IOException("Google Chrome was not found.");
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CommandLineToArgvW(string command, out int count);
        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr pointer);

        static string DataArgument(string command)
        {
            int count;
            IntPtr args = CommandLineToArgvW(command, out count);
            if (args == IntPtr.Zero) throw new IOException("Cannot read Chrome arguments.");
            try
            {
                string data = null;
                for (int i = 1; i < count; i++)
                {
                    string arg = Marshal.PtrToStringUni(Marshal.ReadIntPtr(args, i * IntPtr.Size));
                    if (arg.StartsWith("--type=", StringComparison.Ordinal)) return null;
                    if (arg.StartsWith("--user-data-dir=", StringComparison.OrdinalIgnoreCase))
                        data = arg.Substring(16).TrimEnd('\\');
                }
                return data;
            }
            finally { LocalFree(args); }
        }

        public static void Refresh(List<Profile> profiles)
        {
            var active = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var current = Process.GetCurrentProcess())
            using (var query = new ManagementObjectSearcher(
                "SELECT ProcessId,CommandLine FROM Win32_Process WHERE Name='chrome.exe' AND SessionId=" + current.SessionId))
            using (var results = query.Get())
            {
                foreach (ManagementObject item in results)
                using (item)
                {
                    string command = item["CommandLine"] as string;
                    if (command == null)
                    {
                        try
                        {
                            using (var process = Process.GetProcessById(Convert.ToInt32(item["ProcessId"])))
                                if (process.HasExited) continue;
                        }
                        catch (ArgumentException) { continue; }
                        throw new IOException("Cannot verify Chrome processes.");
                    }
                    string path = DataArgument(command);
                    if (path != null) active[path] = Convert.ToInt32(item["ProcessId"]);
                }
            }
            foreach (var profile in profiles)
            {
                int pid;
                active.TryGetValue(profile.Data, out pid);
                if (profile.started != null)
                {
                    if (!profile.started.HasExited) pid = profile.started.Id;
                    else
                    {
                        profile.started.Dispose();
                        profile.started = null;
                    }
                }
                profile.Pid = pid;
                if (pid == 0) profile.Closing = false;
                else if (profile.Closing && !profile.closeSent) profile.RequestClose();
            }
        }

        public void Open()
        {
            Open(new Settings(), null);
        }

        public void Open(Settings options, string check)
        {
            if (Pid != 0 && check == null) return;
            bool existing = Pid != 0;
            if (!existing) Clean();
            Directory.CreateDirectory(Data);
            CheckPath(Data);
            Directory.CreateDirectory(Cache);
            var arguments = "--user-data-dir=\"" + Data + "\" --disk-cache-dir=\"" + Cache +
                "\" --disk-cache-size=67108864 --no-first-run --no-default-browser-check --disable-background-mode";
            arguments += options.Arguments();
            if (check != null) arguments += " " + check;
            if (!existing) arguments += options.Page();
            var process = Process.Start(new ProcessStartInfo(Chrome(), arguments) { UseShellExecute = false });
            if (existing) { process.Dispose(); return; }
            started = process;
            Pid = started.Id;
        }

        delegate bool WindowCallback(IntPtr window, IntPtr param);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(WindowCallback callback, IntPtr param);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        private bool closeSent;

        public void Close()
        {
            if (Pid == 0 || Closing) return;
            Requested = DateTime.UtcNow;
            Closing = true;
            closeSent = false;
            RequestClose();
        }

        void RequestClose()
        {
            EnumWindows(delegate(IntPtr window, IntPtr param)
            {
                int pid;
                GetWindowThreadProcessId(window, out pid);
                if (pid == Pid && IsWindowVisible(window) && IsWindowEnabled(window))
                    closeSent |= PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
        }

        static void RemoveTree(string dir)
        {
            CheckPath(dir);
            foreach (string file in Directory.GetFiles(dir))
            {
                CheckPath(file);
                File.Delete(file);
            }
            foreach (string child in Directory.GetDirectories(dir)) RemoveTree(child);
            Directory.Delete(dir);
        }

        public void Clean()
        {
            if (Pid != 0) throw new IOException("Close the profile first.");
            CheckPath(Root);
            CheckPath(Folder);
            if (Directory.Exists(Cache)) RemoveTree(Cache);
            Error = null;
        }

        public void Delete()
        {
            Clean();
            if (Directory.Exists(Data)) RemoveTree(Data);
            File.Delete(Path.Combine(Folder, "name.txt"));
            Directory.Delete(Folder);
        }
    }
}
