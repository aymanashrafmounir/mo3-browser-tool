using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Switcher
{
    public class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Notify(string name)
        {
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class ProfileRow : Observable
    {
        readonly Sessions sessions;
        public Profile Profile { get; private set; }
        public void Bind(Profile profile,bool isSelected)
        {
            if (Profile == profile && isSelected == selected) return;
            if(Profile!=profile) CPU=RamMiB=DiskMiB=null;
            Profile = profile;
            selected = isSelected;
            Update(true);
        }
        public Details Data { get { return sessions.Data.For(Profile); } }
        public string Name { get { return (Data.Guard.Mode!=0 ? "🔒 " : "")+Profile.Name; } }
        public string Icon
        {
            get
            {
                int index = Array.IndexOf(DraftService.Icons,Data.Options.Icon);
                return new[] { "\uE774","\uE8F2","\uE736","\uE821","\uE943","\uE715" }[Math.Max(0,index)];
            }
        }
        public string Folders { get { return string.Join(", ", Data.Folders); } }
        public string Tags { get { return string.Join(", ", Data.Tags); } }
        public string Status { get { return Data.Status; } }
        public string Note { get { return !sessions.Access.Granted(Data.Guard)?"Locked":Data.Note.Length == 0 ? "Add note" : Data.Note; } }
        public double? CPU { get;private set; }
        public double? RamMiB { get;private set; }
        public double? DiskMiB { get;private set; }
        public void Metrics(Usage row)
        {
            CPU=row.CPU;
            RamMiB=row.RamMiB;
            DiskMiB=row.DiskMiB;
            Notify("CPU");
            Notify("RamMiB");
            Notify("DiskMiB");
        }
        public string BrowserName { get { return BrowserAdapter.Label(Data); } }
        public string BrowserState { get { return BrowserAdapter.Label(Data)+" · "+State; } }
        public string State { get { return sessions.DisplayState(Profile); } }
        public string Action { get { return State == "Closed" ? "▷  Start" : State == "Running" ? "Stop" : State.StartsWith("Queued") ? "Cancel" : "Wait"; } }
        public bool Enabled { get { return sessions.CanStart(Profile) || State.StartsWith("Queued") || State == "Running"; } }
        public string Star { get { return Data.Favorite ? "★" : "☆"; } }
        static Brush Color(string key) { return (Brush)Application.Current.FindResource(key); }
        public Brush StarColor { get { return Data.Favorite ? Brushes.Goldenrod : Color("Muted"); } }
        public Brush ActionColor { get { return State == "Closed" ? Color("Green") : Color("Danger"); } }
        public Brush ActionBackground { get { return Color(State == "Closed" ? "Mint" : "Hover"); } }
        public Brush StatusColor { get { return Color(Status == "Ready" ? "Green" : Status == "Working" ? "Focus" : "Muted"); } }
        public Brush StatusBackground { get { return Color(Status == "Ready" ? "Mint" : "Hover"); } }
        bool selected;
        public bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                Notify("Selected");
                selectionChanged();
            }
        }

        readonly Action selectionChanged;
        string previous;
        bool previouslyEnabled, previouslyGranted;
        public ProfileRow(Sessions sessions, Profile profile, Action selectionChanged)
        {
            this.sessions = sessions;
            Profile = profile;
            this.selectionChanged = selectionChanged;
        }

        public void Update(bool force)
        {
            var state=State;
            bool enabled=Enabled, granted=sessions.Access.Granted(Data.Guard);
            if(Profile.Pid==0) CPU=RamMiB=null;
            if(!granted) DiskMiB=null;
            if(force || previous!=state || previouslyEnabled!=enabled || previouslyGranted!=granted) Notify("");
            previous=state;
            previouslyEnabled=enabled;
            previouslyGranted=granted;
        }
    }

    public sealed class ProfilesViewModel : Observable
    {
        public string Browser;
        public readonly Sessions Sessions;
        public ObservableCollection<ProfileRow> Rows { get; private set; }
        public Visibility Hint { get; private set; }
        public event Action SelectionChanged;
        public ProfilesViewModel(Sessions sessions)
        {
            Sessions = sessions;
            Rows = new ObservableCollection<ProfileRow>();
        }

        public void Filter(int view, string folder, string tag, string query, bool force)
        {
            Hint = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Notify("Hint");
            query = query.Trim();
            var visible = Sessions.Profiles.Where(p =>
            {
                var d = Sessions.Data.For(p);
                return (Browser==null || BrowserAdapter.Label(d)==Browser) && (view != 1 || p.Pid != 0) && (view != 2 || d.Favorite)
                    && (folder == null || d.Folders.Contains(folder))
                    && (tag == null || d.Tags.Contains(tag))
                    && (p.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        Sessions.Access.Granted(d.Guard) && d.Note.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);
            }).OrderBy(p => p.Name).ToArray();
            if (!Rows.Select(r => r.Profile).SequenceEqual(visible))
            {
                var selected = new System.Collections.Generic.HashSet<Profile>(Rows.Where(r => r.Selected).Select(r => r.Profile));
                while (Rows.Count > visible.Length) Rows.RemoveAt(Rows.Count - 1);
                for (int i = 0; i < visible.Length; i++)
                {
                    if (Rows.Count == i) Rows.Add(new ProfileRow(Sessions,visible[i],SelectionChanged));
                    Rows[i].Bind(visible[i],selected.Contains(visible[i]));
                }
                SelectionChanged();
            }
            foreach (var row in Rows) row.Update(force);
        }
    }
}