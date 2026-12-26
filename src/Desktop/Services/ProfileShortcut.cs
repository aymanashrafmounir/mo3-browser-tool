using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Switcher
{
    public static class ProfileShortcut
    {
        static string Digest(string path)
        {
            using(var hash=SHA256.Create())
            using(var stream=File.OpenRead(path)) return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        static string Link(string name)
        {
            if(String.IsNullOrWhiteSpace(name) || name.Length>100) throw new IOException("Choose a shorter shortcut name.");
            SafeTree.Check(Desktop);
            return SafeTree.Child(Desktop,name.Trim()+".lnk");
        }

        public static void Change(Profile p,Details d,string name,string icon,bool remove)
        {
            string path=Link(name);
            string id=SafeTree.Id(Path.GetFileName(p.Folder));
            string arguments="--profile-id \""+id+"\"";
            bool exists=File.Exists(path);
            if(exists)
            {
                SafeTree.Check(path);
                if(d.LinkName!=name || Digest(path)!=d.LinkHash || !AppShortcut.Matches(path,arguments))
                    throw new IOException("A different or modified shortcut already exists. Choose another name.");
            }
            if(remove)
            {
                if(exists) File.Delete(path);
                d.LinkName=d.LinkIcon=d.LinkHash=null;
                return;
            }
            string exe=typeof(Profile).Assembly.Location;
            if(!String.IsNullOrWhiteSpace(icon))
            {
                if(!File.Exists(icon) || !Path.GetExtension(icon).Equals(".ico",StringComparison.OrdinalIgnoreCase) ||
                    icon.StartsWith(@"\\") || !Path.IsPathRooted(icon)) throw new IOException("Choose a local .ico file.");
                SafeTree.Check(icon);
            }
            string temp=Link("Tymra-"+Guid.NewGuid().ToString("N"));
            try
            {
                AppShortcut.SaveProfile(temp,exe,arguments,String.IsNullOrWhiteSpace(icon)?exe:icon);
                string digest=Digest(temp);
                if(exists)
                {
                    if(Digest(path)!=d.LinkHash) throw new IOException("Shortcut changed.");
                    File.Replace(temp,path,null);
                }
                else File.Move(temp,path);
                d.LinkHash=digest;
                d.LinkIcon=icon;
                d.LinkName=name;
            }
            finally { File.Delete(temp); }
        }
    }
}
