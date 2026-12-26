using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace Switcher
{
    public static class LegacyRoot
    {
        static string Pointer { get { return Path.Combine(Storage.Home,"profiles.location"); } }

        public static void Resolve()
        {
            if (File.Exists(Pointer))
            {
                string path = Canonical(File.ReadAllText(Pointer));
                Inspect(path);
                Storage.Root = path;
            }
        }

        internal static string Canonical(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' ||
                (path[2] != '\\' && path[2] != '/'))
                throw new IOException("Choose a local, absolute Profiles directory.");
            return new DirectoryInfo(path).FullName;
        }

        internal static int Inspect(string path)
        {
            var folder = new DirectoryInfo(Canonical(path));
            if (!folder.Exists || !folder.Name.Equals("Profiles",StringComparison.OrdinalIgnoreCase) ||
                folder.FullName.StartsWith(@"\\"))
                throw new IOException("Locate the original local Profiles folder before reopening Tymra.");
            for (var parent = folder; parent != null; parent = parent.Parent)
                if ((parent.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked profile locations are not supported.");
            var count = folder.GetDirectories().Count(dir =>
            {
                Guid id;
                return Guid.TryParseExact(dir.Name,"N",out id) && File.Exists(Path.Combine(dir.FullName,"name.txt"));
            });
            if (count == 0 && !File.Exists(Path.Combine(path,"organization.json")))
                throw new IOException("No existing profile data found. Select organization.json in the previous Profiles folder.");
            return count;
        }

        public static async System.Threading.Tasks.Task<bool> Review(Window owner)
        {
            var picker = new OpenFileDialog
            {
                Title = "Locate previous Profiles folder · select organization.json or a profile name.txt",
                Filter = "Profile metadata|organization.json;name.txt"
            };
            if (picker.ShowDialog(owner) != true) return false;
            string path = Path.GetDirectoryName(picker.FileName);
            if (Path.GetFileName(picker.FileName).Equals("name.txt",StringComparison.OrdinalIgnoreCase))
                path = Path.GetDirectoryName(path);
            path = Canonical(path);
            if (path.Equals(Profile.Root,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Already using this location.");
            int count = await System.Threading.Tasks.Task.Run(() => Inspect(path));
            string backups = Path.Combine(Storage.Home,"Backups");
            string message = path + "\n\n" + count + " profiles. Tymra will use this original folder in place after restart. " +
                "Metadata backup: " + backups + ". Close the old manager and browsers. Back up browser data separately. " +
                "Remove profiles.location from the Tymra data directory to undo the selection.";
            if (MessageBox.Show(owner,message,"Review existing data",MessageBoxButton.OKCancel,
                MessageBoxImage.Warning,MessageBoxResult.Cancel) != MessageBoxResult.OK) return false;
            await System.Threading.Tasks.Task.Run(() => LegacyBackup.Prepare(path,backups));
            Storage.Write(Pointer,path);
            return true;
        }
    }
}
