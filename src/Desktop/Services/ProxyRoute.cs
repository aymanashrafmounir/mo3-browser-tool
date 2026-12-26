using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Switcher
{
    public sealed class ProxyRoute
    {
        public string Protocol { get; private set; }
        public string Host { get; private set; }
        public int Port { get; private set; }
        internal string Basic { get; private set; }
        public bool Authenticated { get { return Basic != null; } }
        public string Endpoint { get { return Protocol + "://" + Host + ":" + Port; } }
        public override string ToString() { return Endpoint + (Authenticated ? "  ••••" : ""); }

        static string Decode(string input)
        {
            if (Regex.IsMatch(input,@"%(?![0-9a-fA-F]{2})")) throw Error("Invalid percent escape.");
            string value;
            try
            {
                value=Regex.Replace(input,@"(?:%[0-9A-Fa-f]{2})+",match=>{
                    var bytes=new byte[match.Length/3];
                    for(int i=0;i<bytes.Length;i++)
                        bytes[i]=Convert.ToByte(match.Value.Substring(i*3+1,2),16);
                    return new UTF8Encoding(false,true).GetString(bytes);
                });
            }
            catch (DecoderFallbackException) { throw Error("Invalid UTF-8 credential encoding."); }
            if (value.Any(char.IsControl)) throw Error("Control character in credentials.");
            return value;
        }

        static FormatException Error(string reason) { return new FormatException(reason); }
        public static ProxyRoute Parse(string line)
        {
            if (String.IsNullOrEmpty(line) || line.Length > 2048 || line.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
                throw Error("Use one endpoint without spaces or controls.");
            var match = Regex.Match(line,@"\A(?:(https?|socks5)://)?(?:([^@/?#\\]+)@)?(\[[0-9a-f:.]+\]|[a-z0-9.-]+):([0-9]{1,5})(?::([^:@/?#\\]+):([^@/?#\\]+))?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success) throw Error("Expected host:port or a proxy URL without paths.");
            var g = match.Groups;
            string host = g[3].Value.ToLowerInvariant();
            IPAddress address;
            if (host.StartsWith("[") || Regex.IsMatch(host,@"^[0-9.]+$"))
            {
                if (!IPAddress.TryParse(host,out address) || (!host.StartsWith("[") && address.ToString()!=host))
                    throw Error("Invalid IP address.");
            }
            else if (host.Length > 253 || IPAddress.TryParse(host,out address) ||
                host.Split('.').Any(l => !Regex.IsMatch(l,@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$")))
                throw Error("Invalid DNS name.");
            int port = int.Parse(g[4].Value);
            if (port < 1 || port > 65535) throw Error("Port must be 1–65535.");
            var result = new ProxyRoute { Protocol=g[1].Success?g[1].Value.ToLowerInvariant():"http", Host=host, Port=port };
            if (g[2].Success && (!g[1].Success || g[5].Success)) throw Error("Ambiguous credentials.");
            if (!g[2].Success && !g[5].Success) return result;
            if (result.Protocol=="socks5") throw Error("SOCKS5 authentication is unsupported.");
            string[] pair = g[2].Success ? g[2].Value.Split(new[]{':'},2).Select(Decode).ToArray()
                : new[]{g[5].Value,g[6].Value};
            if (pair.Length!=2 || pair.Any(String.IsNullOrEmpty) || pair[0].Contains(":"))
                throw Error("Provide both username and password.");
            result.Basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(pair[0]+":"+pair[1]));
            return result;
        }

        public ProxyRoute WithProtocol(string protocol)
        {
            var route = Parse(protocol + "://" + Host + ":" + Port);
            if (Authenticated && route.Protocol=="socks5") throw Error("SOCKS5 authentication is unsupported.");
            route.Basic = Basic;
            return route;
        }

        public static ProxyRoute[] Import(string text)
        {
            if (text==null || text.Length>262144) throw Error("Maximum import is 256 KiB.");
            var list = new List<ProxyRoute>();
            int index=0;
            foreach (var line in text.Replace("\r\n","\n").Split('\n'))
            {
                index++;
                if (line.Trim(' ').Length==0) continue;
                try
                {
                    if (list.Count>=100) throw Error("Maximum 100 entries.");
                    list.Add(Parse(line));
                }
                catch (FormatException e) { throw Error("Line " + index + ": " + e.Message); }
            }
            if (list.Count==0) throw Error("No entries.");
            return list.ToArray();
        }

        public static ProxyRoute[] FromFile(string path)
        {
            using (var input = File.OpenRead(path))
            {
                if (input.Length>262144) throw Error("Maximum import is 256 KiB.");
                using (var reader = new StreamReader(input,new UTF8Encoding(true,true),false))
                    return Import(reader.ReadToEnd());
            }
        }

        internal static void Save(string dir,ProxyRoute route)
        {
            string file=Path.Combine(dir,"proxy.dat");
            string temp=file+"."+Guid.NewGuid().ToString("N");
            if (route==null) { File.Delete(file); File.Delete(Path.Combine(dir,"proxy.pending")); return; }
            try
            {
                byte[] bytes=Encoding.UTF8.GetBytes(route.Endpoint+"\n"+route.Basic);
                File.WriteAllBytes(temp,ProtectedData.Protect(bytes,Encoding.UTF8.GetBytes(Path.GetFileName(dir)),DataProtectionScope.CurrentUser));
                if (File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
                File.Delete(Path.Combine(dir,"proxy.pending"));
            }
            finally { File.Delete(temp); }
        }

        internal static void Restore(string dir,BackupItem item)
        {
            if(String.IsNullOrWhiteSpace(item.Endpoint)) return;
            var route=Parse(item.Endpoint);
            if(route.Authenticated) throw new InvalidDataException("Invalid proxy backup.");
            if(item.RequiresLogin && item.Auth==null)
            {
                Storage.Write(Path.Combine(dir,"proxy.pending"),route.Endpoint);
                return;
            }
            if(item.Auth!=null)
            {
                string[] pair=Encoding.UTF8.GetString(Convert.FromBase64String(item.Auth)).Split(new[]{':'},2);
                if(pair.Length!=2) throw new InvalidDataException("Invalid proxy credentials.");
                route=Parse(route.Protocol+"://"+Uri.EscapeDataString(pair[0])+":"+Uri.EscapeDataString(pair[1])+
                    "@"+route.Host+":"+route.Port);
            }
            Save(dir,route);
        }

        public static ProxyRoute Load(string dir)
        {
            string file=Path.Combine(dir,"proxy.dat");
            try
            {
                if(File.Exists(Path.Combine(dir,"proxy.pending")))
                    throw new IOException("Re-enter proxy credentials.");
                byte[] bytes;
                try { bytes=File.ReadAllBytes(file); }
                catch (FileNotFoundException) { return null; }
                var value=ProtectedData.Unprotect(bytes,Encoding.UTF8.GetBytes(Path.GetFileName(dir)),DataProtectionScope.CurrentUser);
                var parts=Encoding.UTF8.GetString(value).Split('\n');
                var route=Parse(parts[0]);
                if (parts[1].Length>0) route.Basic=parts[1];
                return route;
            }
            catch { throw new IOException("Cannot unlock proxy. Stop and re-enter the proxy on this Windows account."); }
        }
    }
}
