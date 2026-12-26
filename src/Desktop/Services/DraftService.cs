using System;
using System.Collections.Generic;
using System.Linq;
namespace Switcher
{
    public sealed class DraftService
    {
        public static readonly string[] Icons = { "Browser","Chat","Book","Work","Code","Mail" };
        readonly Organization data;
        public DraftService(Organization data) { this.data = data; }
        public static readonly string[] Sizes = { "Default", "1280×720", "1366×768", "1440×900", "1600×900" };
        public static readonly string[] Languages = { "System", "en-US", "ar-EG", "fr-FR", "de-DE", "es-ES" };
        readonly Random random = new Random();

        public Settings Generate(Settings source, int index, Settings previous)
        {
            var draft = source.Copy();
            Func<string[], string, string, string> pick = (list, start, old) =>
            {
                int at = Math.Max(0, Array.IndexOf(list, old ?? start));
                int step = old == null ? index : random.Next(1, list.Length);
                return list[(at + step) % list.Length];
            };
            bool firefox=(source.Browser??BrowserChoice.Family)=="Firefox";
            if (!firefox && !source.Locks[0]) draft.Language = pick(Languages, source.Language, previous == null ? null : previous.Language);
            if (!source.Locks[1])
            {
                var pages = new[] { source.StartPage, "" }.Distinct().ToArray();
                if (pages.Length > 1) draft.StartPage = pick(pages, source.StartPage, previous == null ? null : previous.StartPage);
            }
            if (!source.Locks[2] && data.Folders.Count > 0)
            {
                var folders = data.Folders.ToArray();
                draft.Folders = new List<string> { folders.Length == 1 ? folders[0] :
                    pick(folders, source.Folders.FirstOrDefault(), previous == null ? null : previous.Folders.FirstOrDefault()) };
            }
            if (!firefox && !source.Locks[3]) draft.Size = pick(Sizes, source.Size, previous == null ? null : previous.Size);
            if (!source.Locks[4]) draft.Icon = pick(Icons, source.Icon, previous == null ? null : previous.Icon);
            return draft;
        }

    }
}
