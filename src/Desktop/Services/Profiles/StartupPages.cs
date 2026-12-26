using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class StartupPage
    {
        public string Address;
        public bool Enabled = true;
        public StartupPage Copy() { return (StartupPage)MemberwiseClone(); }

        public static string Normalize(string value)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 || value.Any(char.IsControl) ||
                value.Contains("\"") || value.Contains("\\") ||
                !Uri.TryCreate(value.Trim(),UriKind.Absolute,out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http") || uri.UserInfo.Length > 0 ||
                uri.Host.Length == 0 || uri.IsUnc)
                throw new InvalidDataException("Use an HTTP or HTTPS address without credentials.");
            return new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
        }

        public static readonly string[] Modes = {"Browser default","Blank page","Open pages","Restore session"};

        public static List<StartupPage> Read(Settings settings)
        {
            var list = settings.Pages == null ? new List<StartupPage>() : settings.Pages.Select(x => x.Copy()).ToList();
            if (list.Count == 0 && !string.IsNullOrWhiteSpace(settings.StartPage))
                list.Add(new StartupPage { Address = settings.StartPage });
            return list;
        }

        public static string Arguments(Settings s, bool firefox, bool explicitOpen)
        {
            if (s.Mode < -1 || s.Mode > 3) throw new InvalidDataException("Unknown startup mode.");
            var list = Read(s);
            if (list.Count > 100) throw new InvalidDataException("Maximum 100 startup pages.");
            var unique = new HashSet<string>(StringComparer.Ordinal);
            string args = "";
            foreach (var page in list)
            {
                string address = Normalize(page.Address);
                if (!unique.Add(address)) throw new InvalidDataException("Remove duplicate startup pages.");
                if (page.Enabled) args += (firefox ? " -new-tab " : " ") + "\"" + address + "\"";
            }
            if (args.Length > 24000) throw new InvalidDataException("Shorten the list of startup pages.");
            if (explicitOpen) return args.Length > 0 ? args : " \"about:blank\"";
            if (s.Mode == 0) return "";
            if (s.Mode == 1) return " \"about:blank\"";
            if (s.Mode == 3)
            {
                if (firefox) throw new InvalidDataException("Use Firefox settings for session restore.");
                return " --restore-last-session";
            }
            if (s.Mode == 2 && args.Length == 0) throw new InvalidDataException("Enable at least one startup page.");
            return args;
        }
    }
}
