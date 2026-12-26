using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Switcher
{
    public sealed class UpdateRelease
    {
        public const string Api = "https://api.github.com/repos/aymanashrafmounir/tymra/releases/latest";
        const string Base = "https://github.com/aymanashrafmounir/tymra/releases/";
        public static readonly Version Current = Version.Parse(typeof(UpdateRelease).Assembly.GetName().Version.ToString(3));
        public Version Version;
        public string Notes, Name, Prefix;
        public long Size;
        public static readonly string[] Proof = { "SHA256SUMS.txt", "SHA256SUMS.txt.sig" };

        public sealed class Metadata
        {
            public bool? draft, prerelease;
            public string tag_name, html_url, body;
            public Asset[] assets;
        }

        public sealed class Asset
        {
            public string name, browser_download_url, state;
            public long size;
        }

        public static string Package(Version version, bool portable)
        {
            return "Tymra-" + (portable ? "Portable-" : "Setup-") + version + "-win-x64." + (portable ? "zip" : "exe");
        }

        public static UpdateRelease Parse(string json, bool portable)
        {
            var data = new JavaScriptSerializer().Deserialize<Metadata>(json);
            var tag = data.tag_name ?? "";
            if (data.draft != false || data.prerelease != false || data.html_url != Base + "tag/" + tag ||
                !Regex.IsMatch(tag, @"\Av?(0|[1-9][0-9]{0,4})(\.(0|[1-9][0-9]{0,4})){2}\z"))
                throw new InvalidDataException("Expected a stable Tymra release.");
            var version = Version.Parse(tag.TrimStart('v'));
            if (version.Major > 65534 || version.Minor > 65534 || version.Build > 65534)
                throw new InvalidDataException();
            if (version <= Current) return null;
            var name = Package(version, portable);
            var prefix = Base + "download/" + tag + "/";
            var result = new UpdateRelease { Version = version, Prefix = prefix, Name = name };
            foreach (string file in Proof.Concat(new[] { name }))
            {
                var asset = data.assets.Single(x => x.name == file);
                if (asset.browser_download_url != prefix + file || asset.state != "uploaded" ||
                    asset.size <= 0 || asset.size > (file == name ? 134217728 : 4096)) throw new InvalidDataException();
                if (file == name) result.Size = asset.size;
            }
            result.Notes = new string((data.body ?? "").Trim().Take(500).ToArray());
            return result;
        }

        public static string Digest(Stream file)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "");
        }

        public void Verify(string folder, Stream package)
        {
            var sums = Read(folder, Proof[0]);
            var signature = Read(folder, Proof[1]);
            using (var rsa = RSA.Create())
            {
                if (String.IsNullOrWhiteSpace(UpdateTrust.PublicKey))
                    throw new InvalidDataException("Signing key unavailable.");
                rsa.FromXmlString(UpdateTrust.PublicKey);
                if (rsa.KeySize < 3072 || !rsa.VerifyData(sums, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("Signature mismatch.");
            }
            if (package.Length != Size) throw new InvalidDataException();
            var expected = Digest(package) + "  " + Name;
            package.Position = 0;
            var lines = Encoding.ASCII.GetString(sums).Split(new[] { '\r','\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length != 2 || lines.Count(x => x == expected) != 1) throw new InvalidDataException("Hash mismatch.");
        }

        static byte[] Read(string folder, string name)
        {
            var path = Path.Combine(folder, name);
            if (new FileInfo(path).Length > 4096) throw new InvalidDataException();
            return File.ReadAllBytes(path);
        }
    }
}
