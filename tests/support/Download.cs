using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Switcher;

sealed class Fixture : HttpMessageHandler
{
    public int Status;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        if (request.RequestUri.AbsoluteUri != Chromium.Source) throw new Exception("Unexpected endpoint");
        if (Status == 0) throw new HttpRequestException("offline");
        var response = new HttpResponseMessage((HttpStatusCode)Status);
        response.Content = new ByteArrayContent(new byte[32]);
        return Task.FromResult(response);
    }

    static void Expect(Action test,string reason)
    {
        try { test(); }
        catch (Exception ex)
        {
            if (ex.Message.IndexOf(reason,StringComparison.OrdinalIgnoreCase) >= 0) return;
            throw;
        }
        throw new Exception("Expected " + reason);
    }

    static void Main()
    {
        string dir = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Expect(() => BrowserDownload.CheckSpace(123),"Free");
        var handler = new Fixture();
        using (var client = new HttpClient(handler))
        {
            Action run = () => BrowserDownload.Fetch(client,Path.Combine(dir,"partial"),
                new Progress<string>(),CancellationToken.None).GetAwaiter().GetResult();
            Expect(run,"Secure connection");
            handler.Status = 407;
            Expect(run,"proxy");
            handler.Status = 429;
            Expect(run,"rate limited");
            handler.Status = 404;
            Expect(run,"unavailable");
            handler.Status = 200;
            Expect(run,"incomplete");
            try
            {
                BrowserDownload.Fetch(client,Path.Combine(dir,"canceled"),
                    new Progress<string>(),new CancellationToken(true)).GetAwaiter().GetResult();
                throw new Exception("Cancellation ignored");
            }
            catch (OperationCanceledException) { }
        }
        Console.WriteLine("Space, offline, proxy, rate, unavailable, truncation and cancellation passed.");
    }
}
