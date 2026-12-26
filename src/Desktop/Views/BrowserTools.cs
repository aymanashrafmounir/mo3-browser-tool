using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Diagnostics;

namespace Switcher
{
    public partial class MainWindow
    {
        void ReopenPages(Profile p)
        {
            var data=Data.For(p);
            if(p.Pid==0 || p.Closing) throw new IOException("Start this profile first.");
            if(data.BrowserFamily=="Firefox") throw new IOException("Firefox needs a restart to open startup pages again.");
            var args=StartupPage.Arguments(data.Options,false,true);
            Profile.Refresh(sessions.Profiles);
            if(p.Pid==0 || p.Closing) throw new IOException("The profile is no longer running.");
            using (var process=Process.GetProcessById(p.Pid))
            {
                string path=BrowserAdapter.Resolve(data);
                if(!String.Equals(path,process.MainModule.FileName,StringComparison.OrdinalIgnoreCase) || process.HasExited)
                    throw new IOException("Browser changed. Reopen the profile.");
                using(Process.Start(new ProcessStartInfo(path,"--user-data-dir=\""+p.Data+"\""+args){UseShellExecute=false})) {}
            }
        }

        void QuickProfile(ProxyRoute route,string folder)
        {
            Settings template;
            if (Data.DefaultTemplate==null || !Data.Templates.TryGetValue(Data.DefaultTemplate,out template))
                template=new Settings();
            var options=template.Copy();
            if(folder!=null && !options.Folders.Contains(folder)) options.Folders.Add(folder);
            string name;
            if(String.IsNullOrWhiteSpace(options.Pattern))
            {
                int i=1;
                while(sessions.Profiles.Any(p=>p.Name.Equals("Profile "+i,StringComparison.OrdinalIgnoreCase))) i++;
                name="Profile "+i;
            }
            else name=Templates.Number(options.Pattern,sessions.Profiles.Select(x=>x.Name),0);
            if(route==null && options.ProxyReference!=null) route=ProxyRoute.Parse(options.ProxyReference);
            var vm=new ProfileEditorViewModel(sessions,null) { Name=name };
            vm.Drafts.Add(options);
            if(route!=null) vm.Routes=new[]{route};
            vm.Commit(options.DefaultNote??"","New",options.DefaultTags??"");
            sessions.Feedback=name+" created";
        }
        void SaveAsTemplate(Profile p)
        {
            var name=Prompt("Save as template","",48);
            if(name==null) return;
            if(Data.Templates.Keys.Contains(name,StringComparer.OrdinalIgnoreCase))
                throw new IOException("That template already exists.");
            var options=Templates.Capture(Data.For(p));
            Templates.Validate(name,options);
            Data.Templates.Add(name,options);
            Save();
        }
    }
}
