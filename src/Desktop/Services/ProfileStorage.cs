using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class StorageUsage
    {
        internal Profile Owner;
        internal string Browser;
        internal long Total;
        internal DateTime Updated;
        internal Dictionary<string,long> Groups=new Dictionary<string,long>();
        internal List<string> Paths=new List<string>();
        internal StorageUsage Summary()
        {
            return new StorageUsage {Owner=Owner,Browser=Browser,Updated=Updated,Total=Total,
                Groups=new Dictionary<string,long>(Groups)};
        }
        public string Name { get {return Owner.Name;} }
        public double SizeMiB { get {return Math.Round(Total/1048576d,2);} }
        public double ReclaimMiB { get {return Math.Round(Groups.Values.Sum()/1048576d,2);} }
        public string Categories { get {return String.Join(" · ",Groups.Select(x=>x.Key+" "+(x.Value/1048576d).ToString("0.00")));} }
        public string Result {get;internal set;}
    }

    public static class ProfileStorage
    {
        public static readonly string[] Categories={"Cache","GPU cache","Code cache","Crash reports","Temporary"};
        internal static string Category(string path,string browser)
        {
            if(path=="Cache") return Categories[0];
            if(browser=="Firefox")
            {
                if(path==@"UserData\cache2") return Categories[0];
                if(path==@"UserData\shader-cache") return Categories[1];
                if(path==@"UserData\startupCache") return Categories[2];
                return null;
            }
            switch(path)
            {
                case @"UserData\Default\Cache": return Categories[0];
                case @"UserData\Default\GPUCache":
                case @"UserData\GrShaderCache":
                case @"UserData\ShaderCache": return Categories[1];
                case @"UserData\Default\Code Cache": return Categories[2];
                default: return null;
            }
        }

        internal static string FileGroup(string relative,string family,DateTime changed)
        {
            if(changed>DateTime.UtcNow.AddDays(-30)) return null;
            var dir=Path.GetDirectoryName(relative);
            if((family=="Firefox" && dir==@"UserData\minidumps" ||
                family!="Firefox" && dir==@"UserData\Crashpad\reports") &&
                Path.GetExtension(relative)==".dmp") return Categories[3];
            if(dir==@"UserData\Crashpad\reports" && Path.GetExtension(relative)==".tmp") return Categories[4];
            return null;
        }

        public static StorageUsage Scan(Profile p,string family,CancellationToken token)
        {
            var result=new StorageUsage {Owner=p,Browser=family,Updated=DateTime.UtcNow};
            Walk(p.Folder,"",null,result,token);
            return result;
        }
        static void Walk(string path,string relative,string inherited,StorageUsage result,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            SafeTree.Check(path);
            string group=inherited??Category(relative,result.Browser);
            foreach(var info in new DirectoryInfo(path).EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if((info.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked content blocked.");
                string name=Path.Combine(relative,info.Name);
                if(info is DirectoryInfo) { Walk(info.FullName,name,group,result,token);continue; }
                long size=((FileInfo)info).Length;
                result.Total+=size;
                string label=group??FileGroup(name,result.Browser,info.LastWriteTimeUtc);
                if(label==null) continue;
                if(!result.Groups.ContainsKey(label)) result.Groups[label]=0;
                result.Groups[label]+=size;
                result.Paths.Add(name);
            }
        }

        static string Confirm(string relative,string family,FileInfo file)
        {
            string parent=Path.GetDirectoryName(relative);
            while(!String.IsNullOrEmpty(parent))
            {
                var category=Category(parent,family);
                if(category!=null) return category;
                parent=Path.GetDirectoryName(parent);
            }
            return FileGroup(relative,family,file.LastWriteTimeUtc);
        }
        internal static long Clean(StorageUsage scan,string[] selected,CancellationToken token)
        {
            var p=scan.Owner;
            if(p.Pid!=0 || p.Closing || ProcessScan.Scan().ContainsKey(p.Data)) throw new IOException("Skipped active browser.");
            long total=0;
            int failed=0;
            foreach(var relative in scan.Paths)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var file=new FileInfo(Path.Combine(p.Folder,relative));
                    if(!file.Exists) continue;
                    SafeTree.Check(file.FullName);
                    if(file.LastWriteTimeUtc>scan.Updated || !selected.Contains(Confirm(relative,scan.Browser,file))) continue;
                    long bytes=file.Length;
                    file.Delete();
                    total+=bytes;
                }
                catch(IOException) {failed++;}
                catch(UnauthorizedAccessException) {failed++;}
            }
            scan.Result=total+" bytes removed · "+failed+" unavailable";
            return total;
        }
    }
}
