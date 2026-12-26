using System;
using System.IO;

namespace Switcher
{
    public enum SetupStep
    {
        Discovery, Choice, Validation, Download, Verification, Staging,
        SmokeTest, Ready, Deferred, Canceled, Repair
    }

    public static class SetupJournal
    {
        static string Record { get { return Path.Combine(Profile.Root,"setup.state"); } }
        public static void Save(SetupStep step,string choice)
        {
            Storage.Write(Record,step + "\n" + (choice ?? ""));
        }

        public static string Resume(out SetupStep step)
        {
            step = SetupStep.Discovery;
            if (!File.Exists(Record)) return null;
            var values = File.ReadAllLines(Record);
            if (values.Length == 0 || !Enum.TryParse(values[0],out step))
                throw new IOException("Setup state is unreadable. Reopen Browser to choose again.");
            return values.Length > 1 ? values[1] : null;
        }
    }

    public sealed class StagingLease : IDisposable
    {
        readonly string home;
        readonly string record;
        readonly FileStream lease;
        public readonly string Folder;
        public readonly string Destination;
        public StagingLease(string home)
        {
            this.home = home;
            Directory.CreateDirectory(home);
            Destination = Path.Combine(home,"1782511");
            record = Path.Combine(home,"staging.v1");
            lease = File.Open(Path.Combine(home,"install.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            try
            {
                Recover();
                Folder = Path.Combine(home,"stage-" + Guid.NewGuid().ToString("N"));
                Storage.Write(record,Path.GetFileName(Folder));
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder,".owner"),Path.GetFileName(Folder));
            }
            catch { lease.Dispose(); throw; }
        }

        void Recover()
        {
            if (!File.Exists(record)) return;
            var name = File.ReadAllText(record);
            Guid id;
            if (!name.StartsWith("stage-") || !Guid.TryParseExact(name.Substring(6),"N",out id))
                throw new InvalidDataException("Invalid staging record. Check the browser storage directory.");
            var path = Path.Combine(home,name);
            if (Directory.Exists(path))
            {
                var owner = Path.Combine(path,".owner");
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                    !File.Exists(owner) || File.ReadAllText(owner) != name)
                    throw new IOException("Staging ownership uncertain. Choose a different browser.");
                var backup = Path.Combine(path,"prior");
                if (Directory.Exists(backup))
                {
                    if (!Directory.Exists(Destination)) Directory.Move(backup,Destination);
                    else Directory.Move(backup,path + ".previous");
                }
                Chromium.RemoveOwned(path);
            }
            File.Delete(record);
        }

        public void Activate(string build)
        {
            string backup = Path.Combine(Folder,"prior");
            if (Directory.Exists(Destination))
            {
                if (!File.Exists(Path.Combine(home,"1782511.installed")))
                    throw new IOException("Existing folder is not a managed installation.");
                Directory.Move(Destination,backup);
            }
            try { Directory.Move(build,Destination); }
            catch
            {
                if (Directory.Exists(backup)) Directory.Move(backup,Destination);
                throw;
            }
        }

        public void Dispose()
        {
            try { Recover(); }
            finally { lease.Dispose(); }
        }
    }
}
