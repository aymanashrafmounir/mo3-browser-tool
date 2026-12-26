using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

public sealed class UpdateTransport : HttpMessageHandler
{
    public static string Mode, Json, Folder;
    public static int Calls;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        if (Mode == "offline") throw new HttpRequestException();
        if (Mode == "rate") return new HttpResponseMessage((HttpStatusCode)429);
        if (Mode == "server") return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        if (Mode == "slow") await Task.Delay(30000, token);
        var response = new HttpResponseMessage(HttpStatusCode.OK);
        if (request.RequestUri.Host == "api.github.com") response.Content = new StringContent(Json);
        else
        {
            string name = Path.GetFileName(request.RequestUri.AbsolutePath);
            var bytes = File.ReadAllBytes(Path.Combine(Folder, name));
            if (Mode == "cut" && name.StartsWith("Tymra")) Array.Resize(ref bytes, bytes.Length / 2);
            response.Content = new ByteArrayContent(bytes);
        }
        return response;
    }
}
