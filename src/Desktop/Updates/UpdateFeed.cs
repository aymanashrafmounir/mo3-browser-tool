using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text;

namespace Switcher
{
    public sealed class UpdateFeed
    {
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        public readonly string Folder;
        public readonly bool Portable;

        public UpdateFeed(string root)
        {
            Portable = File.Exists(Path.Combine(root, "portable.flag"));
            string key = UpdateRelease.Digest(new MemoryStream(Encoding.UTF8.GetBytes(root.ToUpperInvariant())));
            Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TymraUpdates", key, Portable ? "portable" : "setup");
        }

        public static void Space(string path, long required)
        {
            if (new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace < required)
                throw new IOException("Not enough free space.");
        }

        public UpdateRelease Pending()
        {
            string path = Path.Combine(Folder, "pending.json");
            if (!File.Exists(path)) return null;
            var result = UpdateRelease.Parse(File.ReadAllText(path), Portable);
            if (result != null)
                using (var file = File.OpenRead(Path.Combine(Folder, result.Name))) result.Verify(Folder, file);
            return result;
        }

        public async Task<string> Check(bool manual, CancellationToken cancel)
        {
            Directory.CreateDirectory(Folder);
            var cache = Path.Combine(Folder, "latest.json");
            if (!manual && File.Exists(cache) && File.GetLastWriteTimeUtc(cache) > DateTime.UtcNow.AddHours(-6)
                && File.GetLastWriteTimeUtc(cache) <= DateTime.UtcNow) return File.ReadAllText(cache);
            using (var buffer = new MemoryStream())
            {
                await Receive(UpdateRelease.Api, buffer, 1048576, null, cancel);
                var json = Encoding.UTF8.GetString(buffer.ToArray());
                UpdateRelease.Parse(json, Portable);
                Storage.Write(cache, json);
                return json;
            }
        }

        public async Task Download(string json, IProgress<int> progress, CancellationToken cancel)
        {
            var release = UpdateRelease.Parse(json, Portable);
            Directory.CreateDirectory(Folder);
            using (File.Open(Path.Combine(Folder, "transfer.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                Space(Folder, release.Size + 1048576);
                string stage = Path.Combine(Folder, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stage);
                try
                {
                    var files = new[] { UpdateRelease.Proof[0], UpdateRelease.Proof[1], release.Name };
                    foreach (var name in files)
                    {
                        bool payload = name == release.Name;
                        using (var file = File.Open(Path.Combine(stage, name), FileMode.CreateNew))
                            await Receive(release.Prefix + name, file, payload ? release.Size : 4096,
                                payload ? progress : null, cancel);
                    }
                    using (var file = File.OpenRead(Path.Combine(stage, release.Name))) release.Verify(stage, file);
                    cancel.ThrowIfCancellationRequested();
                    foreach (var name in files) File.Copy(Path.Combine(stage, name), Path.Combine(Folder, name), true);
                    Storage.Write(Path.Combine(Folder, "pending.json"), json);
                }
                finally { Directory.Delete(stage, true); }
            }
        }

        static async Task Receive(string url, Stream output, long limit, IProgress<int> progress, CancellationToken token)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(progress == null ? TimeSpan.FromSeconds(20) : TimeSpan.FromMinutes(10));
                var cancel = timeout.Token;
                Uri address = new Uri(url);
                for (int hop = 0; hop < 4; hop++)
                {
                    if (address.Scheme != "https" || !address.IsDefaultPort || address.UserInfo != "" ||
                        (hop > 0 && address.Host != "release-assets.githubusercontent.com" &&
                         address.Host != "objects.githubusercontent.com")) throw new InvalidDataException();
                    using (var request = new HttpRequestMessage(HttpMethod.Get, address))
                    {
                        request.Headers.UserAgent.ParseAdd("Tymra/" + UpdateRelease.Current);
                        using (var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel))
                        {
                            if ((int)response.StatusCode == 302 && url != UpdateRelease.Api)
                            {
                                address = response.Headers.Location;
                                continue;
                            }
                            response.EnsureSuccessStatusCode();
                            using (var stream = await response.Content.ReadAsStreamAsync())
                            using (cancel.Register(stream.Dispose))
                            {
                                var buffer = new byte[65536];
                                int count, last = -1;
                                while ((count = await stream.ReadAsync(buffer, 0, buffer.Length, cancel)) > 0)
                                {
                                    if (output.Length + count > limit) throw new InvalidDataException();
                                    output.Write(buffer, 0, count);
                                    int value = (int)(100 * output.Length / limit);
                                    if (progress != null && value != last) progress.Report(value);
                                    last = value;
                                }
                                cancel.ThrowIfCancellationRequested();
                                return;
                            }
                        }
                    }
                }
                throw new InvalidDataException();
            }
        }
    }
}
