using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Switcher
{
    public sealed class Sessions : IDisposable
    {
        public readonly List<Profile> Profiles = Profile.Load();
        public readonly Organization Data = Organization.Load();
        readonly Queue<Profile> queue = new Queue<Profile>();
        readonly Dictionary<Profile, Probe> checks = new Dictionary<Profile, Probe>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        DateTime next;
        bool verified;
        bool firstScan = true;
        bool scanning;
        bool disposed;
        int generation;
        public bool Exiting { get; private set; }
        public string Feedback = "";
        public event Action Changed;

        public Sessions()
        {
            try { BrowserChoice.Restore(); }
            catch (Exception ex) { Feedback = ex.Message; }
            timer.Tick += (s,e) => Poll();
            timer.Start();
            Tick();
        }

        public void Save()
        {
            Data.Save();
        }

        public bool CanStart(Profile p) { return CanClean(p) && BrowserChoice.Ready; }
        public bool CanVerify(Profile p) { return BrowserChoice.Ready && verified && !Exiting && !p.Closing && !queue.Contains(p) && !checks.ContainsKey(p); }
        public bool CanDelete(Profile p) { return CanClean(p) && Profiles.Contains(p); }
        public bool CanClean(Profile p)
        {
            return verified && !Exiting && p.Pid == 0 && !queue.Contains(p);
        }

        public string State(Profile p)
        {
            if (p.Closing) return "Closing";
            if (queue.Contains(p)) return "Queued";
            return p.Pid == 0 ? "Closed" : "Running";
        }

        public string CheckState(Profile p)
        {
            if (checks.ContainsKey(p)) return "Checking…";
            var d = Data.For(p);
            if (d.Last == null) return "Pending";
            if (d.Last.Browser != BrowserChoice.Selected || d.BrowserMajor != BrowserChoice.Major) return "Recheck required";
            return d.Last.Key == d.Options.Key ? "Checked " + d.Last.Time.ToString("g") : "Recheck required";
        }

        public void Start(IEnumerable<Profile> items)
        {
            Feedback = "";
            foreach (var p in items)
                if (CanStart(p)) queue.Enqueue(p);
            Tick();
        }

        public void Stop(IEnumerable<Profile> items)
        {
            Refresh();
            var targets = items.ToArray();
            var remaining = queue.Except(targets).ToArray();
            queue.Clear();
            foreach (var p in remaining) queue.Enqueue(p);
            foreach (var p in targets)
            {
                p.Close();
                if (p.Pid == 0) Feedback = "Canceled queued start · " + p.Name;
            }
        }

        public void Verify(Profile p)
        {
            Refresh();
            if (CanVerify(p)) Launch(p, true);
        }

        void Launch(Profile p, bool manual)
        {
            if (p.Closing || checks.ContainsKey(p)) return;
            var d = Data.For(p);
            string browser = BrowserChoice.Require();
            string family = d.BrowserFamily ?? (Directory.Exists(p.Data) ? "Chrome" : null);
            if ((family != null && family != BrowserChoice.Family) || d.BrowserMajor > BrowserChoice.Major)
                throw new IOException("Incompatible browser. Restore your previous browser or create a new profile.");
            bool updated = d.BrowserMajor != BrowserChoice.Major;
            d.BrowserFamily = BrowserChoice.Family;
            d.BrowserMajor = BrowserChoice.Major;
            Save();
            var probe = updated || manual || d.Last == null || d.Last.Browser != browser || d.Last.Key != d.Options.Key ? new Probe(d.Options.Key) : null;
            try
            {
                p.Open(d.Options, probe == null ? null : probe.Url,browser);
                if (probe != null) checks.Add(p, probe);
            }
            catch
            {
                if (probe != null) probe.Dispose();
                throw;
            }
        }

        void Refresh()
        {
            generation++;
            verified = false;
            Profile.Refresh(Profiles);
            verified = true;
        }

        async void Poll()
        {
            if (scanning || disposed) return;
            if (verified && !Exiting && queue.Count == 0 && Profiles.All(p => p.Pid == 0 && p.Error == null))
            {
                Tick(false);
                return;
            }
            scanning = true;
            int request = generation;
            try
            {
                var snapshot = await System.Threading.Tasks.Task.Run(() => ProcessScan.Scan());
                if (disposed || request != generation) return;
                Profile.Reconcile(Profiles,snapshot);
                verified = true;
                Tick(false,true);
            }
            catch (Exception ex) { verified = false; Feedback = ex.Message; }
            finally { scanning = false; }
        }

        void Tick(bool refresh = true,bool scanned = false)
        {
            try
            {
                if (scanned || firstScan || !verified || Exiting || queue.Count > 0 || Profiles.Any(p => p.Pid != 0 || p.Error != null))
                {
                    if (refresh) Refresh();
                    firstScan = false;
                    foreach (var p in Profiles)
                    {
                        if (p.Closing && DateTime.UtcNow - p.Requested > TimeSpan.FromSeconds(12))
                        {
                            p.Closing = false;
                            Exiting = false;
                            Feedback = "Finish closing Chrome for " + p.Name + " and retry.";
                        }
                        if (p.Pid == 0 && !Directory.Exists(p.Cache)) p.Error = null;
                        if (p.Pid == 0 && Directory.Exists(p.Cache))
                        {
                            try { p.Clean(); p.Error = null; }
                            catch (Exception ex) { p.Error = ex.Message; }
                        }
                    }
                    if (queue.Count > 0 && DateTime.UtcNow >= next)
                    {
                        var p = queue.Dequeue();
                        next = DateTime.UtcNow.AddMilliseconds(750);
                        if (p.Pid == 0 && Profiles.Contains(p)) Launch(p, false);
                    }
                }
                foreach (var entry in checks.ToArray())
                {
                    var task = entry.Value.Result;
                    if (!task.IsCompleted) continue;
                    checks.Remove(entry.Key);
                    if (task.IsFaulted || task.IsCanceled || task.Result == null)
                        Feedback = entry.Key.Name + " · Check interrupted. Retry with Verify.";
                    else if (Profiles.Contains(entry.Key))
                    {
                        task.Result.Browser = BrowserChoice.Selected;
                        Data.For(entry.Key).Last = task.Result;
                        Save();
                        Feedback = entry.Key.Name + " · Verification complete";
                    }
                }
            }
            catch (Exception error) { Feedback = error.Message; }
            if (Changed != null) Changed();
        }

        public void CleanOrDelete(Profile[] targets, bool delete)
        {
            Refresh();
            int done = 0, skipped = 0;
            var errors = new List<string>();
            foreach (var p in targets)
            {
                if (!(delete ? CanDelete(p) : CanClean(p))) { skipped++; continue; }
                try
                {
                    Refresh();
                    if (p.Pid != 0 || queue.Contains(p)) { skipped++; continue; }
                    if (delete)
                    {
                        p.Delete();
                        Profiles.Remove(p);
                        Data.Entries.Remove(Path.GetFileName(p.Folder));
                    }
                    else p.Clean();
                    done++;
                }
                catch (Exception error) { errors.Add(p.Name + " · " + error.Message); }
            }
            if (delete) Save();
            Feedback = done + (delete ? " deleted" : " cleaned") + " · " + skipped + " skipped · " + errors.Count + " failed";
            if (errors.Count > 0) throw new IOException(Feedback + "\n" + string.Join("\n", errors));
        }

        public bool Close()
        {
            Refresh();
            if (Profiles.All(p => p.Pid == 0)) return true;
            if (!Exiting)
            {
                Stop(Profiles);
                Exiting = true;
            }
            return false;
        }

        public void Dispose()
        {
            disposed = true;
            timer.Stop();
            foreach (var probe in checks.Values) probe.Dispose();
        }
    }
}