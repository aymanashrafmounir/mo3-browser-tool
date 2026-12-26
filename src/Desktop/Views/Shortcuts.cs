using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow
    {
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr handle,int command);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr handle);
        int focusRequest;
        async void FocusProfile(Profile p)
        {
            try
            {
                if(!Allow(p) || sessions.Busy || p.Closing || p.Pid==0) return;
                int request=++focusRequest;
                int pid=p.Pid;
                sessions.Feedback="Locating browser window · "+p.Name;
                using(var proc=Process.GetProcessById(pid))
                {
                    for(int attempt=0;attempt<20;attempt++)
                    {
                        if(!CanFocus(p,pid,request) || proc.HasExited) return;
                        proc.Refresh();
                        if(proc.MainWindowHandle!=IntPtr.Zero) break;
                        await System.Threading.Tasks.Task.Delay(250);
                    }
                    var active=await System.Threading.Tasks.Task.Run(()=>ProcessScan.Scan());
                    if(!CanFocus(p,pid,request)) return;
                    int owner;
                    if(proc.HasExited || !active.TryGetValue(p.Data,out owner) || owner!=pid)
                        throw new IOException("Cannot confirm browser ownership.");
                    proc.Refresh();
                    var hwnd=proc.MainWindowHandle;
                    if(hwnd==IntPtr.Zero)
                    {
                        sessions.Feedback="Browser is still opening or closing. Retry in a moment.";
                        return;
                    }
                    if(IsIconic(hwnd)) ShowWindow(hwnd,9);
                    SetForegroundWindow(hwnd);
                    sessions.Feedback="Browser already open · "+p.Name;
                    UpdateFeedback();
                }
            }
            catch(Exception error) {sessions.Feedback="Cannot focus browser · "+error.Message;}
        }
        bool CanFocus(Profile p,int pid,int request)
        {
            return request==focusRequest && IsLoaded && !sessions.Busy && !sessions.Exiting && !p.Closing &&
                p.Pid==pid && sessions.Profiles.Contains(p) && sessions.Access.Granted(Data.For(p).Guard);
        }
        internal void OpenRequest(string id)
        {
            if(id==null) return;
            if(!IsEnabled || sessions.Busy || editor!=null) { sessions.Feedback="Finish the current action and try again.";return; }
            Run(()=>{
                var p=sessions.Profiles.FirstOrDefault(x=>Path.GetFileName(x.Folder).Equals(id,StringComparison.OrdinalIgnoreCase));
                if(p==null) throw new IOException("This profile was removed. Check the Recycle Bin.");
                Profile.Refresh(sessions.Profiles);
                if(p.Pid!=0) FocusProfile(p);
                else if(sessions.CanStart(p)) sessions.Start(new[]{p});
                else sessions.Feedback="Profile unavailable or queued. Check browser settings.";
            });
        }
        internal void Shortcuts(Profile[] profiles)
        {
            if(profiles.Length==0 || !profiles.All(x=>Allow(x))) return;
            var first=profiles[0];
            var info=Data.For(first);
            var w=new ToolWindow(this,"Desktop shortcuts",540);
            w.Height=Math.Min(w.Height,440);
            var name=w.Input("Shortcut name",info.LinkName??first.Name,100);
            name.IsEnabled=profiles.Length==1;
            var icon=w.Input("Optional local .ico file",profiles.Length==1?info.LinkIcon:"");
            w.Command("Choose icon",()=>{
                var file=new OpenFileDialog {Filter="Windows icon|*.ico"};
                if(file.ShowDialog(w)==true) icon.Text=file.FileName;
            });
            var auto=w.Toggle("Create a desktop shortcut for new profiles",Data.AutoShortcut);
            w.Body.Children.Add(ToolWindow.Label(profiles.Length+" selected · repair keeps existing names. Unrelated shortcuts are never replaced."));
            Action<bool> apply=remove=>{
                if(remove && !w.Confirm("Remove only the tracked shortcuts?")) return;
                int done=0;
                var errors=new System.Collections.Generic.List<string>();
                foreach(var p in profiles)
                {
                    if(!sessions.Access.Granted(Data.For(p).Guard)) {errors.Add("Unlock again to update shortcuts.");continue;}
                    var detail=Data.For(p);
                    if(remove && detail.LinkName==null) continue;
                    string target=remove ? detail.LinkName : profiles.Length==1 ? name.Text.Trim() : detail.LinkName??p.Name;
                    if(detail.LinkName!=null && detail.LinkName!=target)
                    { errors.Add("Remove the tracked shortcut before renaming it.");continue; }
                    try
                    {
                        ProfileShortcut.Change(p,detail,target,profiles.Length>1 && icon.Text==""?detail.LinkIcon:icon.Text,remove);
                        done++;
                    }
                    catch(Exception error) { errors.Add(error.Message); }
                }
                Data.AutoShortcut=auto.IsChecked==true;
                sessions.Save();
                w.Status.Text=done+" updated. "+String.Join(" ",errors.Distinct());
            };
            w.Command("Create / repair",()=>apply(false),true);
            w.Command("Remove",()=>apply(true));
            w.Command("Save preference",()=>{Data.AutoShortcut=auto.IsChecked==true;sessions.Save();w.Finish();});
            w.ShowDialog();
        }
    }
}
