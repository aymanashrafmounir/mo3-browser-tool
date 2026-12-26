using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Switcher
{
    public sealed class Details
    {
        public Settings Options = new Settings();
        public Reading Last;
        public string BrowserFamily;
        public int BrowserMajor;
        public Protection Guard = new Protection();
        public string Executable;
        public string LinkName,LinkHash,LinkIcon;
        public string Status = "New";
        public string Note = "";
        public bool Favorite;
        public List<string> Folders = new List<string>();
        public List<string> Tags = new List<string>();
    }

    public sealed class Organization
    {
        public List<string> Folders = new List<string>();
        public int Schema;
        public string LastBrowser;
        public string DefaultTemplate;
        public bool AutoShortcut;
        public List<int> Metrics=new List<int>();
        public int MonitorSeconds = 2;
        public int CleanupMode;
        public int ThresholdMB = 512;
        public long LastCleanup;
        public string Theme = "Dark";
        public bool Collapsed;
        public List<int> Hidden = new List<int>();
        public List<int> Order = new List<int>();
        public Dictionary<string, Settings> Templates = new Dictionary<string, Settings>();
        public Dictionary<string, Details> Entries = new Dictionary<string, Details>();
        static string PathName { get { return Path.Combine(Profile.Root, "organization.json"); } }
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16777216 };

        public static Organization Load()
        {
            if (!File.Exists(PathName)) return new Organization();
            return Read(PathName);
        }

        public static Organization Read(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked metadata is blocked.");
            var data = Json.Deserialize<Organization>(File.ReadAllText(path));
            if (data == null || data.Hidden == null || data.Order == null || data.Templates == null || data.Entries == null || data.Folders == null ||
                data.Folders.Any(string.IsNullOrWhiteSpace) ||
                data.Entries.Values.Any(d => d == null || d.Options == null || d.Options.Locks == null || d.Options.Locks.Length != 5 || d.Note == null || d.Tags == null ||
                    d.Folders == null || d.Tags.Any(string.IsNullOrWhiteSpace) ||
                    d.Folders.Any(f => !data.Folders.Contains(f))))
                throw new InvalidDataException("Invalid organization.json");
            foreach (var entry in data.Entries.Values) entry.Guard.Check();
            if (data.Schema > StoreVersion.Current || data.Schema < 0)
                throw new InvalidDataException("This catalog requires a compatible version of Tymra.");
            return data;
        }

        public Details For(Profile profile)
        {
            string id = Path.GetFileName(profile.Folder);
            Details details;
            if (!Entries.TryGetValue(id, out details))
                Entries[id] = details = new Details();
            return details;
        }

        public void Save()
        {
            bool upgrade = Schema < StoreVersion.Current;
            if (upgrade) StoreVersion.Prepare(PathName);
            int old = Schema;
            Schema = StoreVersion.Current;
            string temp = PathName + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, Json.Serialize(this));
                if (upgrade) Read(temp);
                if (File.Exists(PathName)) File.Replace(temp, PathName, PathName + ".bak");
                else File.Move(temp, PathName);
            }
            catch { Schema = old; throw; }
            finally { File.Delete(temp); }
        }
    }
}
