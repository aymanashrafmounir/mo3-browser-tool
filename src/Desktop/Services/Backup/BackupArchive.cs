using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text;

namespace Switcher
{
    public sealed class BackupItem
    {
        public string Id,Name,Endpoint,Auth;
        public bool RequiresLogin;
        public Details Details;
        public override string ToString() { return Name+" · "+BrowserAdapter.Label(Details); }
    }

    public sealed class BackupManifest
    {
        internal byte[] Digest;
        public string Archive=Guid.NewGuid().ToString("N");
        public int Version=1;
        public long Created=DateTime.UtcNow.Ticks;
        public bool Full;
        public long Size;
        public int Missing;
        public List<BackupItem> Items=new List<BackupItem>();
        public Dictionary<string,Settings> Templates;
        public string Theme,DefaultTemplate;
        public List<string> Groups;
        public List<int> Order,Hidden;
    }

    public sealed class BackupOptions
    {
        public bool Full,Credentials,IncludeCache,Templates=true,Preferences=true,Proxies=true;
        public int Pending;
    }

    public static class BackupArchive
    {
        static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer {MaxJsonLength=33554432,RecursionLimit=32};
        }

        internal static void CheckTarget(string destination)
        {
            string dir=Path.GetDirectoryName(Path.GetFullPath(destination));
            SafeTree.Check(dir);
            string root=Path.GetFullPath(Profile.Root).TrimEnd('\\')+"\\";
            if((dir+"\\").StartsWith(root,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a destination outside the profile store.");
        }

        static IEnumerable<string> Files(string dir,string relative,string browser,bool includeCache)
        {
            SafeTree.Check(dir);
            foreach(var f in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                if((f.Attributes&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Linked backup source.");
                string next=Path.Combine(relative,f.Name);
                if(f is DirectoryInfo)
                {
                    if(!includeCache && ProfileStorage.Category(next,browser)!=null) continue;
                    foreach(var entry in Files(f.FullName,next,browser,includeCache)) yield return entry;
                }
                else yield return next;
            }
        }

        public static void Save(string file,string password,Profile[] profiles,Sessions sessions,
            BackupOptions options,CancellationToken token,IProgress<string> progress)
        {
            if(password==null || password.Length<12) throw new IOException("Use a backup password of at least 12 characters.");
            if(profiles.Length==0 || profiles.Distinct().Count()!=profiles.Length) throw new IOException("Choose available profiles.");
            CheckTarget(file);
            if(File.Exists(file)) throw new IOException("Choose a new backup file.");
            var present=ProcessScan.Scan();
            var data=sessions.Data;
            var manifest=new BackupManifest {Full=options.Full,Missing=options.Pending};
            if(options.Templates) { manifest.Templates=data.Templates; manifest.DefaultTemplate=data.DefaultTemplate; }
            if(options.Preferences)
            {
                manifest.Theme=data.Theme;
                manifest.Order=data.Order;
                manifest.Hidden=data.Hidden;
                manifest.Groups=data.Folders;
            }
            var paths=new List<Tuple<string,string>>();
            foreach(var p in profiles)
            {
                token.ThrowIfCancellationRequested();
                if(!sessions.Profiles.Contains(p) || !sessions.CanDelete(p) || present.ContainsKey(p.Data) ||
                    !sessions.Access.Granted(data.For(p).Guard)) throw new IOException("Stop and unlock the selected profiles.");
                string id=SafeTree.Id(Path.GetFileName(p.Folder));
                SafeTree.Check(p.Folder);
                var item=new BackupItem {Id=id,Name=p.Name,Details=Json().Deserialize<Details>(Json().Serialize(data.For(p)))};
                item.Details.Executable=item.Details.LinkName=item.Details.LinkIcon=item.Details.LinkHash=null;
                item.Details.Last=null;
                if(options.Proxies)
                {
                    var route=ProxyRoute.Load(p.Folder);
                    if(route!=null)
                    {
                        item.Endpoint=route.Endpoint;
                        item.RequiresLogin=route.Authenticated;
                        if(options.Credentials) item.Auth=route.Basic;
                    }
                }
                manifest.Items.Add(item);
                if(!options.Full) continue;
                foreach(string name in new[]{"UserData","Cache"})
                {
                    string dir=Path.Combine(p.Folder,name);
                    if(!Directory.Exists(dir) || name=="Cache" && !options.IncludeCache) continue;
                    foreach(string relative in Files(dir,name,BrowserAdapter.Label(item.Details),options.IncludeCache))
                    {
                        token.ThrowIfCancellationRequested();
                        var path=Path.Combine(p.Folder,relative);
                        manifest.Size=checked(manifest.Size+new FileInfo(path).Length);
                        paths.Add(Tuple.Create(id+"\\"+relative,path));
                        if(paths.Count>1000000) throw new IOException("Choose fewer profiles.");
                    }
                }
            }
            string temp=file+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var frames=new EncryptedFrames(output,password,true))
                {
                    using(var metadata=new MemoryStream(Encoding.UTF8.GetBytes(Json().Serialize(manifest))))
                        frames.WriteFile(metadata,token);
                    frames.Write(BitConverter.GetBytes(paths.Count));
                    int index=0;
                    foreach(var path in paths)
                    {
                        token.ThrowIfCancellationRequested();
                        SafeTree.Check(path.Item2);
                        frames.Write(Encoding.UTF8.GetBytes(path.Item1));
                        using(var source=File.OpenRead(path.Item2)) frames.WriteFile(source,token);
                        if(++index%32==0 && progress!=null) progress.Report(index+" / "+paths.Count+" files encrypted");
                    }
                    frames.Write(new byte[]{1},true);
                    output.Flush(true);
                }
                if(progress!=null) progress.Report("Checking encrypted backup…");
                Read(temp,password,token,null,null);
                token.ThrowIfCancellationRequested();
                if(profiles.Any(p=>!sessions.Access.Granted(data.For(p).Guard)))
                    throw new IOException("Access expired. Unlock before retrying the backup.");
                File.Move(temp,file);
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }

        public static BackupManifest Inspect(string file,string password,CancellationToken token)
        {
            return Read(file,password,token,null,null);
        }
        internal static BackupManifest Read(string file,string password,CancellationToken token,
            string expected,Dictionary<string,string> destinations)
        {
            using(var source=File.OpenRead(file))
            using(var frames=new EncryptedFrames(source,password,false))
            {
                BackupManifest manifest;
                using(var data=new MemoryStream())
                {
                    frames.ReadFile(data,33554432,token);
                    var bytes=data.ToArray();
                    manifest=Json().Deserialize<BackupManifest>(Encoding.UTF8.GetString(bytes));
                    using(var hash=System.Security.Cryptography.SHA256.Create())
                        if(manifest!=null) manifest.Digest=hash.ComputeHash(bytes);
                }
                if(manifest==null || manifest.Version!=1 || manifest.Items==null || manifest.Items.Count==0 || manifest.Size<0 ||
                    manifest.Created<0 || manifest.Created>DateTime.MaxValue.Ticks || manifest.Missing<0 ||
                    manifest.Size>Math.Min(1099511627776L,source.Length*2048L) ||
                    expected!=null && expected!=manifest.Archive) throw new InvalidDataException("Unsupported or changed archive.");
                var ids=new HashSet<string>();
                foreach(var entry in manifest.Items)
                {
                    if(!ids.Add(SafeTree.Id(entry.Id)) || String.IsNullOrWhiteSpace(entry.Name) ||
                        entry.Name.Length>48 || entry.Details==null) throw new InvalidDataException();
                    var d=entry.Details;
                    if(d.Guard==null || d.Options==null || d.Folders==null || d.Tags==null || d.Note==null ||
                        d.BrowserMajor<0 || d.Options.Mode < -1 || d.Options.Mode>3 ||
                        d.BrowserFamily!=null && d.Options.Browser!=null && d.BrowserFamily!=d.Options.Browser ||
                        (d.BrowserFamily??d.Options.Browser)!=null &&
                        !BrowserAdapter.All.Any(x=>x.Family==(d.BrowserFamily??d.Options.Browser)))
                        throw new InvalidDataException("Invalid archived profile.");
                    entry.Details.Guard.Check();
                    entry.Details.Options.Page();
                    entry.Details.Options.Arguments();
                }
                var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                byte[] count=frames.Read();
                if(count.Length!=4) throw new InvalidDataException();
                int total=BitConverter.ToInt32(count,0);
                if(total<0 || total>1000000 || !manifest.Full && total>0) throw new InvalidDataException();
                long remaining=manifest.Size;
                for(int i=0;i<total;i++)
                {
                    token.ThrowIfCancellationRequested();
                    byte[] name=frames.Read();
                    if(name.Length>32768) throw new InvalidDataException();
                    string relative=new UTF8Encoding(false,true).GetString(name);
                    var parts=relative.Split('\\');
                    if(parts.Length<3 || parts.Length>128 || !ids.Contains(parts[0]) || !paths.Add(relative) ||
                        (parts[1]!="UserData" && parts[1]!="Cache")) throw new InvalidDataException("Invalid archive path.");
                    string root=null;
                    bool extract=destinations!=null && destinations.TryGetValue(parts[0],out root);
                    string path=parts.Skip(1).Aggregate(root??"",SafeTree.Child);
                    if(!extract) remaining-=frames.ReadFile(Stream.Null,remaining,token);
                    else
                    {
                        string parent=Path.GetDirectoryName(path);
                        Directory.CreateDirectory(parent);
                        SafeTree.Check(parent);
                        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            remaining-=frames.ReadFile(output,remaining,token);
                    }
                }
                if(remaining!=0 || !frames.Read(true).SequenceEqual(new byte[]{1})) throw new InvalidDataException("Incomplete backup.");
                return manifest;
            }
        }
    }
}
