using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Switcher
{
    public sealed class Sessions : IDisposable
    {
        public readonly AccessGate Access=new AccessGate();
        public readonly List<Profile> Profiles;
        public Organization Data {get;internal set;}
        readonly Queue<Profile> queue = new Queue<Profile>();
        readonly Dictionary<Profile, Probe> checks = new Dictionary<Profile, Probe>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        DateTime next,nextIdle;
        bool verified;
        bool scanning;
        bool disposed;
        int generation;
        public bool Exiting { get; private set; }
        public string Feedback = "";
        public event Action Changed;
        internal event Action<Profile> ClosedProfile;

        public Sessions() : this(new StartupCatalog()) { }
        public Sessions(StartupCatalog catalog)
        {
            Profiles = catalog.Profiles;
            Data = catalog.Data;
            Feedback = catalog.Feedback;
            timer.Tick += (s,e) => Poll();
            timer.Start();
            Tick();
        }

        public void Save()
        {
            Data.Save();
        }

        public bool CanProxy(Profile p) { return !Busy && !disposed && CanDelete(p) && !p.Closing && !checks.ContainsKey(p); }
        public bool CanStart(Profile p) { return !Busy && CanClean(p) && (BrowserChoice.Ready || Data.For(p).Options.Browser!=null) && !checks.ContainsKey(p); }
        public bool CanVerify(Profile p) { return !Busy && Profiles.Contains(p) && (BrowserChoice.Ready || Data.For(p).Options.Browser!=null) && verified && !Exiting && !p.Closing && !queue.Contains(p) && !checks.ContainsKey(p); }
        public bool CanDelete(Profile p) { return CanClean(p) && Profiles.Contains(p); }
        public bool CanClean(Profile p)
        {
            return verified && !Exiting && p.Pid == 0 && !queue.Contains(p);
        }

        public string DisplayState(Profile p)
        {
            int at = queue.Count == 0 ? -1 : Array.IndexOf(queue.ToArray(),p);
            return at < 0 ? State(p) : "Queued " + (at + 1);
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
            if (d.Last.Browser != (d.Executable ?? BrowserChoice.Selected)) return "Recheck required";
            return d.Last.Key == d.Options.Key ? "Checked " + d.Last.Time.ToString("g") : "Recheck required";
        }

        public void Start(IEnumerable<Profile> items)
        {
            Feedback = "";
            foreach (var p in items)
                if (Profiles.Contains(p) && CanStart(p) && Access.Allow(Data.For(p).Guard,p.Name)) queue.Enqueue(p);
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
            if (CanVerify(p) && Access.Allow(Data.For(p).Guard,p.Name)) Launch(p, true);
        }

        async void Launch(Profile p,bool manual)
        {
            if (Busy || disposed || !Access.Granted(Data.For(p).Guard)) return;
            Pause();
            Feedback = "Starting " + p.Name + "…";
            try
            {
                if (Changed != null) Changed();
                await System.Threading.Tasks.Task.Run(() => new BrowserLaunch(Data,checks).Launch(p,manual));
                Feedback = p.Name + " · launched";
            }
            catch (Exception error) { Feedback = error.Message; }
            finally
            {
                Resume();
                if (Changed != null) Changed();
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
            if (scanning || disposed || Busy) return;
            if (verified && !Exiting && queue.Count == 0 && Profiles.All(p => p.Pid == 0 && p.Error == null))
            {
                if (checks.Count>0 || DateTime.UtcNow>=nextIdle) Tick(false);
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
                nextIdle=DateTime.UtcNow.AddSeconds(1);
                if (scanned || !verified || Exiting || queue.Count > 0 || Profiles.Any(p => p.Pid != 0 || p.Error != null))
                {
                    if (refresh) Refresh();
                    foreach (var p in Profiles)
                    {
                        if (p.Relock)
                        {
                            Access.Lock(Data.For(p).Guard);
                            p.Relock=false;
                            if(ClosedProfile!=null) ClosedProfile(p);
                        }
                        if (p.Closing && DateTime.UtcNow - p.Requested > TimeSpan.FromSeconds(12))
                        {
                            p.Closing = false;
                            Exiting = false;
                            Feedback = "Finish closing the browser for " + p.Name + " and retry.";
                        }
                    }
                    if (queue.Count > 0 && DateTime.UtcNow >= next)
                    {
                        var p = queue.Dequeue();
                        next = DateTime.UtcNow.AddMilliseconds(750);
                        if (p.Pid == 0 && Profiles.Contains(p))
                        {
                            Launch(p,false);
                            return;
                        }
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
                        task.Result.Browser = Data.For(entry.Key).Executable;
                        Data.For(entry.Key).Last = task.Result;
                        Save();
                        Feedback = entry.Key.Name + " · Verification complete";
                    }
                }
            }
            catch (Exception error) { Feedback = error.Message; }
            Feedback = ProxySession.Feedback(Profiles,Feedback);
            if (Changed != null) Changed();
        }

        public bool Busy { get; private set; }
        public void Pause()
        {
            generation++;
            timer.Stop();
            Busy = true;
        }
        public void Resume()
        {
            Busy = false;
            timer.Start();
        }
        public void CleanOrDelete(Profile[] targets, bool delete)
        {
            Refresh();
            var batch = new ProfileBatch(this,delete);
            var work = System.Threading.Tasks.Task.Run(() => batch.Apply(targets,
                System.Threading.CancellationToken.None,new Progress<string>()));
            work.GetAwaiter().GetResult();
            Feedback = batch.ToString();
            if (batch.Failed.Count > 0) throw new IOException(string.Join("\n",batch.Report));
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
            foreach (var p in Profiles) if (p.Relay != null) p.Relay.Dispose();
            timer.Stop();
            foreach (var probe in checks.Values) probe.Dispose();
        }
    }
}