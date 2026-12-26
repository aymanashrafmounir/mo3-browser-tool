using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Switcher
{
    public partial class MainWindow
    {
        bool scheduling;
        async Task ScheduledBackup(bool complete)
        {
            if(scheduling || sessions.Busy || editor!=null || !IsEnabled || OwnedWindows.Count>0 || maintenance) return;
            scheduling=true;
            bool paused=false;
            try
            {
                var plan=BackupSchedule.Load();
                if(plan.Days==0) return;
                if(!complete && (DateTime.UtcNow.Ticks-plan.Last<TimeSpan.TicksPerDay*plan.Days ||
                    DateTime.UtcNow.Ticks-plan.Attempt<TimeSpan.TicksPerHour*plan.Days*24)) return;
                var items=sessions.Profiles.Where(p=>plan.Selection==null || plan.Selection.Contains(Path.GetFileName(p.Folder))).ToArray();
                var allowed=items.Where(p=>sessions.CanDelete(p) && (complete?Allow(p,true):sessions.Access.Granted(Data.For(p).Guard))).ToArray();
                int pending=(plan.Selection==null?items.Length:plan.Selection.Length)-allowed.Length;
                if(allowed.Length==0)
                {
                    plan.Missing=pending;
                    plan.Attempt=DateTime.UtcNow.Ticks;
                    plan.Save();
                    sessions.Feedback="Backup waiting for profile access.";
                    return;
                }
                sessions.Pause();
                paused=true;
                Update();
                plan.Options.Pending=pending;
                string file=Path.Combine(plan.Destination,ArchiveName());
                await Task.Run(()=>{
                    BackupArchive.Save(file,plan.Password(),allowed,sessions,plan.Options,CancellationToken.None,null);
                    plan.Remember(file,allowed.Length,pending,true);
                });
                sessions.Feedback=pending==0?"Scheduled backup verified.":
                    "Partial backup · "+allowed.Length+" saved, "+pending+" pending. Open Backup & Restore to complete.";
            }
            catch(Exception error) {sessions.Feedback="Backup · "+error.Message;}
            finally
            {
                scheduling=false;
                if(paused) {sessions.Resume();Update();}
            }
        }
    }
}
