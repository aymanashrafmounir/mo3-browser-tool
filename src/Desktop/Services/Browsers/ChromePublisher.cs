using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Switcher
{
    internal static class ChromePublisher
    {
        [StructLayout(LayoutKind.Sequential,CharSet = CharSet.Unicode)]
        struct FileInfo
        {
            public uint Size;
            public string Path;
            public IntPtr File,Subject;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Trust
        {
            public uint Size;
            public IntPtr Callback,Client;
            public uint Ui,Revocation,Choice;
            public IntPtr File;
            public uint Action;
            public IntPtr State,Url;
            public uint Flags,Context;
            public IntPtr SignatureSettings;
        }

        [DllImport("wintrust.dll",ExactSpelling = true)]
        static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref Trust trust);

        public static void Verify(string path,string expected="Google LLC")
        {
            var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            using (var stream = File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                var file = new FileInfo { Size = (uint)Marshal.SizeOf(typeof(FileInfo)),
                    Path = path, File = stream.SafeFileHandle.DangerousGetHandle() };
                var pointer = Marshal.AllocHGlobal((int)file.Size);
                Marshal.StructureToPtr(file,pointer,false);
                var trust = new Trust
                {
                    Size = (uint)Marshal.SizeOf(typeof(Trust)),
                    Ui = 2, Choice = 1, File = pointer, Action = 1
                };
                try
                {
                    if (WinVerifyTrust(new IntPtr(-1),ref action,ref trust) != 0)
                        throw new IOException("Windows could not verify this signature. Repair the browser and retry.");
                    using (var cert = X509Certificate.CreateFromSignedFile(path))
                    using (var publisher = new X509Certificate2(cert))
                    {
                        if (publisher.GetNameInfo(X509NameType.SimpleName,false) != expected ||
                            (expected=="Google LLC" && !publisher.Subject.Contains("O=Google LLC,")))
                            throw new IOException("Unexpected publisher. Expected "+expected+".");
                    }
                }
                finally
                {
                    trust.Action = 2;
                    WinVerifyTrust(new IntPtr(-1),ref action,ref trust);
                    Marshal.DestroyStructure(pointer,typeof(FileInfo));
                    Marshal.FreeHGlobal(pointer);
                }
            }
        }
    }
}
