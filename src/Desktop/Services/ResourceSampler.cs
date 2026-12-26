using System;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class Usage
    {
        internal Profile Owner;
        internal double Seconds;
        internal long Bytes;
        internal Dictionary<int,Tuple<long,double>> Times=new Dictionary<int,Tuple<long,double>>();
        internal double Instant;
        internal List<double> History=new List<double>();
        public string Name {get{return Owner.Name;}}
        public string Browser {get;internal set;}
        public string State {get;internal set;}
        public double? CPU {get;internal set;}
        public double? RamMiB {get;internal set;}
        public double? DiskMiB {get;internal set;}
        public double? CacheMiB {get;internal set;}
        public DateTime? Scanned {get;internal set;}
        public int Processes {get;internal set;}
        public TimeSpan? Uptime {get;internal set;}
        public string Trend { get {return String.Concat(History.Select(x=>"▁▂▃▄▅▆▇█"[Math.Min(7,(int)Math.Sqrt(x))]));} }
    }

    internal static class ResourceSampler
    {
        sealed class Node
        {
            public int Id,Parent;
            public string Path;
            public long Born,Ram;
            public double CPU;
        }
        static Dictionary<int,Node> Processes(Dictionary<string,int> active)
        {
            var tree=new Dictionary<int,Node>();
            using(var session=Process.GetCurrentProcess())
            using(var query=new ManagementObjectSearcher(
                "SELECT ProcessId,ParentProcessId,ExecutablePath,CreationDate,CommandLine,"+
                "KernelModeTime,UserModeTime,WorkingSetSize FROM Win32_Process WHERE SessionId="+session.SessionId+
                " AND (Name='chrome.exe' OR Name='firefox.exe' OR Name='msedge.exe' OR Name='brave.exe')"))
            using(var rows=query.Get())
            foreach(ManagementObject item in rows)
            using(item)
            {
                string path=item["ExecutablePath"] as string;
                string created=item["CreationDate"] as string;
                string command=item["CommandLine"] as string;
                int id=Convert.ToInt32(item["ProcessId"]);
                if(command!=null)
                {
                    string data=ProcessScan.DataArgument(command);
                    if(data!=null && System.IO.Path.IsPathRooted(data))
                    {
                        data=System.IO.Path.GetFullPath(data);
                        active[data]=active.ContainsKey(data)?0:id;
                    }
                }
                if(path==null || created==null || item["WorkingSetSize"]==null ||
                    item["KernelModeTime"]==null || item["UserModeTime"]==null) continue;
                tree[id]=new Node {Id=id,Parent=Convert.ToInt32(item["ParentProcessId"]),Path=path,
                    Born=ManagementDateTimeConverter.ToDateTime(created).ToUniversalTime().Ticks,
                    CPU=(Convert.ToDouble(item["KernelModeTime"])+Convert.ToDouble(item["UserModeTime"]))/1e7,
                    Ram=Convert.ToInt64(item["WorkingSetSize"])};
            }
            return tree;
        }
        static int Root(Dictionary<int,Node> tree,Node n,Dictionary<int,Profile> roots)
        {
            for(int depth=0;depth<32;depth++)
            {
                if(roots.ContainsKey(n.Id)) return n.Id;
                Node parent;
                if(!tree.TryGetValue(n.Parent,out parent) || parent.Born>n.Born ||
                    !String.Equals(n.Path,parent.Path,StringComparison.OrdinalIgnoreCase)) return 0;
                n=parent;
            }
            return 0;
        }

        internal static Dictionary<Profile,Usage> Sample(Profile[] profiles,Dictionary<Profile,Usage> prior)
        {
            var sampled=new Dictionary<Profile,Usage>();
            var active=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            var tree=Processes(active);
            var roots=new Dictionary<int,Profile>();
            double now=(double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
            foreach(var p in profiles)
            {
                int pid;
                Node n;
                if(!active.TryGetValue(p.Data,out pid) || !tree.TryGetValue(pid,out n) || p.Pid!=pid) continue;
                roots.Add(pid,p);
                var span=DateTime.UtcNow-new DateTime(n.Born,DateTimeKind.Utc);
                sampled[p]=new Usage {Owner=p, Instant=now, State="Running",
                    Uptime=TimeSpan.FromSeconds(Math.Max(0,(int)span.TotalSeconds))};
            }
            foreach(var node in tree.Values)
            {
                int root=Root(tree,node,roots);
                if(root==0) continue;
                var row=sampled[roots[root]];
                row.Times[node.Id]=Tuple.Create(node.Born,node.CPU);
                row.Processes++;
                row.Bytes+=node.Ram;
            }
            foreach(var pair in sampled)
            {
                Usage last;
                var row=pair.Value;
                row.RamMiB=Math.Round(row.Bytes/1048576d,1);
                if(!prior.TryGetValue(pair.Key,out last) || last.Instant<=0 || now<=last.Instant) continue;
                int matched=0;
                foreach(var process in row.Times)
                {
                    Tuple<long,double> old;
                    if(!last.Times.TryGetValue(process.Key,out old) || old.Item1!=process.Value.Item1) continue;
                    matched++;
                    row.Seconds+=Math.Max(0,process.Value.Item2-old.Item2);
                }
                if(matched==0) continue;
                row.CPU=Math.Round(100*row.Seconds/(now-last.Instant)/Environment.ProcessorCount,2);
                row.History=last.History.Skip(Math.Max(0,last.History.Count-29)).ToList();
                row.History.Add(row.CPU.Value);
            }
            return sampled;
        }
    }
}
