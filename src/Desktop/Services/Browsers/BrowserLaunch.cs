using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Switcher
{
    public static class Compatibility
    {
        public static bool Allows(string prior,int major,string family,int version)
        {
            return (prior == null || prior == family) && version >= major;
        }
    }

    internal sealed class BrowserLaunch
    {
        readonly Organization Data;
        readonly Dictionary<Profile,Probe> checks;
        public BrowserLaunch(Organization data,Dictionary<Profile,Probe> pending)
        {
            Data = data;
            checks = pending;
        }

        public void Launch(Profile p,bool manual)
        {
            if (p.Closing || checks.ContainsKey(p)) return;
            var d = Data.For(p);
            string browser = BrowserAdapter.Resolve(d);
            string product = BrowserAdapter.FromPath(browser).Family;
            int version = System.Diagnostics.FileVersionInfo.GetVersionInfo(browser).FileMajorPart;
            string family = d.BrowserFamily;
            if(family==null && Directory.Exists(p.Data))
                throw new IOException("Unconfirmed browser. Use Confirm previous browser in the profile menu first.");
            if(product=="Firefox" && (d.Options.Language!="System" || d.Options.Size!="Default" || d.Options.Mode==3 ||
                ProxyRoute.Load(p.Folder)!=null))
                throw new IOException("Firefox requires System language, Default size, no restore override and no proxy.");
            if (!Compatibility.Allows(family,d.BrowserMajor,product,version))
                throw new IOException("Incompatible browser. Restore your previous browser or create a new profile.");
            bool updated = d.BrowserMajor != version;
            d.Executable = browser;
            d.Options.Browser = d.BrowserFamily = product;
            d.BrowserMajor = version;
            Data.Save();
            var probe = updated || manual || d.Last == null || d.Last.Browser != browser || d.Last.Key != d.Options.Key ? new Probe(d.Options.Key) : null;
            try
            {
                p.Open(d.Options, probe == null ? null : probe.Url,browser);
                if (probe != null) checks.Add(p, probe);
            }
            catch
            {
                if (probe != null) probe.Dispose();
                throw;
            }
        }

    }
}
