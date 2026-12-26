using System;
using System.IO;

namespace Switcher
{
    public static class Storage
    {
        public static readonly string Home = File.Exists(Path.Combine(Path.GetDirectoryName(typeof(Storage).Assembly.Location),"portable.flag"))
            ? Path.GetDirectoryName(typeof(Storage).Assembly.Location) : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tymra");
        public static readonly string Portable = Path.Combine(
            Path.GetDirectoryName(typeof(Storage).Assembly.Location),"Profiles");
        public static string Root = Directory.Exists(Portable) ? Portable : Path.Combine(Home,"Profiles");

        public static void Write(string path,string value)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp,value);
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { File.Delete(temp); }
        }
    }
}
