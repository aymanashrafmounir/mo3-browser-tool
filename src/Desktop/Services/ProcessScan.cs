using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Switcher
{
    public static class ProcessScan
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CommandLineToArgvW(string command, out int count);
        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr pointer);

        internal static string DataArgument(string command)
        {
            int count;
            IntPtr args = CommandLineToArgvW(command, out count);
            if (args == IntPtr.Zero) throw new IOException("Cannot read Chrome arguments.");
            try
            {
                string data = null;
                for (int i = 1; i < count; i++)
                {
                    string arg = Marshal.PtrToStringUni(Marshal.ReadIntPtr(args, i * IntPtr.Size));
                    if (arg=="-contentproc") return null;
                    if (arg.Equals("-profile",StringComparison.OrdinalIgnoreCase) && i+1<count)
                        data=Marshal.PtrToStringUni(Marshal.ReadIntPtr(args,(++i)*IntPtr.Size));
                    if (arg.StartsWith("--type=", StringComparison.Ordinal)) return null;
                    if (arg.StartsWith("--user-data-dir=", StringComparison.OrdinalIgnoreCase))
                        data = arg.Substring(16).TrimEnd('\\');
                }
                return data;
            }
            finally { LocalFree(args); }
        }

        public static Dictionary<string,int> Scan()
        {
            var active = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var current = Process.GetCurrentProcess())
            using (var query = new ManagementObjectSearcher(
                "SELECT ProcessId,CommandLine FROM Win32_Process WHERE (Name='chrome.exe' OR Name='msedge.exe' OR Name='brave.exe' OR Name='firefox.exe') AND SessionId=" + current.SessionId))
            using (var results = query.Get())
            {
                foreach (ManagementObject item in results)
                using (item)
                {
                    string command = item["CommandLine"] as string;
                    if (command == null)
                    {
                        try
                        {
                            using (var process = Process.GetProcessById(Convert.ToInt32(item["ProcessId"])))
                                if (process.HasExited) continue;
                        }
                        catch (ArgumentException) { continue; }
                        throw new IOException("Cannot verify browser processes.");
                    }
                    string path = DataArgument(command);
                    if (path == null || !Path.IsPathRooted(path)) continue;
                    path = Path.GetFullPath(path);
                    if (active.ContainsKey(path)) throw new IOException("Ambiguous browser ownership. Close duplicate sessions.");
                    active[path] = Convert.ToInt32(item["ProcessId"]);
                }
            }
            return active;
        }
    }
}
