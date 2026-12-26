using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Switcher
{
    public sealed class Settings
    {
        public string Language = "System";
        public string StartPage = "";
        public List<StartupPage> Pages;
        public int Mode = -1;
        public string Browser;
        public string Pattern;
        public string Description;
        public string Color;
        public string DefaultNote;
        public string DefaultTags;
        public string ProxyReference;
        public string[] Extensions;
        public string Size = "Default";
        public string Icon = "Browser";
        public bool[] Locks = { true, true, true, false, false };
        public List<string> Folders = new List<string>();

        public Settings Copy()
        {
            var copy = (Settings)MemberwiseClone();
            if (Pages != null) copy.Pages = Pages.Select(x => x.Copy()).ToList();
            if (Extensions != null) copy.Extensions = Extensions.ToArray();
            copy.Locks = (bool[])Locks.Clone();
            copy.Folders = new List<string>(Folders);
            return copy;
        }

        [ScriptIgnore]
        public string Key
        {
            get
            {
                var text = Language + "|" + Size + "|" + Browser + "|" + Mode + "|" + StartPage;
                return Pages == null ? text : text + string.Join("",Pages.Select(x => "|" + x.Enabled + x.Address));
            }
        }

        public string Arguments()
        {
            string args = "";
            if (Size != "Default")
            {
                var parts = Size.Split('×');
                if (parts.Length != 2 || !parts.All(s => s.All(char.IsDigit) && s.Length > 0 && s.Length <= 4))
                    throw new InvalidDataException("Invalid window size.");
                args += " --window-size=" + string.Join(",", parts);
            }
            if (Language != "System")
            {
                if (!new[] { "en-US", "ar-EG", "fr-FR", "de-DE", "es-ES" }.Contains(Language))
                    throw new InvalidDataException("Invalid language.");
                args += " --lang=" + Language;
            }
            return args;
        }

        public string Page()
        {
            return StartupPage.Arguments(this,Browser == "Firefox",false);
        }
    }

    public sealed class Reading
    {
        public string Key;
        public string Browser;
        public DateTime Time;
        public string[] Values;
    }

    public sealed class Probe : IDisposable
    {
        readonly TcpListener server = new TcpListener(IPAddress.Loopback, 0);
        readonly string token = "/" + Guid.NewGuid().ToString("N");
        public string Url { get; private set; }
        public Task<Reading> Result { get; private set; }

        const string Html = @"<!doctype html><meta charset=utf-8><title>Tymra · Local check</title>
<style>body{font:16px Segoe UI;background:#0c0c0e;color:#f5f5f5;margin:8vw}b{display:block;max-width:540px;padding:24px;border:1px solid #29292d;border-radius:12px;background:#19191c;color:#32d9a3}</style>
<b id=message>Checking this profile…</b>
<script>
(async()=>{
const hints=navigator.userAgentData;
let arch='',gpu='';
try{arch=(await hints.getHighEntropyValues(['architecture'])).architecture}catch{}
try{const gl=document.createElement('canvas').getContext('webgl');
const ext=gl.getExtension('WEBGL_debug_renderer_info');
if(ext)gpu=gl.getParameter(ext.UNMASKED_RENDERER_WEBGL)}catch{}
const values=[hints?.platform||navigator.platform,gpu, navigator.language,
outerWidth+'×'+outerHeight,Intl.DateTimeFormat().resolvedOptions().timeZone,
arch||'',innerWidth+'×'+innerHeight];
const body=JSON.stringify(values).replace(/[^\x00-\x7f]/g,c=>'\\u'+c.charCodeAt(0).toString(16).padStart(4,'0'));
const response=await fetch(location.pathname+'/result',{method:'POST',body});
document.getElementById('message').textContent=response.ok?'Check complete. You can close this tab.':'Check failed.';
})().catch(()=>document.getElementById('message').textContent='Check interrupted. Retry in Tymra.')
</script>";

        public Probe(string key)
        {
            server.Start();
            Url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + token;
            Result = Task.Run(() => Read(key));
        }

        Reading Read(string key)
        {
            var clock = Stopwatch.StartNew();
            try
            {
                while (clock.Elapsed.TotalSeconds < 35)
                {
                    if (!server.Pending()) { System.Threading.Thread.Sleep(75); continue; }
                    using (var client = server.AcceptTcpClient())
                    using (var stream = client.GetStream())
                    {
                        stream.ReadTimeout = 2000;
                        try
                        {
                            var reader = new StreamReader(stream, Encoding.UTF8);
                            string request = reader.ReadLine();
                            int length = 0;
                            string line;
                            while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                    int.TryParse(line.Substring(15), out length);
                            if (request == "GET " + token + " HTTP/1.1")
                                Reply(stream, Html);
                            else if (request == "POST " + token + "/result HTTP/1.1" && length > 0 && length < 4096)
                            {
                                var buffer = new char[length];
                                int size = reader.ReadBlock(buffer, 0, length);
                                var values = new JavaScriptSerializer().Deserialize<string[]>(new string(buffer, 0, size));
                                if (values == null || values.Length != 7 || values.Any(v => v == null || v.Length > 512))
                                    continue;
                                Reply(stream, "OK");
                                return new Reading { Key = key, Time = DateTime.Now, Values = values };
                            }
                        }
                        catch (IOException) { }
                        catch (ArgumentException) { }
                    }
                }
                return null;
            }
            finally { server.Stop(); }
        }

        static void Reply(Stream stream, string html)
        {
            var bytes = Encoding.UTF8.GetBytes(html);
            var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n" +
                "Cache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\nContent-Length: " +
                bytes.Length + "\r\n\r\n");
            stream.Write(header, 0, header.Length);
            stream.Write(bytes, 0, bytes.Length);
        }

        public void Dispose() { server.Stop(); }
    }
}
