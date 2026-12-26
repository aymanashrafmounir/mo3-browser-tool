using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Switcher
{
    internal static class BrowserPeer
    {
        [DllImport("iphlpapi.dll")]
        static extern uint GetExtendedTcpTable(IntPtr table,ref int length,bool sort,int family,int type,int reserved);
        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr handle,int type,[Out] IntPtr[] info,int bytes,out int returned);

        static int Owner(IPEndPoint client,IPEndPoint server)
        {
            int size=0;
            GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,5,0);
            var buffer=Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(buffer,ref size,false,2,5,0)!=0) return 0;
                for (int i=0;i<Marshal.ReadInt32(buffer);i++)
                {
                    int offset=4+24*i;
                    if (Marshal.ReadInt32(buffer,offset)==5 &&
                        Marshal.ReadInt32(buffer,offset+4)==0x0100007f &&
                        Marshal.ReadInt32(buffer,offset+12)==0x0100007f &&
                        (ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(buffer,offset+8))==client.Port &&
                        (ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(buffer,offset+16))==server.Port)
                        return Marshal.ReadInt32(buffer,offset+20);
                }
                return 0;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        public static bool Allowed(Socket socket,Process browser)
        {
            int pid=Owner((IPEndPoint)socket.RemoteEndPoint,(IPEndPoint)socket.LocalEndPoint);
            if (pid<=0 || browser.HasExited) return false;
            if (pid==browser.Id) return true;
            using (var child=Process.GetProcessById(pid))
            {
                var info=new IntPtr[6];
                int length;
                return NtQueryInformationProcess(child.Handle,0,info,6*IntPtr.Size,out length)==0 &&
                    info[5].ToInt32()==browser.Id && child.StartTime>=browser.StartTime &&
                    String.Equals(child.MainModule.FileName,browser.MainModule.FileName,StringComparison.OrdinalIgnoreCase) &&
                    !browser.HasExited;
            }
        }
    }
}
