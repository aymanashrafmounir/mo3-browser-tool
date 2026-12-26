using System;
using System.Linq;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class ProfileEditorViewModel
    {
        readonly Sessions sessions;
        readonly DraftService generator;
        public readonly Profile Editing;
        public readonly List<Settings> Drafts = new List<Settings>();
        readonly System.Collections.Generic.List<string> created=new List<string>();
        public int Completed { get; private set; }
        public string Name;
        public bool Dirty;
        public ProxyRoute[] Routes;
        public bool ChangeRoute,Shortcut;
        public ProfileEditorViewModel(Sessions sessions, Profile editing)
        {
            this.sessions = sessions;
            Shortcut=sessions.Data.AutoShortcut;
            Editing = editing;
            generator = new DraftService(sessions.Data);
        }

        public string DraftName(int i)
        {
            if (Editing==null && (Name.Contains("{number}") || Name.Contains("{date}")))
                return Templates.Number(Name.Trim(),sessions.Profiles.Select(x=>x.Name).Except(created),i);
            return Name.Trim() + (Drafts.Count == 1 ? "" : " " + (i + 1).ToString("00"));
        }

        public void Generate(Settings source, int count, bool random)
        {
            var previous = Drafts.ToArray();
            Drafts.Clear();
            for (int i = 0; i < count; i++)
                Drafts.Add(generator.Generate(source, i, random && i < previous.Length ? previous[i] : null));
        }

        public void Commit(string notes, string status, string tags)
        {
            if (Routes != null && Routes.Length != Drafts.Count)
                throw new InvalidOperationException("Proxy count must match quantity.");
            if (string.IsNullOrWhiteSpace(Name)) throw new InvalidOperationException("Enter a profile name.");
            for (int i = Completed; i < Drafts.Count; i++)
            {
                var draft=Drafts[i];
                if((draft.Browser??BrowserChoice.Family)=="Firefox" &&
                    (draft.Language!="System" || draft.Size!="Default" || draft.Mode==3 || Routes!=null && Routes[i]!=null))
                    throw new InvalidOperationException("Firefox requires System language, Default size, no restore override and no proxy.");
                draft.Arguments();
                Drafts[i].Page();
                string proposed=DraftName(i);
                if (proposed.Length > 48 || sessions.Profiles.Any(p => p != Editing &&
                    p.Name.Equals(proposed,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Check name length or duplicate: " + DraftName(i));
            }
            if (Completed == Drafts.Count) { sessions.Save(); return; }
            for (int i = Completed; i < Drafts.Count; i++)
            {
                var p = Editing ?? Profile.Create(DraftName(i),Routes == null ? null : Routes[i]);
                if (Editing == null) sessions.Profiles.Add(p);
                else p.Rename(DraftName(i));
                var d = sessions.Data.For(p);
                d.Options = Drafts[i].Copy();
                d.Folders = d.Options.Folders.ToList();
                d.Note = notes;
                d.Status = status;
                d.Tags = MainWindow.ParseTags(tags).ToList();
                if (Editing == null)
                {
                    if(Shortcut)
                    {
                        try { ProfileShortcut.Change(p,d,p.Name,null,false); }
                        catch(Exception error) { sessions.Feedback="Shortcut not created. "+error.Message; }
                    }
                    created.Add(p.Name);
                    sessions.Data.LastBrowser=d.Options.Browser;
                    Completed++;
                }
                sessions.Save();
                if (Editing != null)
                {
                    if (ChangeRoute) p.SetProxy(Routes == null ? null : Routes[0]);
                    Completed++;
                }
            }
        }
    }
}