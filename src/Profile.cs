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
        public static string Root { get { return Storage.Root; } }
        public readonly string Folder;
        public string Name { get; private set; }
        public string Data { get { return Path.Combine(Folder, "UserData"); } }
        public string Cache { get { return Path.Combine(Folder, "Cache"); } }
        internal ProxySession Relay;
        public volatile string ProxyError;
        public int Pid;
        public bool Closing;
        internal bool Relock;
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
                if (File.Exists(file))
                {
                    CheckPath(file);
                    profiles.Add(new Profile(dir, File.ReadAllText(file)));
                }
            }
            return profiles.OrderBy(p => p.Name).ToList();
        }

        private Profile(string dir, string name)
        {
            Folder = dir;
            Name = name;
        }

        public static Profile Create(string name) { return Create(name,null); }

        public static Profile Create(string name, ProxyRoute route)
        {
            CheckPath(Root);
            string dir = Path.Combine(Root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            if (route != null) ProxyRoute.Save(dir,route);
            try { Storage.Write(Path.Combine(dir, "name.txt"), name); }
            catch
            {
                if (route != null) ProxyRoute.Save(dir,null);
                throw;
            }
            return new Profile(dir, name);
        }

        public void SetProxy(ProxyRoute route)
        {
            if (Pid != 0 || Closing) throw new IOException("Stop this profile before changing proxy.");
            CheckPath(Folder);
            ProxyRoute.Save(Folder,route);
            ProxyError=null;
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

        public static void Refresh(List<Profile> profiles)
        {
            Reconcile(profiles,ProcessScan.Scan());
        }

        public static void Reconcile(List<Profile> profiles,Dictionary<string,int> active)
        {
            foreach (var profile in profiles)
            {
                int pid;
                active.TryGetValue(profile.Data, out pid);
                if (profile.started != null)
                {
                    if (!profile.started.HasExited) pid = profile.started.Id;
                    else
                    {
                        if (profile.Relay != null) profile.Relay.Dispose();
                        profile.Relay = null;
                        profile.started.Dispose();
                        profile.started = null;
                    }
                }
                if (profile.Pid!=0 && pid==0) profile.Relock=true;
                profile.Pid = pid;
                if (pid == 0) profile.Closing = false;
                else if (profile.Closing && !profile.closeSent) profile.RequestClose();
            }
        }

        public void Open()
        {
            Open(new Settings(), null);
        }

        public void Open(Settings options, string check, string browser = null)
        {
            if (Pid != 0 && check == null) return;
            bool existing = Pid != 0;
            if (!existing) Relay = null;
            Directory.CreateDirectory(Data);
            CheckPath(Data);
            Directory.CreateDirectory(Cache);
            CheckPath(Cache);
            var path = browser ?? BrowserChoice.Require();
            var adapter = BrowserAdapter.FromPath(path);
            var arguments = adapter.Arguments(this,options,check,existing);
            var route = ProxyRoute.Load(Folder);
            if (route != null && !existing)
            {
                if (adapter.Family == "Firefox") throw new IOException("Firefox proxy configuration is not supported. Launch blocked.");
                ProxyError = null;
                if (route.Authenticated) Relay = new ProxySession(route,message => ProxyError=message);
                arguments += " --proxy-server=" + (route.Authenticated ? Relay.Endpoint : route.Endpoint);
            }
            Process process;
            try
            {
                process = Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = false, CreateNoWindow = true });
                if (!existing && Relay != null) Relay.Attach(process);
            }
            catch
            {
                if (!existing && Relay != null) Relay.Dispose();
                throw;
            }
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

        static void InspectTree(string dir)
        {
            CheckPath(dir);
            foreach (string file in Directory.GetFiles(dir)) CheckPath(file);
            foreach (string child in Directory.GetDirectories(dir)) InspectTree(child);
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
            if (Directory.Exists(Cache))
            {
                InspectTree(Cache);
                RemoveTree(Cache);
            }
            Error = null;
        }

        public void Delete()
        {
            CheckPath(Root);
            CheckPath(Folder);
            CheckPath(Path.Combine(Folder,"name.txt"));
            if (Directory.Exists(Data)) InspectTree(Data);
            Clean();
            if (Directory.Exists(Data)) RemoveTree(Data);
            File.Delete(Path.Combine(Folder, "name.txt"));
            File.Delete(Path.Combine(Folder,"proxy.dat"));
            Directory.Delete(Folder);
        }
    }
}
