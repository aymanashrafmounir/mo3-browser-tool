using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

namespace Switcher
{
    public partial class MainWindow
    {
        readonly DispatcherTimer sampling=new DispatcherTimer();
        Dictionary<Profile,Usage> sample=new Dictionary<Profile,Usage>();
        readonly Dictionary<Profile,StorageUsage> disk=new Dictionary<Profile,StorageUsage>();
        Action renderMonitor;
        bool reading;
        void ConfigureMonitor()
        {
            sampling.Tick+=(s,e)=>ReadUsage();
            Closed+=(s,e)=>sampling.Stop();
            SamplingInterval();
        }
        void SamplingInterval()
        {
            sampling.Stop();
            if(Data.MonitorSeconds==0) return;
            if(renderMonitor==null && Data.Metrics.Count==0) return;
            sampling.Interval=TimeSpan.FromSeconds(Math.Max(1,Data.MonitorSeconds));
            sampling.Start();
        }
        async void ReadUsage()
        {
            if(reading || sessions.Busy || WindowState==WindowState.Minimized || Data.MonitorSeconds==0) return;
            reading=true;
            var targets=sessions.Profiles.Where(p=>p.Pid!=0).ToArray();
            try
            {
                var result=targets.Length==0 ? new Dictionary<Profile,Usage>() :
                    await Task.Run(()=>ResourceSampler.Sample(targets,sample));
                if(!IsLoaded || sessions.Busy || Data.MonitorSeconds==0) return;
                sample=result;
                foreach(var row in model.Rows) row.Metrics(RowUsage(row.Profile));
                if(renderMonitor!=null) renderMonitor();
            }
            catch(Exception error) { sessions.Feedback="Monitor unavailable · "+error.Message; }
            finally {reading=false;}
        }
        Usage RowUsage(Profile p)
        {
            Usage row;
            if(p.Pid==0 || !sample.TryGetValue(p,out row)) row=new Usage {Owner=p,State=p.Pid==0?sessions.State(p):"Unavailable"};
            row.Browser=BrowserAdapter.Label(Data.For(p));
            StorageUsage usage;
            row.Scanned=null;
            row.CacheMiB=row.DiskMiB=null;
            if(disk.TryGetValue(p,out usage) && sessions.Access.Granted(Data.For(p).Guard))
            {
                row.Scanned=usage.Updated.ToLocalTime();
                row.DiskMiB=usage.SizeMiB;
                row.CacheMiB=Math.Round(usage.Groups.Where(x=>x.Key.IndexOf("cache",StringComparison.OrdinalIgnoreCase)>=0)
                    .Sum(x=>x.Value)/1048576d,2);
            }
            return row;
        }
        void MonitorClick(object sender,RoutedEventArgs args)
        {
            if(sessions.Busy) return;
            var w=new ToolWindow(this,"Resource Monitor",1150);
            var options=new DockPanel();
            var rate=new ComboBox {Width=122,ItemsSource=new[]{0,1,2,5,10},SelectedItem=Data.MonitorSeconds};
            ToolWindow.Add(options,rate,Dock.Right);
            var search=new TextBox {Margin=new Thickness(0,0,8,0)};
            options.Children.Add(search);
            System.Windows.Automation.AutomationProperties.SetName(rate,"Refresh interval in seconds");
            System.Windows.Automation.AutomationProperties.SetName(search,"Filter profiles");
            w.Field("Search by name or browser · refresh interval in seconds (0 pauses)",options);
            var active=w.Toggle("Only running profiles",false);
            var summary=ToolWindow.Label("");
            w.Body.Children.Add(summary);
            var grid=w.Field("Profiles · click a column to sort",new DataGrid {Height=248,IsReadOnly=true,
                CanUserSortColumns=true,AutoGenerateColumns=true,SelectionMode=DataGridSelectionMode.Single});
            grid.AutoGeneratingColumn+=(s,e)=>{
                e.Column.MinWidth=82;
                e.Column.Header=e.PropertyName.Replace("MiB"," (MiB)").Replace("CPU","CPU %");
            };
            w.Body.Children.Add(ToolWindow.Label("CPU % of machine · RAM is working set, shared pages can overlap · " +
                "blank = not yet measured · trend shows up to 30 samples. Disk and cache update on scan."));
            renderMonitor=()=>{
                var previous=grid.SelectedItem as Usage;
                var sorts=grid.Items.SortDescriptions.ToArray();
                var all=sessions.Profiles.Select(RowUsage).ToArray();
                var filtered=all.Where(r=>(active.IsChecked!=true || r.Owner.Pid!=0) &&
                    (r.Name+" "+r.Browser).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
                grid.ItemsSource=filtered;
                foreach(var order in sorts) grid.Items.SortDescriptions.Add(order);
                if(previous!=null) grid.SelectedItem=filtered.FirstOrDefault(r=>r.Owner==previous.Owner);
                var top=all.Where(r=>r.RamMiB.HasValue).OrderByDescending(r=>r.RamMiB).FirstOrDefault();
                summary.Text=all.Count(r=>r.Owner.Pid!=0)+" running · "+sample.Count+" measured · "+
                    (top==null?"No live readings":all.Sum(r=>r.RamMiB).Value.ToString("N1")+" MiB · "+
                    (all.Any(r=>r.CPU.HasValue)?all.Sum(r=>r.CPU).Value.ToString("N1")+"% CPU":"sampling CPU")+
                    " · highest RAM: "+top.Name);
            };
            Func<Profile> selected=()=>{
                var selectedRow=grid.SelectedItem as Usage;
                if(selectedRow==null) throw new InvalidOperationException("Select a profile.");
                return selectedRow.Owner;
            };
            rate.SelectionChanged+=(s,e)=>{
                Data.MonitorSeconds=(int)rate.SelectedItem;
                Run(sessions.Save);
                SamplingInterval();
                if(Data.MonitorSeconds==0)
                {
                    sample.Clear();
                    foreach(var row in model.Rows) row.Metrics(RowUsage(row.Profile));
                    renderMonitor();
                }
            };
            search.TextChanged+=(s,e)=>renderMonitor();
            active.Click+=(s,e)=>renderMonitor();
            w.Command("Focus",()=>FocusProfile(selected()));
            w.Command("Stop",()=>sessions.Stop(new[]{selected()}));
            w.Command("Details",()=>{
                var p=selected();
                if(!Allow(p)) return;
                w.Close();
                Views.SelectedIndex=0;
                ResetSearch(null,null);
                current=p;
                UpdateDetails();
                Pane.Visibility=Visibility.Visible;
            });
            w.Command("Scan storage",async ()=>{
                if(sessions.Busy) return;
                sessions.Pause();
                try
                {
                    var results=new Dictionary<Profile,StorageUsage>();
                    var sources=sessions.Profiles.Select(p=>new {Profile=p,Kind=BrowserAdapter.Label(Data.For(p)),
                        Rule=Data.For(p).Guard}).ToArray();
                    await w.Work(token=>{
                        foreach(var source in sources)
                        {
                            token.ThrowIfCancellationRequested();
                            if(!sessions.Access.Granted(source.Rule)) continue;
                            try
                            {
                                results[source.Profile]=ProfileStorage.Scan(source.Profile,source.Kind,token).Summary();
                            }
                            catch(System.IO.IOException) {}
                            catch(UnauthorizedAccessException) {}
                        }
                        return results.Count+" measured · "+(sources.Length-results.Count)+" locked or unavailable. Active sizes are estimates.";
                    },()=>{
                        disk.Clear();
                        foreach(var pair in results) disk.Add(pair.Key,pair.Value);
                        foreach(var row in model.Rows) row.Metrics(RowUsage(row.Profile));
                        renderMonitor();
                    });
                }
                finally { sessions.Resume(); }
            });
            renderMonitor();
            SamplingInterval();
            ReadUsage();
            w.ShowDialog();
            renderMonitor=null;
            SamplingInterval();
        }
    }
}
