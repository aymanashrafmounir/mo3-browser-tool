using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Switcher
{
    public class BrowserAdapter
    {
        public readonly string Family, Image, DirectoryName, Product, Publisher, Policy;
        protected BrowserAdapter(string family,string image,string folder,string product,string publisher,string policy)
        {
            Family=family;
            Image=image;
            DirectoryName=folder;
            Product=product;
            Publisher=publisher;
            Policy=policy;
        }
        public static readonly BrowserAdapter[] All = {
            new BrowserAdapter("Chrome","chrome.exe",@"Google\Chrome\Application","Google Chrome","Google LLC",@"Google\Chrome"),
            new BrowserAdapter("Chromium","chrome.exe",null,null,null,"Chromium"),
            new BrowserAdapter("Edge","msedge.exe",@"Microsoft\Edge\Application","Microsoft Edge","Microsoft Corporation",@"Microsoft\Edge"),
            new BrowserAdapter("Brave","brave.exe",@"BraveSoftware\Brave-Browser\Application","Brave Browser","Brave Software, Inc.","BraveSoftware\\Brave"),
            new FirefoxAdapter()
        };

        public static BrowserAdapter FromPath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new IOException("Set up the browser before launch.");
            if (path == Chromium.Executable || Chromium.IsStaged(path)) return All[1];
            var adapter = All.FirstOrDefault(x => string.Equals(x.Image,Path.GetFileName(path),StringComparison.OrdinalIgnoreCase));
            if (adapter == null) throw new IOException("Choose a supported browser.");
            return adapter;
        }
        public static string Label(Details d)
        {
            return d.BrowserFamily ?? d.Options.Browser ?? (BrowserChoice.Ready ? BrowserChoice.Family : "Default");
        }
        public IEnumerable<string> Candidates()
        {
            if (Family == "Chromium") { yield return Chromium.Executable; yield break; }
            foreach (string hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})
            {
                var path=Registry.GetValue(hive+@"\Software\Microsoft\Windows\CurrentVersion\App Paths\"+Image,"",null) as string;
                if (path!=null) yield return path.Trim('"');
            }
            foreach (string key in new[]{"ProgramFiles","ProgramFiles(x86)","LOCALAPPDATA"})
            {
                var root=Environment.GetEnvironmentVariable(key);
                if (!String.IsNullOrEmpty(root)) yield return Path.Combine(root,DirectoryName,Image);
            }
        }
        public static string Resolve(Details d)
        {
            var family=d.BrowserFamily ?? d.Options.Browser;
            if (family == null) return BrowserChoice.Require();
            var adapter=All.FirstOrDefault(x => x.Family==family);
            if (adapter==null) throw new IOException("Unknown browser family.");
            string path=BrowserChoice.Ready && BrowserChoice.Family==family ? BrowserChoice.Selected :
                File.Exists(d.Executable) ? d.Executable : adapter.Candidates().FirstOrDefault(File.Exists);
            if (path==null) throw new IOException("Locate "+family+" under Browser settings.");
            BrowserChoice.Validate(path);
            if (FromPath(path)!=adapter) throw new IOException("Browser identity changed.");
            return path;
        }
        public void ValidatePolicy()
        {
            if (Policy==null) return;
            foreach (var hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})
            {
                var key=hive+@"\Software\Policies\"+Policy;
                if (Registry.GetValue(key,"UserDataDir",null)!=null || Registry.GetValue(key,"DiskCacheDir",null)!=null)
                    throw new IOException("Browser policy overrides isolation. Choose another browser.");
            }
        }
        public virtual string Arguments(Profile profile,Settings options,string check,bool existing)
        {
            string args="--user-data-dir=\"" + profile.Data + "\" --disk-cache-dir=\"" + profile.Cache +
                "\" --disk-cache-size=67108864 --no-first-run --no-default-browser-check --disable-background-mode";
            args+=options.Arguments();
            if (check!=null) args+=" "+check;
            return existing ? args : args+StartupPage.Arguments(options,false,false);
        }
        internal static Process StartTest(string path,string args,string root)
        {
            var process=Process.Start(new ProcessStartInfo(path,args) {UseShellExecute=false,CreateNoWindow=true});
            if(FromPath(path).Family!="Firefox") return process;
            process.Dispose();
            System.Threading.Thread.Sleep(1200);
            for(int i=0;i<80;i++)
            {
                int id;
                try { if(!ProcessScan.Scan().TryGetValue(root,out id)) { System.Threading.Thread.Sleep(200); continue; } }
                catch(IOException) { System.Threading.Thread.Sleep(200); continue; }
                {
                    try
                    {
                        var owned=Process.GetProcessById(id);
                        if(owned.MainWindowHandle!=IntPtr.Zero &&
                            String.Equals(owned.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)) return owned;
                        owned.Dispose();
                    }
                    catch(ArgumentException) {}
                }
                System.Threading.Thread.Sleep(200);
            }
            throw new IOException("Firefox test window unavailable.");
        }
        public virtual string Test(string dir,string url)
        {
            return "--disable-extensions --disable-background-networking --user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --disable-background-mode " + url;
        }
    }

    internal sealed class FirefoxAdapter : BrowserAdapter
    {
        public FirefoxAdapter() : base("Firefox","firefox.exe","Mozilla Firefox","Firefox","Mozilla Corporation",null) {}
        public override string Test(string dir,string url) { return "-no-remote -profile \"" + dir + "\" -new-window \""+url+"\""; }
        public override string Arguments(Profile p,Settings settings,string check,bool existing)
        {
            if (existing) throw new IOException("Close Firefox before a new verification or opening pages again.");
            if (settings.Language!="System" || settings.Size!="Default")
                throw new IOException("Choose System language and Default window size for Firefox.");
            return "-no-remote -profile \""+p.Data+"\"" + (check==null ? "" : " -new-window \""+check+"\"") +
                StartupPage.Arguments(settings,true,false);
        }
    }
}
