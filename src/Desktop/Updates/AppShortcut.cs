using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Switcher
{
    internal static class AppShortcut
    {
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr text, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr text, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation(IntPtr text, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        static IShellLinkW Create()
        {
            return (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
        }

        internal static bool Matches(string file,string args)
        {
            var link=Create();
            try
            {
                ((IPersistFile)link).Load(file,0);
                var actual=new StringBuilder(2048);
                link.GetArguments(actual,actual.Capacity);
                return actual.ToString()==args;
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        internal static void SaveProfile(string file,string exe,string args,string icon)
        {
            var link=Create();
            try
            {
                link.SetPath(exe);
                link.SetWorkingDirectory(System.IO.Path.GetDirectoryName(exe));
                link.SetArguments(args);
                link.SetDescription("Tymra browser profile");
                link.SetIconLocation(icon,0);
                ((IPersistFile)link).Save(file,true);
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        internal static string Read(string shortcut)
        {
            var link = Create();
            ((IPersistFile)link).Load(shortcut, 0);
            var path = new StringBuilder(32768);
            link.GetPath(path, path.Capacity, IntPtr.Zero, 0);
            return path.ToString();
        }

        internal static void Save(string shortcut, string exe, string root)
        {
            var link = Create();
            link.SetPath(exe);
            link.SetWorkingDirectory(root);
            ((IPersistFile)link).Save(shortcut, true);
        }
    }
}
