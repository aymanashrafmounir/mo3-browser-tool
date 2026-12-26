using System;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class BackupSchedule
    {
        public string Destination,Secret;
        public BackupOptions Options=new BackupOptions();
        public int Days;
        public int Retain=5;
        public long Last,Attempt;
        public int Missing;
        public List<string> History=new List<string>();
        public List<string> Complete=new List<string>();
        public string[] Selection;

        static string PathName {get{return Path.Combine(Profile.Root,"backup-schedule.json");}}
        internal static BackupSchedule Load()
        {
            if(!File.Exists(PathName)) return new BackupSchedule();
            SafeTree.Check(PathName);
            var job=new JavaScriptSerializer().Deserialize<BackupSchedule>(File.ReadAllText(PathName));
            if(job==null || job.Retain<1 || job.Retain>100 || (job.Days!=1 && job.Days!=7 && job.Days!=0))
                throw new IOException("Check backup schedule settings.");
            return job;
        }
        internal void Save()
        {
            Storage.Write(PathName,new JavaScriptSerializer().Serialize(this));
        }
        internal void Configure(string password)
        {
            if(Days==0) Secret=null;
            else
            {
                if(password.Length<12) throw new IOException("Enter a backup password of at least 12 characters.");
                BackupArchive.CheckTarget(Path.Combine(Destination,"schedule.tymra"));
                var bytes=Encoding.UTF8.GetBytes(password);
                try { Secret=Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser)); }
                finally {Array.Clear(bytes,0,bytes.Length);}
            }
            Last=DateTime.UtcNow.Ticks;
            Missing=0;
            Save();
        }
        internal string Password()
        {
            var bytes=ProtectedData.Unprotect(Convert.FromBase64String(Secret),null,DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(bytes); }
            finally {Array.Clear(bytes,0,bytes.Length);}
        }
        internal void Remember(string path,int count,int missing,bool scheduled)
        {
            History.Insert(0,DateTime.Now.ToString("g")+" · "+count+" saved, "+missing+" pending · "+path);
            History=History.Take(100).ToList();
            if(scheduled)
            {
                Missing=missing;
                Attempt=DateTime.UtcNow.Ticks;
                if(missing==0)
                {
                    Last=Attempt;
                    string digest=Hash(path);
                    Complete.Insert(0,Path.GetFileName(path)+"|"+digest);
                    while(Complete.Count>Retain)
                    {
                        var entry=Complete.Last().Split('|');
                        string expired=SafeTree.Child(Destination,entry[0]);
                        if(File.Exists(expired) && entry.Length==2 && entry[0].StartsWith("Tymra-") &&
                            entry[0].EndsWith(".tymra") && Hash(expired)==entry[1]) File.Delete(expired);
                        Complete.RemoveAt(Complete.Count-1);
                    }
                }
            }
            Save();
        }
        static string Hash(string file)
        {
            SafeTree.Check(file);
            using(var input=File.OpenRead(file))
            using(var hash=SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(input));
        }
    }
}
