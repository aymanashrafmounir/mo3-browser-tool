using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Switcher
{
    public partial class MainWindow
    {
        readonly DispatcherTimer scheduled=new DispatcherTimer {Interval=TimeSpan.FromMinutes(15)};
        readonly HashSet<Profile> closedForCleanup=new HashSet<Profile>();
        bool maintenance;
        void ScheduleCleaning()
        {
            sessions.ClosedProfile+=p=>{if(Data.CleanupMode==1) closedForCleanup.Add(p);};
            scheduled.Tick+=async (s,e)=>{await ScheduledBackup(false); Maintenance(true);};
            scheduled.Start();
            Closed+=(s,e)=>scheduled.Stop();
        }

        async void Maintenance(bool periodic)
        {
            if(maintenance || sessions.Busy || editor!=null || !IsEnabled || OwnedWindows.Count>0 || Data.CleanupMode==0) return;
            int mode=Data.CleanupMode;
            if(mode==1 && closedForCleanup.Count==0 || mode!=1 && !periodic ||
                mode==2 && DateTime.UtcNow.Ticks-Data.LastCleanup<TimeSpan.TicksPerDay*7) return;
            var list=(mode==1 ? closedForCleanup.ToArray() : sessions.Profiles.ToArray()).Where(p=>
                sessions.Profiles.Contains(p) && sessions.CanClean(p) && sessions.Access.Granted(Data.For(p).Guard)).ToArray();
            if(list.Length==0) return;
            maintenance=true;
            try
            {
                foreach(var p in list)
                {
                    if(!IsLoaded || mode!=Data.CleanupMode || sessions.Busy) return;
                    string browser=BrowserAdapter.Label(Data.For(p));
                    var usage=await Task.Run(()=>ProfileStorage.Scan(p,browser,CancellationToken.None));
                    if(!IsLoaded || sessions.Busy || !sessions.CanDelete(p) || !sessions.Access.Granted(Data.For(p).Guard)) continue;
                    if(mode!=3 || usage.ReclaimMiB>Data.ThresholdMB)
                    {
                        sessions.Pause();
                        try
                        {
                            await Task.Run(()=>ProfileStorage.Clean(usage,ProfileStorage.Categories,CancellationToken.None));
                            disk.Remove(p);
                        }
                        finally { sessions.Resume(); }
                    }
                    closedForCleanup.Remove(p);
                }
                Data.LastCleanup=DateTime.UtcNow.Ticks;
                sessions.Save();
            }
            catch(Exception error) { sessions.Feedback="Automatic cleanup skipped · "+error.Message; }
            finally {maintenance=false;}
        }

        void CleanupClick(object sender,RoutedEventArgs args) { ShowCleanup(null); }
        void ShowCleanup(Profile[] selection)
        {
            if(sessions.Busy) return;
            var w=new ToolWindow(this,"Smart Cleanup",960);
            var mode=w.Field("Automatic cleanup",new ComboBox {ItemsSource=new[]{"Disabled","After profile closes","Weekly","Over threshold"},
                SelectedIndex=Data.CleanupMode});
            var threshold=w.Input("Threshold in MiB",Data.ThresholdMB.ToString(),7);
            var group=new WrapPanel();
            w.Field("Categories · cache only by default",group);
            var boxes=ProfileStorage.Categories.Select(c=>new CheckBox {Content=c,IsChecked=c.Contains("ache"),
                Margin=new Thickness(0,4,14,4)}).ToArray();
            foreach(var box in boxes) group.Children.Add(box);
            var total=ToolWindow.Label("Scan to preview storage. Running or locked profiles are skipped.");
            w.Body.Children.Add(total);
            var grid=w.Field("Storage in MiB · select rows for cleanup",new DataGrid {Height=178,IsReadOnly=true,
                CanUserSortColumns=true,AutoGenerateColumns=true,SelectionMode=DataGridSelectionMode.Extended});
            grid.AutoGeneratingColumn+=(s,e)=>e.Column.MinWidth=70;
            var scanned=new List<StorageUsage>();
            Action update=()=>{
                total.Text=scanned.Count+" profiles · "+scanned.Sum(x=>x.SizeMiB).ToString("N1")+" MiB total · "+
                    scanned.Sum(x=>x.ReclaimMiB).ToString("N1")+" MiB disposable · "+DateTime.Now.ToShortTimeString();
                grid.ItemsSource=scanned.OrderByDescending(x=>x.SizeMiB).ToList();
            };
            w.Command("Scan",async ()=>{
                if(sessions.Busy) return;
                var all=selection??sessions.Profiles.ToArray();
                var targets=all.Where(p=>sessions.CanDelete(p) && sessions.Access.Granted(Data.For(p).Guard)).ToArray();
                scanned.Clear();
                sessions.Pause();
                try
                {
                    var progress=new Progress<string>(text=>w.Status.Text=text);
                    await w.Work(token=>{
                        foreach(var p in targets)
                        {
                            token.ThrowIfCancellationRequested();
                            ((IProgress<string>)progress).Report("Scanning "+(scanned.Count+1)+" / "+targets.Length);
                            scanned.Add(ProfileStorage.Scan(p,BrowserAdapter.Label(Data.For(p)),token));
                        }
                        return (all.Length-scanned.Count)+" skipped. Review the categories before cleaning.";
                    });
                    foreach(var row in scanned) disk[row.Owner]=row.Summary();
                    update();
                }
                finally {sessions.Resume();}
            },true);
            Action<bool> clean=async all=>{
                var rows=all ? scanned.ToArray() : grid.SelectedItems.Cast<StorageUsage>().ToArray();
                var types=boxes.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToArray();
                var bytes=rows.Sum(x=>x.Groups.Where(y=>types.Contains(y.Key)).Sum(y=>y.Value));
                if(scanned.Count==0 || bytes<=0) {w.Status.Text="Scan first, then select profiles and disposable categories.";return;}
                if(!w.Confirm("Remove up to "+bytes+" bytes from "+rows.Length+" profiles?\n"+String.Join(", ",types))) return;
                var safe=rows.Where(r=>sessions.CanDelete(r.Owner) && sessions.Access.Granted(Data.For(r.Owner).Guard)).ToArray();
                sessions.Pause();
                try
                {
                    await w.Work(token=>{
                        long freed=0;
                        foreach(var row in safe)
                        {
                            if(!sessions.Access.Granted(Data.For(row.Owner).Guard))
                                throw new InvalidOperationException("Access expired. Unlock and scan again.");
                            freed+=ProfileStorage.Clean(row,types,token);
                            w.Dispatcher.InvokeAsync(()=>w.Status.Text=row.Result);
                        }
                        return freed+" bytes removed · "+(rows.Length-safe.Length)+" profiles skipped. Scan again for current sizes.";
                    });
                    foreach(var row in safe) disk.Remove(row.Owner);
                    grid.Items.Refresh();
                    scanned.Clear();
                    total.Text="Last preview · rescan to clean again";
                }
                finally {sessions.Resume();}
            };
            w.Command("Clean selected",()=>clean(false));
            w.Command("Clean all scanned",()=>clean(true));
            w.Command("Save schedule",()=>{
                int limit;
                if(!int.TryParse(threshold.Text,out limit) || limit<1) throw new InvalidOperationException("Enter a positive threshold.");
                if(mode.SelectedIndex>0 && !w.Confirm("Automatically clean all verified disposable categories for eligible profiles?")) return;
                Data.ThresholdMB=limit;
                Data.CleanupMode=mode.SelectedIndex;
                sessions.Save();
                w.Status.Text="Schedule saved. Automatic cleanup runs while Tymra is open.";
            });
            w.ShowDialog();
            ReadUsage();
        }
    }
}
