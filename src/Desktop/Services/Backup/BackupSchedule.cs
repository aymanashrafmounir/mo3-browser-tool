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
        public int ConsentVersion;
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
            if(job==null || job.Options==null || job.History==null || job.Complete==null ||
                job.Retain<1 || job.Retain>100 || (job.Days!=1 && job.Days!=7 && job.Days!=0) ||
                job.Last<0 || job.Attempt<0 || job.Missing<0 ||
                job.Selection!=null && (job.Selection.Any(id=>SafeTree.Id(id)!=id) ||
                job.Selection.Distinct().Count()!=job.Selection.Length))
                throw new IOException("Check backup schedule settings.");
            return job;
        }
        internal void Save()
        {
            Storage.Write(PathName,new JavaScriptSerializer().Serialize(this));
        }
        internal bool Due(DateTime now)
        {
            if(Days==0 || ConsentVersion!=1) return false;
            long interval=TimeSpan.TicksPerDay*Days;
            return now.Ticks-Math.Max(Last,Attempt)>=interval;
        }

        byte[] Consent()
        {
            var data=new {Purpose="Tymra scheduled backup",ConsentVersion,Destination,Days,Retain,Selection,
                Options.Full,Options.IncludeCache,Options.Templates,Options.Preferences,Options.Proxies,Options.Credentials};
            return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
        }

        internal void Configure(string password)
        {
            ConsentVersion=1;
            if(Days==0) Secret=null;
            else
            {
                if(password.Length<12) throw new IOException("Enter a backup password of at least 12 characters.");
                if(Selection!=null && Selection.Length==0) throw new IOException("Select profiles for this schedule.");
                if(Options.Credentials && !Options.Proxies) throw new IOException("Select proxy configuration first.");
                if(!Path.IsPathRooted(Destination) || Destination.StartsWith(@"\\"))
                    throw new IOException("Choose an absolute local backup directory.");
                Destination=Path.GetFullPath(Destination);
                BackupArchive.CheckTarget(Path.Combine(Destination,"schedule.tymra"));
                var bytes=Encoding.UTF8.GetBytes(password);
                try { Secret=Convert.ToBase64String(ProtectedData.Protect(bytes,Consent(),DataProtectionScope.CurrentUser)); }
                finally {Array.Clear(bytes,0,bytes.Length);}
            }
            Attempt=0;
            Last=DateTime.UtcNow.Ticks;
            Missing=0;
            Save();
        }
        internal string Password()
        {
            if(Days==0 || ConsentVersion!=1 || String.IsNullOrEmpty(Secret))
                throw new IOException("Review the schedule and save it again before automatic backup.");
            byte[] bytes;
            try { bytes=ProtectedData.Unprotect(Convert.FromBase64String(Secret),Consent(),DataProtectionScope.CurrentUser); }
            catch(CryptographicException)
            {
                throw new IOException("The backup schedule or Windows account changed. Review and save the schedule again.");
            }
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
                    string name=Path.GetFileName(path);
                    var evidence=Encoding.UTF8.GetBytes(Path.GetFullPath(path)+"|"+digest);
                    var proof=ProtectedData.Protect(evidence,null,DataProtectionScope.CurrentUser);
                    Complete.Insert(0,name+"|"+Convert.ToBase64String(proof));
                    while(Complete.Count>Retain)
                    {
                        var entry=Complete.Last().Split('|');
                        if(entry.Length==2 && entry[0].StartsWith("Tymra-") && entry[0].EndsWith(".tymra"))
                            Retire(SafeTree.Child(Destination,entry[0]),entry[1]);
                        Complete.RemoveAt(Complete.Count-1);
                    }
                }
            }
            Save();
        }
        static void Retire(string path,string proof)
        {
            if(!File.Exists(path)) return;
            byte[] recorded;
            try { recorded=ProtectedData.Unprotect(Convert.FromBase64String(proof),null,DataProtectionScope.CurrentUser); }
            catch(CryptographicException) { return; }
            catch(FormatException) { return; }
            var current=Encoding.UTF8.GetBytes(Path.GetFullPath(path)+"|"+Hash(path));
            if(current.SequenceEqual(recorded)) File.Delete(path);
        }

        static string Hash(string file)
        {
            SafeTree.Check(file);
            using(var input=File.OpenRead(file))
            using(var hash=SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(input));
        }
    }
}
