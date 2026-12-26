using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Switcher
{
    public static class BrowserDownload
    {
        public static void CheckSpace(long free)
        {
            if (free < 2200000000L) throw new IOException("Free at least 2.2 GB and retry.");
        }

        public static async Task Fetch(HttpClient client,string archive,IProgress<string> progress,CancellationToken token)
        {
            try
            {
                using (var response = await client.GetAsync(Chromium.Source,HttpCompletionOption.ResponseHeadersRead,token))
                {
                    if (response.StatusCode == HttpStatusCode.ProxyAuthenticationRequired)
                        throw new IOException("Sign in to your Windows proxy and retry.");
                    if ((int)response.StatusCode == 429)
                        throw new IOException("Download rate limited. Wait before retrying.");
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new IOException("Build unavailable (HTTP " + (int)response.StatusCode + "). Retry later or select Chrome.");
                    using (var input = await response.Content.ReadAsStreamAsync())
                    using (var cancel = token.Register(input.Dispose))
                    using (var output = new FileStream(archive,FileMode.CreateNew))
                    {
                        var buffer = new byte[131072];
                        int n;
                        long bytes = 0;
                        while ((n = await input.ReadAsync(buffer,0,buffer.Length,token)) > 0)
                        {
                            if ((bytes += n) > 503143656) throw new InvalidDataException("Unexpected download size.");
                            output.Write(buffer,0,n);
                            if (bytes % 1000000 < n) progress.Report(bytes/1000000 + " / 503 MB");
                        }
                        token.ThrowIfCancellationRequested();
                        if (bytes != 503143656) throw new InvalidDataException("Download incomplete. Retry the download.");
                    }
                }
            }
            catch (HttpRequestException ex)
            {
                throw new IOException("Secure connection failed. Check your network, proxy and system time.",ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException("Staging denied. Check write access and Windows protection history.",ex);
            }
            catch (Exception)
            {
                token.ThrowIfCancellationRequested();
                throw;
            }
        }
    }
}
