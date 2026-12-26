using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Switcher
{
    public static class ProxyCheck
    {
        const string Target="tymra.aymanashraf.me";

        static async Task<byte[]> Read(Stream stream,int count)
        {
            var bytes=new byte[count];
            for (int offset=0;offset<count;)
            {
                int got=await stream.ReadAsync(bytes,offset,count-offset);
                if (got==0) throw new EndOfStreamException();
                offset+=got;
            }
            return bytes;
        }

        static async Task Socks(Stream stream)
        {
            await stream.WriteAsync(new byte[]{5,1,0},0,3);
            if (!(await Read(stream,2)).SequenceEqual(new byte[]{5,0}))
                throw new IOException("SOCKS5 requires anonymous access.");
            byte[] request=new byte[]{5,1,0,3,(byte)Target.Length}.Concat(Encoding.ASCII.GetBytes(Target))
                .Concat(new byte[]{1,187}).ToArray();
            await stream.WriteAsync(request,0,request.Length);
            var header=await Read(stream,4);
            if (header[0]!=5 || header[1]!=0 || header[2]!=0) throw new IOException();
            int length=header[3]==1?4:header[3]==4?16:header[3]==3?(await Read(stream,1))[0]:0;
            if (length==0) throw new IOException();
            await Read(stream,length+2);
        }

        public static async Task<string> Run(ProxyRoute route,CancellationToken cancel)
        {
            var watch=Stopwatch.StartNew();
            using (var client=ProxySession.Client(route))
            using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (timeout.Token.Register(client.Close))
            {
                timeout.CancelAfter(12000);
                try
                {
                    var stream=await ProxySession.Connect(client,route);
                    if (route.Protocol=="socks5") await Socks(stream);
                    else
                    {
                        string request="CONNECT "+Target+":443 HTTP/1.1\r\nHost: "+Target+":443\r\n\r\n";
                        await ProxySession.Send(stream,ProxySession.Request(request,route));
                        string status=(await ProxySession.Header(stream)).Split(' ')[1];
                        if (status=="407") return "Sign-in rejected. Check username and password.";
                        if (status!="200") return "Proxy refused the HTTPS tunnel.";
                    }
                    using (var tls=new SslStream(stream,false))
                    {
                        await tls.AuthenticateAsClientAsync(Target);
                        await ProxySession.Send(tls,"HEAD / HTTP/1.1\r\nHost: "+Target+"\r\nConnection: close\r\n\r\n");
                        if ((await ProxySession.Header(tls)).Split(' ')[1]!="200") return "Test site unavailable.";
                    }
                    return "Connected · "+watch.ElapsedMilliseconds+" ms";
                }
                catch (System.Security.Authentication.AuthenticationException) { return "TLS verification failed. Check the certificate."; }
                catch
                {
                    return cancel.IsCancellationRequested?"Canceled":timeout.IsCancellationRequested?
                        "Timed out. Check proxy address.":"Unavailable. Check protocol, host and port.";
                }
            }
        }
    }
}
