using System;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using Path=System.IO.Path;
using System.Linq;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow
    {
        static string ArchiveName()
        {
            return "Tymra-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".tymra";
        }

        void Backups(object sender,RoutedEventArgs e)
        {
            if(!sessions.Busy) Run(ShowBackups);
        }
        void ShowBackups()
        {
            var schedule=BackupSchedule.Load();
            var w=new ToolWindow(this,"Backup & Restore",810);
            var profiles=w.Field("Profiles · Ctrl or Shift to select",new ListBox {ItemsSource=sessions.Profiles,
                DisplayMemberPath="Name",SelectionMode=SelectionMode.Extended,Height=120});
            bool enabled=schedule.Days>0;
            var saved=schedule.Selection;
            var initial=enabled ? sessions.Profiles.Where(p=>saved!=null && saved.Contains(p.Id)).ToArray() : Selected;
            foreach(var p in initial) profiles.SelectedItems.Add(p);
            var all=w.Toggle("All profiles, including future profiles for schedules",enabled?saved==null:initial.Length==0);
            all.Checked+=(s,e)=>profiles.UnselectAll();
            profiles.SelectionChanged+=(s,e)=>{
                if(profiles.SelectedItems.Count>0) all.IsChecked=false;
            };
            if(enabled && saved!=null && initial.Length!=saved.Length)
                w.Body.Children.Add(ToolWindow.Label("Some scheduled profiles are unavailable. Review selection before saving."));
            var full=w.Toggle("Full backup · includes sensitive browser data and sessions",schedule.Options.Full);
            w.Body.Children.Add(ToolWindow.Label("Otherwise only settings are included. Browser logins and passkeys may remain tied to your device."));
            var cache=w.Toggle("Include disposable cache",enabled && schedule.Options.IncludeCache);
            var templates=w.Toggle("Include templates",!enabled || schedule.Options.Templates);
            var prefs=w.Toggle("Include groups and app preferences",!enabled || schedule.Options.Preferences);
            var proxy=w.Toggle("Include proxy configuration",!enabled || schedule.Options.Proxies);
            var secrets=w.Toggle("Include proxy credentials in the encrypted file",false);
            if(enabled && schedule.Options.Credentials)
                w.Body.Children.Add(ToolWindow.Label("The saved schedule includes proxy logins. Check the box to opt in again when saving."));
            Action syncOptions=()=>{
                secrets.IsEnabled=proxy.IsChecked==true;
                cache.IsEnabled=full.IsChecked==true;
                if(!secrets.IsEnabled) secrets.IsChecked=false;
                if(!cache.IsEnabled) cache.IsChecked=false;
            };
            proxy.Click+=(s,e)=>syncOptions();
            full.Click+=(s,e)=>syncOptions();
            syncOptions();
            var password=Secret(w,"Backup password · at least 12 characters");
            var destination=w.Input("Backup folder",schedule.Destination);
            var interval=w.Field("Schedule · while Tymra is open",new ComboBox {ItemsSource=new[]{"Disabled","Daily","Weekly"},
                SelectedIndex=schedule.Days==0?0:schedule.Days==1?1:2});
            var keep=w.Input("Complete scheduled backups to retain",schedule.Retain.ToString(),3);
            var history=w.Field("Recent backups",new ListBox {Height=90,ItemsSource=schedule.History});
            Func<BackupOptions> config=()=>new BackupOptions { Full=full.IsChecked==true,
                Preferences=prefs.IsChecked==true,Templates=templates.IsChecked==true,IncludeCache=cache.IsChecked==true,
                Credentials=proxy.IsChecked==true && secrets.IsChecked==true,Proxies=proxy.IsChecked==true };
            Func<Profile[]> selected=()=>all.IsChecked==true?sessions.Profiles.ToArray():profiles.SelectedItems.Cast<Profile>().ToArray();
            w.Command("Choose folder",()=>{
                using(var chooser=new System.Windows.Forms.FolderBrowserDialog())
                    if(chooser.ShowDialog()==System.Windows.Forms.DialogResult.OK) destination.Text=chooser.SelectedPath;
            });
            w.Command("Estimate",async ()=>{
                var items=selected();
                if(!items.All(p=>Allow(p))) return;
                var options=config();
                await w.Work(token=>{
                    long total=items.Sum(p=>options.Full?ProfileStorage.Scan(p,BrowserAdapter.Label(Data.For(p)),token).Total:
                        System.Text.Encoding.UTF8.GetByteCount(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(Data.For(p))));
                    return "Approximate source size · "+(total/1048576.0).ToString("N2")+" MiB before compression";
                });
            });
            w.Command("Back up now",async ()=>{
                var options=config();
                if(options.Full && !w.Confirm("This archive can contain private browsing history, passwords and signed-in sessions. Continue?")) return;
                var items=selected();
                if(!items.All(p=>Allow(p,true))) return;
                if(options.Credentials && !w.Confirm("Include proxy usernames and passwords in this encrypted backup?")) return;
                string path=Path.Combine(destination.Text,ArchiveName());
                string secret=password();
                if(!Directory.Exists(destination.Text)) {w.Status.Text="Choose an existing folder.";return;}
                sessions.Pause();
                try
                {
                    var progress=new Progress<string>(s=>w.Status.Text=s);
                    await w.Work(token=>{
                        BackupArchive.Save(path,secret,items,sessions,options,token,progress);
                        schedule.Remember(path,items.Length,0,false);
                        return "Backup verified · "+Path.GetFileName(path);
                    },()=>history.ItemsSource=schedule.History);
                }
                finally {sessions.Resume();}
            },true);
            w.Command("Inspect & restore",()=>InspectBackup(w,password()));
            w.Command("Save schedule",()=>{
                int retention;
                if(!Int32.TryParse(keep.Text,out retention) || retention<1 || retention>100)
                    throw new IOException("Choose retention from 1 to 100.");
                if(interval.SelectedIndex>0 && (!Directory.Exists(destination.Text) || selected().Length==0))
                    throw new IOException("Choose a folder and profiles.");
                var scope=all.IsChecked==true?"All current and future profiles":selected().Length+" selected profiles";
                if(interval.SelectedIndex>0 && !w.Confirm("Protect the password with this Windows account for automatic backups?\n"+
                    scope+" · "+(full.IsChecked==true?"Full browser data":"Settings only")+"\n"+destination.Text+"\n"+
                    (config().Credentials?"Includes proxy usernames and passwords.":"Proxy passwords are excluded."))) return;
                var next=BackupSchedule.Load();
                if(next.Destination!=destination.Text) next.Complete.Clear();
                next.Destination=destination.Text;
                next.Selection=all.IsChecked==true?null:selected().Select(p=>Path.GetFileName(p.Folder)).ToArray();
                next.Options=config();
                next.Days=new[]{0,1,7}[interval.SelectedIndex];
                next.Retain=retention;
                next.Configure(password());
                schedule=next;
                w.Status.Text="Schedule saved.";
            });
            w.Command("Complete pending",async ()=>{
                if(schedule.Missing==0) {w.Status.Text="No pending scheduled backup.";return;}
                w.Close();
                await ScheduledBackup(true);
            });
            if(enabled && schedule.ConsentVersion!=1) w.Status.Text="Automatic backup paused. Review and save this schedule again.";
            else if(schedule.Missing>0) w.Status.Text=schedule.Missing+" profiles pending authentication or closure.";
            w.ShowDialog();
        }
        async void InspectBackup(ToolWindow w,string password)
        {
            var picker=new OpenFileDialog {Filter="Encrypted backup|*.tymra"};
            if(picker.ShowDialog(w)!=true) return;
            BackupManifest archive=null;
            await w.Work(token=>{
                archive=BackupArchive.Inspect(picker.FileName,password,token);
                return "Verified backup.";
            });
            if(archive==null) return;
            var view=new ToolWindow(w,"Restore profiles");
            view.Body.Children.Add(ToolWindow.Label(new DateTime(archive.Created,DateTimeKind.Utc).ToLocalTime().ToString("g")+
                (archive.Full?" · Full backup":" · Settings only")+" · "+archive.Missing+" pending at backup time"));
            var choices=view.Field("Profiles to restore",new ListBox {ItemsSource=archive.Items,SelectionMode=SelectionMode.Extended,Height=190});
            choices.SelectAll();
            var replace=view.Toggle("Replace matching IDs instead of creating new profiles",false);
            replace.IsEnabled=archive.Full;
            var prefs=view.Toggle("Merge templates, groups and restore preferences",false);
            var rename=view.Toggle("Choose names for restored profiles",false);
            view.Body.Children.Add(ToolWindow.Label("Conflicts · "+String.Join(", ",archive.Items.Where(x=>sessions.Profiles.Any(
                p=>p.Name.Equals(x.Name,StringComparison.OrdinalIgnoreCase) || Path.GetFileName(p.Folder)==x.Id)).Select(x=>x.Name))));
            view.Command("Restore",async ()=>{
                bool overwrite=replace.IsChecked==true, include=prefs.IsChecked==true;
                if(overwrite && !view.Confirm("Replace matching local profiles with these archived files?")) return;
                var names=new Dictionary<string,string>();
                foreach(BackupItem item in choices.SelectedItems)
                {
                    var prior=sessions.Profiles.FirstOrDefault(p=>Path.GetFileName(p.Folder)==item.Id);
                    if(!sessions.Access.Allow(item.Details.Guard,item.Name,true) || overwrite && prior!=null && !Allow(prior,true)) return;
                    string name=item.Name;
                    if(rename.IsChecked==true || sessions.Profiles.Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase) && (!overwrite || p!=prior)))
                        name=Prompt("Restore as",name,48);
                    if(name==null) return;
                    names.Add(item.Id,name);
                }
                sessions.Pause();
                bool ok=false;
                try
                {
                    await view.Work(token=>{
                        RestoreTransaction.Apply(sessions,picker.FileName,password,archive,names,overwrite,include,token);
                        return "Restore verified";
                    },()=>ok=true);
                    sessions.Data=Organization.Load();
                    sessions.Access.LockAll();
                    var live=sessions.Profiles.Where(p=>p.Pid!=0).ToDictionary(p=>p.Folder);
                    var refreshed=Profile.Load().Select(p=>live.ContainsKey(p.Folder)?live[p.Folder]:p).ToArray();
                    sessions.Profiles.Clear();
                    sessions.Profiles.AddRange(refreshed);
                    Reload();
                    if(ok) {view.Close();w.Close();sessions.Feedback=names.Count+" restored. Reopen Tymra to refresh all preferences.";}
                }
                catch(Exception ex) {view.Status.Text=ex.Message;}
                finally {sessions.Resume();}
            },true);
            view.ShowDialog();
        }
    }
}
