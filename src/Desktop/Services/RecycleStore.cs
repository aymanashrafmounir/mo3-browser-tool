using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Threading;

namespace Switcher
{
    public sealed class Recycled
    {
        public string Id,Name;
        public Details Metadata;
        public long Deleted,Expires;
        public string State;
        public long Bytes;
        [ScriptIgnore] public string ProfileName { get { return Name; } }
        [ScriptIgnore] public string Browser { get { return BrowserAdapter.Label(Metadata); } }
        [ScriptIgnore] public string Folders { get { return String.Join(", ",Metadata.Folders); } }
        [ScriptIgnore] public DateTime Removed { get { return new DateTime(Deleted,DateTimeKind.Utc).ToLocalTime(); } }
        [ScriptIgnore] public DateTime Until { get { return new DateTime(Expires,DateTimeKind.Utc).ToLocalTime(); } }
        [ScriptIgnore] public double HoursLeft { get { return Math.Max(0,Math.Ceiling(TimeSpan.FromTicks(Expires-DateTime.UtcNow.Ticks).TotalHours)); } }
        [ScriptIgnore] public double MiB { get { return Math.Round(Bytes/1048576.0,2); } }
        public bool Due(DateTime utc) { return utc.Ticks>=Expires; }
    }

    public static class RecycleStore
    {
        static string Bin { get { return Path.Combine(Profile.Root,"RecycleBin"); } }
        static string FileName(string id) { return Path.Combine(Bin,SafeTree.Id(id)+".json"); }
        static string Folder(string id) { return Path.Combine(Bin,SafeTree.Id(id)); }
        static string Live(string id) { return Path.Combine(Profile.Root,SafeTree.Id(id)); }
        public static bool Reserved(string id) { return File.Exists(FileName(id)) || Directory.Exists(Folder(id)); }
        static void Write(Recycled entry)
        {
            SafeTree.Check(Bin);
            Storage.Write(FileName(entry.Id),new JavaScriptSerializer().Serialize(entry));
        }
        static Recycled Read(string id)
        {
            string file=FileName(id);
            SafeTree.Check(file);
            var item=new JavaScriptSerializer().Deserialize<Recycled>(File.ReadAllText(file));
            if(item==null || item.Metadata==null || item.Id!=id || string.IsNullOrWhiteSpace(item.Name) ||
                item.Deleted<=0 || item.Expires!=new DateTime(item.Deleted,DateTimeKind.Utc).AddHours(168).Ticks)
                throw new InvalidDataException("Recycle Bin entry needs repair.");
            item.Metadata.Guard.Check();
            return item;
        }
        public static Recycled[] List()
        {
            if(!Directory.Exists(Bin)) return new Recycled[0];
            SafeTree.Check(Bin);
            return Directory.GetFiles(Bin,"*.json").Select(path=>Read(Path.GetFileNameWithoutExtension(path))).ToArray();
        }
        static long Size(string dir,CancellationToken token)
        {
            SafeTree.Check(dir);
            long size=0;
            foreach(string file in Directory.EnumerateFiles(dir))
            {
                token.ThrowIfCancellationRequested();
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked file blocked.");
                size+=new FileInfo(file).Length;
            }
            foreach(string child in Directory.EnumerateDirectories(dir)) size+=Size(child,token);
            return size;
        }
        internal static void Move(Profile profile,Details data,CancellationToken token)
        {
            string id=SafeTree.Id(Path.GetFileName(profile.Folder));
            if(Reserved(id) || profile.Pid!=0 || !String.Equals(Live(id),profile.Folder,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Profile unavailable.");
            SafeTree.Check(Profile.Root);
            Directory.CreateDirectory(Bin);
            SafeTree.Check(Bin);
            long size=Size(profile.Folder,token);
            if(ProcessScan.Scan().ContainsKey(profile.Data)) throw new IOException("Close the profile first.");
            var now=DateTime.UtcNow;
            var entry=new Recycled {Id=id,Name=profile.Name,Metadata=data,Bytes=size,
                Deleted=now.Ticks,Expires=now.AddHours(168).Ticks,State="Stored"};
            token.ThrowIfCancellationRequested();
            Write(entry);
            try { Directory.Move(profile.Folder,Folder(id)); }
            catch { if(!Directory.Exists(Folder(id))) File.Delete(FileName(id)); throw; }
        }

        internal static void SaveAttempts(Recycled entry)
        {
            var item=Read(entry.Id);
            if(item.Deleted!=entry.Deleted) throw new IOException("Refresh the Recycle Bin.");
            item.Metadata.Guard=entry.Metadata.Guard;
            Write(item);
        }

        static void FinishRestore(Organization data,Recycled item)
        {
            SafeTree.Check(Path.Combine(Live(item.Id),"name.txt"));
            Storage.Write(Path.Combine(Live(item.Id),"name.txt"),item.Name);
            foreach(var group in item.Metadata.Folders)
                if(!data.Folders.Contains(group)) data.Folders.Add(group);
            data.Entries[item.Id]=item.Metadata;
            data.Save();
            File.Delete(FileName(item.Id));
        }

        internal static void Restore(Organization data,Recycled entry,string name)
        {
            var item=Read(entry.Id);
            if(item.Deleted!=entry.Deleted || item.State!="Stored" || Directory.Exists(Live(item.Id)))
                throw new IOException("Profile ID conflict. Original data has been preserved.");
            if(string.IsNullOrWhiteSpace(name) || name.Length>48 ||
                Profile.Load().Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Choose a unique name of up to 48 characters.");
            SafeTree.Inspect(Folder(item.Id));
            if(ProcessScan.Scan().ContainsKey(Path.Combine(Folder(item.Id),"UserData")))
                throw new IOException("Close this browser before restoring.");
            item.State="Restoring";
            item.Name=name;
            Write(item);
            Directory.Move(Folder(item.Id),Live(item.Id));
            FinishRestore(data,item);
        }

        internal static void Purge(Recycled entry,bool automatic)
        {
            var item=Read(entry.Id);
            if(item.Deleted!=entry.Deleted || (automatic && !item.Due(DateTime.UtcNow)) ||
                item.State=="Restoring" || Directory.Exists(Live(item.Id))) throw new IOException("Entry unavailable.");
            string folder=Folder(item.Id);
            if(Directory.Exists(folder))
            {
                if(ProcessScan.Scan().ContainsKey(Path.Combine(folder,"UserData"))) throw new IOException("Close this browser first.");
                SafeTree.Inspect(folder);
                item.State="Purging";
                Write(item);
                SafeTree.Remove(folder);
            }
            File.Delete(FileName(item.Id));
        }

        internal static void Recover(Organization data)
        {
            foreach(var item in List())
            {
                if(Directory.Exists(Live(item.Id)))
                {
                    if(Directory.Exists(Folder(item.Id))) throw new IOException("Profile ID conflict. Review the Recycle Bin.");
                    if(item.State=="Restoring") FinishRestore(data,item);
                    else if(item.State=="Stored") File.Delete(FileName(item.Id));
                    continue;
                }
                if(item.State=="Restoring") { item.State="Stored"; Write(item); }
                if(data.Entries.Remove(item.Id)) data.Save();
            }
        }
        internal static void Expire()
        {
            foreach(var entry in List().Where(e=>e.Due(DateTime.UtcNow) || e.State=="Purging"))
                Purge(entry,entry.State!="Purging");
        }
    }
}
