using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Switcher
{
    internal sealed class RestoreRecord
    {
        public string Id;
        public bool Existed;
    }

    internal sealed class RestoreJournal
    {
        public string Token;
        public bool Complete;
        public byte[] Previous;
        public List<RestoreRecord> Records=new List<RestoreRecord>();
    }

    internal static class RestoreTransaction
    {
        static string FileName { get {return Path.Combine(Profile.Root,"restore-journal.json");} }
        static string Stage(RestoreJournal journal)
        {
            return Path.Combine(Profile.Root,".restore-"+SafeTree.Id(journal.Token));
        }
        static void Write(RestoreJournal journal)
        {
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(journal));
            var sealedBytes=ProtectedData.Protect(bytes,Encoding.UTF8.GetBytes(FileName),DataProtectionScope.CurrentUser);
            Storage.Write(FileName,Convert.ToBase64String(sealedBytes));
        }

        internal static void Recover()
        {
            if(!File.Exists(FileName)) return;
            SafeTree.Check(FileName);
            var bytes=ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(FileName)),
                Encoding.UTF8.GetBytes(FileName),DataProtectionScope.CurrentUser);
            var journal=new JavaScriptSerializer().Deserialize<RestoreJournal>(Encoding.UTF8.GetString(bytes));
            string stage=Stage(journal);
            if(!Directory.Exists(stage)) throw new IOException("Restore staging is missing. Keep your backup and review recovery.");
            SafeTree.Check(stage);
            if(!journal.Complete)
            {
                string prior=Path.Combine(stage,"previous.json");
                SafeTree.Check(prior);
                using(var hash=SHA256.Create())
                    if(!hash.ComputeHash(File.ReadAllBytes(prior)).SequenceEqual(journal.Previous))
                        throw new InvalidDataException("Original catalog changed. Recovery stopped.");
                Organization.Read(prior);
                var active=ProcessScan.Scan();
                foreach(var record in journal.Records)
                {
                    string id=SafeTree.Id(record.Id);
                    string live=Path.Combine(Profile.Root,id);
                    string old=Path.Combine(stage,"old-"+id);
                    string prepared=Path.Combine(stage,id);
                    if(active.ContainsKey(Path.Combine(live,"UserData")))
                        throw new IOException("Close restored profiles before recovery.");
                    if(!Directory.Exists(prepared) && Directory.Exists(live) && (!record.Existed || Directory.Exists(old)))
                    {
                        SafeTree.Check(live);
                        Directory.Move(live,prepared);
                    }
                    if(Directory.Exists(old))
                    {
                        SafeTree.Check(old);
                        Directory.Move(old,live);
                    }
                }
                Storage.Write(Path.Combine(Profile.Root,"organization.json"),File.ReadAllText(prior));
            }
            File.Delete(FileName);
            SafeTree.Remove(stage);
        }

        internal static void Apply(Sessions session,string file,string password,BackupManifest manifest,
            Dictionary<string,string> names,bool replace,bool preferences,CancellationToken token)
        {
            if(File.Exists(FileName)) throw new IOException("Reopen Tymra to finish recovery first.");
            var journal=new RestoreJournal { Token=Guid.NewGuid().ToString("N") };
            string stage=Stage(journal);
            var data=session.Data;
            var destinations=new Dictionary<string,string>();
            var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var oldData=new JavaScriptSerializer {MaxJsonLength=33554432}.Serialize(data);
            var selected=manifest.Items.Where(x=>names.ContainsKey(x.Id)).ToList();
            if(selected.Count==0) throw new IOException("Select profiles to restore.");
            if(new DriveInfo(Path.GetPathRoot(stage)).AvailableFreeSpace<manifest.Size+16777216L)
                throw new IOException("Insufficient free space for a safe restore.");
            if(replace && !manifest.Full) throw new IOException("Restore settings as a new profile to preserve existing browser files.");
            SafeTree.Check(Profile.Root);
            Directory.CreateDirectory(stage);
            SafeTree.Check(stage);
            try
            {
                Storage.Write(Path.Combine(stage,"previous.json"),oldData);
                using(var hash=SHA256.Create()) journal.Previous=hash.ComputeHash(Encoding.UTF8.GetBytes(oldData));
                foreach(var item in selected)
                {
                    string name=names[item.Id];
                    string id=replace?SafeTree.Id(item.Id):Guid.NewGuid().ToString("N");
                    var existing=session.Profiles.SingleOrDefault(x=>Path.GetFileName(x.Folder)==id);
                    if(!session.Access.Granted(item.Details.Guard) || existing!=null &&
                        (!session.CanDelete(existing) || !session.Access.Granted(data.For(existing).Guard)))
                        throw new IOException("Unlock and stop the selected profiles first.");
                    if(String.IsNullOrWhiteSpace(name) || name.Length>48 || !reserved.Add(name) ||
                        session.Profiles.Any(p=>p!=existing && p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Use unique profile names of up to 48 characters.");
                    if(RecycleStore.Reserved(id) || existing==null && Directory.Exists(Path.Combine(Profile.Root,id)))
                        throw new IOException("Identifier reserved. Restore as a new profile.");
                    var path=Path.Combine(stage,id);
                    Directory.CreateDirectory(path);
                    destinations.Add(item.Id,path);
                    journal.Records.Add(new RestoreRecord { Id=id,Existed=existing!=null });
                }
                var verified=BackupArchive.Read(file,password,token,manifest.Archive,destinations);
                if(manifest.Digest==null || !verified.Digest.SequenceEqual(manifest.Digest))
                    throw new IOException("Backup changed. Inspect again.");
                for(int i=0;i<selected.Count;i++)
                {
                    var entry=selected[i];
                    var dir=destinations[entry.Id];
                    Storage.Write(Path.Combine(dir,"name.txt"),names[entry.Id]);
                    ProxyRoute.Restore(dir,entry);
                    SafeTree.Inspect(dir);
                }
                token.ThrowIfCancellationRequested();
                Write(journal);
                var active=ProcessScan.Scan();
                for(int i=0;i<selected.Count;i++)
                {
                    token.ThrowIfCancellationRequested();
                    var record=journal.Records[i];
                    var item=selected[i];
                    string live=Path.Combine(Profile.Root,record.Id);
                    if(!session.Access.Granted(item.Details.Guard) || record.Existed && !session.Access.Granted(data.Entries[record.Id].Guard))
                        throw new IOException("Authorization expired. Unlock and retry.");
                    if(active.ContainsKey(Path.Combine(live,"UserData"))) throw new IOException("Close active browsers before restoring.");
                    if(record.Existed)
                    {
                        SafeTree.Inspect(live);
                        Directory.Move(live,Path.Combine(stage,"old-"+record.Id));
                    }
                    Directory.Move(destinations[item.Id],live);
                    var detail=item.Details;
                    detail.LinkName=detail.LinkHash=detail.LinkIcon=detail.Executable=null;
                    foreach(var group in detail.Folders)
                        if(!data.Folders.Contains(group)) data.Folders.Add(group);
                    data.Entries[record.Id]=detail;
                }
                if(preferences)
                {
                    if(manifest.Templates!=null)
                    {
                        foreach(var t in manifest.Templates)
                        {
                            Templates.Validate(t.Key,t.Value);
                            if(!data.Templates.ContainsKey(t.Key)) data.Templates.Add(t.Key,t.Value);
                        }
                        if(manifest.DefaultTemplate!=null && data.Templates.ContainsKey(manifest.DefaultTemplate))
                            data.DefaultTemplate=manifest.DefaultTemplate;
                    }
                    if(manifest.Groups!=null) data.Folders=data.Folders.Union(manifest.Groups).ToList();
                    if(new[]{"Dark","Light","System"}.Contains(manifest.Theme)) data.Theme=manifest.Theme;
                    if(manifest.Order!=null) data.Order=manifest.Order;
                    if(manifest.Hidden!=null) data.Hidden=manifest.Hidden;
                }
                data.Save();
                var check=Organization.Load();
                foreach(var record in journal.Records)
                    if(!check.Entries.ContainsKey(record.Id) || !File.Exists(Path.Combine(Profile.Root,record.Id,"name.txt")))
                        throw new IOException("Restore verification failed.");
                journal.Complete=true;
                Write(journal);
                Recover();
            }
            catch
            {
                if(File.Exists(FileName))
                {
                    Recover();
                    session.Data=Organization.Load();
                    session.Access.LockAll();
                }
                else if(Directory.Exists(stage)) SafeTree.Remove(stage);
                throw;
            }
        }
    }
}
