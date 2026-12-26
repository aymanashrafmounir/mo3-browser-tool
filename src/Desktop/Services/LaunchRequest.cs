using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace Switcher
{
    internal sealed class LaunchRequest : IDisposable
    {
        static string Name
        {
            get
            {
                using(var hash=SHA256.Create())
                    return "Tymra-"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(
                        LegacyBackup.MutexName(Profile.Root)+WindowsIdentity.GetCurrent().User.Value))).Replace("-","");
            }
        }
        internal static string Parse(string[] args)
        {
            if(args.Length==0) return null;
            if(args.Length!=2 || args[0]!="--profile-id") throw new IOException("Expected --profile-id and a profile ID.");
            return SafeTree.Id(args[1]);
        }
        internal static void Send(string id)
        {
            using(var pipe=new NamedPipeClientStream(".",Name,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification))
            {
                pipe.Connect(4000);
                var bytes=Encoding.ASCII.GetBytes(SafeTree.Id(id));
                pipe.Write(bytes,0,bytes.Length);
            }
        }

        readonly NamedPipeServerStream pipe;
        volatile bool closed;
        internal LaunchRequest(Action<string> open)
        {
            var acl=new PipeSecurity();
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
            pipe=new NamedPipeServerStream(Name,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,256,256,acl);
            Task.Run(()=>Listen(open));
        }
        async Task Listen(Action<string> open)
        {
            while(!closed)
            {
                try
                {
                    await Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
                    var bytes=new byte[32];
                    int count=0;
                    while(count<32)
                    {
                        int read=await pipe.ReadAsync(bytes,count,32-count);
                        if(read==0) break;
                        count+=read;
                    }
                    Guid id;
                    if(count==32 && Guid.TryParseExact(Encoding.ASCII.GetString(bytes),"N",out id)) open(id.ToString("N"));
                }
                catch(IOException) {}
                catch(ObjectDisposedException) { return; }
                finally { try { if(!closed && pipe.IsConnected) pipe.Disconnect(); } catch(IOException) {} }
            }
        }
        public void Dispose() { closed=true; pipe.Dispose(); }
    }
}
