using System;
using System.Linq;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace Switcher
{
    internal sealed class ProxySession : IDisposable
    {
        readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly ProxyRoute route;
        readonly Action<string> report;
        Process browser;
        int closed;

        public ProxySession(ProxyRoute value,Action<string> error)
        {
            route=value;
            report=error;
            listener.ExclusiveAddressUse=true;
            listener.Start(64);
        }

        public string Endpoint { get { return "http://" + listener.LocalEndpoint; } }

        public void Attach(Process process)
        {
            browser=process;
            browser.Exited+=OnExit;
            browser.EnableRaisingEvents=true;
            Accept();
        }

        void OnExit(object sender,EventArgs args) { Dispose(); }

        async void Accept()
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    StartClient(client);
                }
            }
            catch { if (!stop.IsCancellationRequested) report("Proxy listener stopped. Restart this profile."); }
        }

        void StartClient(TcpClient client)
        {
            Task.Run(()=>Serve(client));
        }

        internal static TcpClient Client(ProxyRoute route)
        {
            return new TcpClient(route.Host.StartsWith("[") ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork);
        }

        internal static async Task<Stream> Connect(TcpClient upstream,ProxyRoute route)
        {
            var host=route.Host.Trim('[',']');
            if (route.Host.StartsWith("["))
                await upstream.ConnectAsync(IPAddress.Parse(host),route.Port).ConfigureAwait(false);
            else await upstream.ConnectAsync(host,route.Port).ConfigureAwait(false);
            if (route.Protocol!="https") return upstream.GetStream();
            var tls=new SslStream(upstream.GetStream(),false);
            await tls.AuthenticateAsClientAsync(host).ConfigureAwait(false);
            return tls;
        }

        internal static async Task<string> Header(Stream stream)
        {
            var bytes=new byte[65536];
            for (int i=0;i<bytes.Length;i++)
            {
                if (await stream.ReadAsync(bytes,i,1).ConfigureAwait(false)==0) throw new EndOfStreamException();
                if (i>=3 && bytes[i-3]==13 && bytes[i-2]==10 && bytes[i-1]==13 && bytes[i]==10)
                    return Encoding.GetEncoding(28591).GetString(bytes,0,i+1);
            }
            throw new InvalidDataException();
        }

        internal static Task Send(Stream target,string text)
        {
            byte[] bytes=Encoding.GetEncoding(28591).GetBytes(text);
            return target.WriteAsync(bytes,0,bytes.Length);
        }

        internal static string Request(string header,ProxyRoute route)
        {
            var lines=header.Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
            bool tunnel=lines[0].StartsWith("CONNECT ",StringComparison.Ordinal);
            var kept=lines.Skip(1).Where(l=>!l.StartsWith("Proxy-",StringComparison.OrdinalIgnoreCase)
                && !l.StartsWith("Connection:",StringComparison.OrdinalIgnoreCase));
            return lines[0]+"\r\n"+String.Join("\r\n",kept)+"\r\n"+
                (route.Authenticated ? "Proxy-Authorization: Basic "+route.Basic+"\r\n":"")+
                (tunnel?"":"Connection: close\r\n")+"\r\n";
        }

        async Task Serve(TcpClient client)
        {
            using (client)
            using (var upstream=Client(route))
            using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            using (timeout.Token.Register(()=>{ client.Close(); upstream.Close(); }))
            {
                bool authorized=false;
                try
                {
                    timeout.CancelAfter(30000);
                    if (!BrowserPeer.Allowed(client.Client,browser)) return;
                    var local=client.GetStream();
                    string header=await Header(local);
                    authorized=true;
                    var remote=await Connect(upstream,route);
                    await Send(remote,Request(header,route));
                    bool tunnel=header.StartsWith("CONNECT ",StringComparison.Ordinal);
                    Task upload=tunnel?null:local.CopyToAsync(remote);
                    string response=await Header(remote);
                    if (response.Split(' ')[1]=="407")
                    {
                        report("Proxy sign-in rejected. Replace the username or password.");
                        await Send(local,"HTTP/1.1 502 Bad Gateway\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
                        return;
                    }
                    await Send(local,response);
                    if (tunnel && response.Split(' ')[1]!="200")
                    {
                        report("Proxy refused this connection. Check the address and access rules.");
                        return;
                    }
                    timeout.CancelAfter(Timeout.Infinite);
                    var download=remote.CopyToAsync(local);
                    if (tunnel) await Task.WhenAny(download,local.CopyToAsync(remote));
                    else await Task.WhenAny(download,upload);
                }
                catch
                {
                    if (!stop.IsCancellationRequested && authorized)
                        report(timeout.IsCancellationRequested?"Proxy timed out. Check its address.":"Proxy unavailable. Check the endpoint and certificate.");
                }
            }
        }

        internal static string Feedback(System.Collections.Generic.IEnumerable<Profile> profiles,string fallback)
        {
            foreach (var profile in profiles)
            {
                var error=profile.ProxyError;
                if (error==null) continue;
                profile.ProxyError=null;
                return profile.Name+" · "+error;
            }
            return fallback;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed,1)!=0) return;
            stop.Cancel();
            listener.Stop();
            if (browser!=null) browser.Exited-=OnExit;
        }
    }
}
