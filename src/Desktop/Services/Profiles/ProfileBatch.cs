using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Switcher
{
    public sealed class ProfileBatch
    {
        readonly Sessions sessions;
        public readonly List<Profile> Failed = new List<Profile>();
        public readonly List<string> Report = new List<string>();
        public readonly bool Delete;
        public int Completed, Skipped, Canceled;
        public ProfileBatch(Sessions sessions,bool delete)
        {
            this.sessions = sessions;
            Delete = delete;
        }

        public async Task Apply(Profile[] targets,CancellationToken cancellation,IProgress<string> status)
        {
            foreach (var p in targets.Distinct())
            {
                if (cancellation.IsCancellationRequested) { Canceled++; continue; }
                if (!sessions.Profiles.Contains(p) || !sessions.Access.Granted(sessions.Data.For(p).Guard) || !(Delete ? sessions.CanDelete(p) : sessions.CanClean(p)))
                {
                    Skipped++;
                    Report.Add(p.Name + " · unavailable or active");
                    continue;
                }
                status.Report("Checking " + p.Name + " · " + (Completed + Skipped + Failed.Count + 1) + " of " + targets.Length);
                try
                {
                    await Task.Run(() =>
                    {
                        var active = ProcessScan.Scan();
                        if (active.ContainsKey(p.Data)) throw new IOException("Close this profile first.");
                        cancellation.ThrowIfCancellationRequested();
                        if (Delete) RecycleStore.Move(p,sessions.Data.For(p),cancellation);
                        else p.Clean();
                    });
                    if (Delete)
                    {
                        sessions.Profiles.Remove(p);
                        sessions.Data.Entries.Remove(Path.GetFileName(p.Folder));
                    }
                    Completed++;
                }
                catch (OperationCanceledException) { Canceled++; }
                catch (Exception error)
                {
                    Failed.Add(p);
                    Report.Add(p.Name + " · " + error.Message);
                }
            }
            if (Delete && Completed != 0) await Task.Run(() => sessions.Save());
        }

        public override string ToString()
        {
            return Completed + " completed · " + Skipped + " skipped · " + Canceled +
                " canceled · " + Failed.Count + " failed";
        }
    }
}
