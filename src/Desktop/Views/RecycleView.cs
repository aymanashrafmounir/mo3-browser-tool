using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Switcher
{
    public partial class MainWindow
    {
        Recycled[] undo=new Recycled[0];
        readonly DispatcherTimer expiration=new DispatcherTimer {Interval=TimeSpan.FromMinutes(15)};
        bool expiring;
        void SetupBin()
        {
            expiration.Tick+=(s,e)=>Expire();
            Loaded+=(s,e)=>Expire();
            Closed+=(s,e)=>expiration.Stop();
            expiration.Start();
        }
        async void Expire()
        {
            if(expiring || sessions.Busy || !IsEnabled || OwnedWindows.Count!=0) return;
            expiring=true;
            try { await Task.Run(()=>RecycleStore.Expire()); }
            catch(Exception error) { sessions.Feedback="Recycle Bin · "+error.Message; }
            finally { expiring=false; }
        }
        void RememberDeletion(Profile[] targets)
        {
            var ids=targets.Select(x=>Path.GetFileName(x.Folder)).ToArray();
            undo=RecycleStore.List().Where(x=>ids.Contains(x.Id)).ToArray();
            UndoButton.Visibility=undo.Length==0?Visibility.Collapsed:Visibility.Visible;
            if(undo.Length>0) sessions.Feedback=undo.Length+" moved to Recycle Bin · automatically removed in 7 days";
        }
        void OpenBin(object sender,RoutedEventArgs e)
        {
            if(expiring || sessions.Busy) {sessions.Feedback="Please wait for the current operation.";return;}
            Run(()=>ShowBin(sender==UndoButton));
        }
        void ShowBin(bool restoreLast)
        {
            var w=new ToolWindow(this,"Recycle Bin",980);
            var search=w.Input("Search profiles, browsers and folders");
            var grid=w.Field("Deleted profiles · select one or more",new DataGrid {Height=290,
                AutoGenerateColumns=true,IsReadOnly=true,CanUserSortColumns=true,SelectionMode=DataGridSelectionMode.Extended});
            grid.AutoGeneratingColumn+=(s,e)=>{
                e.Column.MinWidth=96;
                e.Column.Header=e.PropertyName.Replace("ProfileName","Profile").Replace("Until","Expires")
                    .Replace("Removed","Deleted").Replace("HoursLeft","Hours left").Replace("MiB","Size (MiB)");
            };
            var entries=RecycleStore.List();
            Action filter=()=>{
                grid.ItemsSource=entries.Where(x=>(x.Name+" "+x.Browser+" "+x.Folders).IndexOf(search.Text,
                    StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
            };
            filter();
            search.TextChanged+=(s,e)=>filter();
            w.Status.Text=entries.Length==0?"Recycle Bin is empty.":"Automatic removal after 168 hours. Times shown in local time.";
            Func<bool,bool,Task> change=async (all,remove)=>{
                var selected=all ? entries : grid.SelectedItems.Cast<Recycled>().ToArray();
                if(selected.Length==0) {w.Status.Text="Select profiles first.";return;}
                if(remove && !w.Confirm("Permanently delete "+selected.Length+" profiles now? This cannot be undone.")) return;
                var jobs=new Dictionary<Recycled,string>();
                var names=sessions.Profiles.Select(p=>p.Name).ToList();
                foreach(var item in selected)
                {
                    bool allowed=sessions.Access.Allow(item.Metadata.Guard,item.Name,true);
                    if(item.Metadata.Guard.Mode!=0) RecycleStore.SaveAttempts(item);
                    if(!allowed) {w.Status.Text="Authentication canceled.";return;}
                    string name=item.Name;
                    if(!remove && names.Contains(name,StringComparer.OrdinalIgnoreCase))
                    {
                        name=Prompt("Restore under another name",name,48);
                        if(name==null) return;
                    }
                    jobs.Add(item,name);
                    names.Add(name);
                }
                sessions.Pause();
                try
                {
                    await w.Work(token=>{
                        int done=0;
                        foreach(var pair in jobs)
                        {
                            token.ThrowIfCancellationRequested();
                            if(!sessions.Access.Granted(pair.Key.Metadata.Guard))
                                throw new IOException("Authorization expired. Unlock and retry.");
                            if(remove) RecycleStore.Purge(pair.Key,false);
                            else RecycleStore.Restore(Data,pair.Key,pair.Value);
                            done++;
                        }
                        return done+(remove?" deleted":" restored");
                    });
                    entries=RecycleStore.List();
                    filter();
                    var known=sessions.Profiles.Select(p=>p.Folder).ToArray();
                    sessions.Profiles.AddRange(Profile.Load().Where(p=>!known.Contains(p.Folder)));
                    Reload();
                    UndoButton.Visibility=Visibility.Collapsed;
                }
                finally { sessions.Resume(); }
            };
            w.Command("Restore selected",async ()=>await change(false,false),true);
            w.Command("Restore all",async ()=>await change(true,false));
            w.Command("Delete permanently",async ()=>await change(false,true));
            w.Command("Empty Recycle Bin",async ()=>await change(true,true));
            if(restoreLast) w.Loaded+=async (s,e)=>{
                foreach(var row in entries.Where(x=>undo.Any(y=>x.Id==y.Id))) grid.SelectedItems.Add(row);
                await change(false,false);
            };
            w.ShowDialog();
        }
    }
}
