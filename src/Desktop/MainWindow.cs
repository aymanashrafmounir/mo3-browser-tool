using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow : Window
    {
        readonly Sessions sessions;
        readonly ProfilesViewModel model;
        Organization Data { get { return sessions.Data; } }
        bool loading = true;
        bool dark;
        bool collapsed;
        bool closing;
        Profile current;
        ProfileEditor editor;
        string Folder { get { return Views.SelectedIndex < 3 ? null : Views.SelectedItem as string; } }
        Profile[] Selected { get { return model.Rows.Where(r => r.Selected).Select(r => r.Profile).ToArray(); } }

        public MainWindow(Sessions sessions)
        {
            this.sessions = sessions;
            model = new ProfilesViewModel(sessions);
            InitializeComponent();
            SizeChanged += (s,e) =>
            {
                if (e.NewSize.Width < 900 && (e.PreviousSize.Width >= 900 || e.PreviousSize.Width == 0))
                    Sidebar.Visibility = Visibility.Collapsed;
            };
            DataContext = model;
            model.SelectionChanged += Selection;
            Theme.ItemsSource = new[] { "Dark", "Light", "System" };
            Theme.SelectedItem = Data.Theme;
            collapsed = Data.Collapsed;
            Sidebar.Visibility = collapsed || Width < 900 || editor != null ? Visibility.Collapsed : Visibility.Visible;
            var order = Data.Order.Concat(Enumerable.Range(0,9)).Where(i => i >= 0 && i < 9).Distinct().ToList();
            if (Data.Order.Count == 0) order = new[] {0,1,2,6,5,8,4,7,3}.ToList();
            for (int i = 0; i < order.Count; i++) Table.Columns[order[i]].DisplayIndex = i;
            Table.Columns[0].Header = new CheckBox { ToolTip = "Select visible profiles" };
            ((CheckBox)Table.Columns[0].Header).Click += (s,e) =>
            {
                bool select = model.Rows.Any(r => !r.Selected);
                foreach (var r in model.Rows) r.Selected = select;
            };
            Reload();
            ApplyTheme(true);
            sessions.Changed += Update;
            Closing += (s,e) =>
            {
                try
                {
                    if (editor != null && !editor.CanLeave()) { e.Cancel = true; return; }
                    if (editor != null) Back();
                    e.Cancel = !sessions.Close();
                    if (e.Cancel) UpdateFeedback();
                }
                catch (Exception ex) { e.Cancel = true; Error(ex.Message); }
            };
            Closed += (s,e) =>
            {
                sessions.Changed -= Update;
                model.SelectionChanged -= Selection;
                sessions.Dispose();
            };
            PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && editor == null) Clear(null,null);
                if (e.Key == Key.Escape && editor == null) HidePane(null,null);
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && editor == null)
                {
                    Search.Focus();
                    Search.SelectAll();
                    e.Handled = true;
                }
            };
        }

        void Reload()
        {
            loading = true;
            var view = Views.SelectedItem;
            var tag = TagFilter.SelectedItem;
            Views.ItemsSource = new[] {"All Profiles","Running","Favorites"}.Concat(Data.Folders).ToArray();
            Views.SelectedItem = view;
            if (Views.SelectedIndex < 0) Views.SelectedIndex = 0;
            TagFilter.ItemsSource = new[] {"All tags"}.Concat(sessions.Profiles.SelectMany(p => Data.For(p).Tags).Distinct().OrderBy(t => t)).ToArray();
            TagFilter.SelectedItem = tag;
            if (TagFilter.SelectedIndex < 0) TagFilter.SelectedIndex = 0;
            loading = false;
            Refresh(true);
        }

        void Refresh(bool force)
        {
            if (loading) return;
            model.Filter(Views.SelectedIndex, Folder, TagFilter.SelectedIndex > 0 ? (string)TagFilter.SelectedItem : null, Search.Text, force);
            Empty.Visibility = model.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            bool blank = sessions.Profiles.Count == 0;
            EmptyLabel.Text = blank ? "No profiles yet" : Search.Text.Length > 0 || TagFilter.SelectedIndex > 0 ?
                "No matches for " + Search.Text + " · " + TagFilter.SelectedItem :
                Views.SelectedIndex == 1 ? "No browsers running. Start a profile from All Profiles." :
                Folder != null ? "This folder is empty" : "No matching profiles";
            EmptyCreate.Visibility = blank ? Visibility.Visible : Visibility.Collapsed;
            ResetFilters.Visibility = blank ? Visibility.Collapsed : Visibility.Visible;
            if (Bulk.Visibility == Visibility.Visible) UpdateBatchButtons();
            if (editor == null) Heading.Text = Views.SelectedItem + "   ·   " + model.Rows.Count;
            if (current != null && !model.Rows.Any(r => r.Profile == current)) HidePane(null,null);
            if (current != null) UpdateDetails();
            UpdateFeedback();
        }

        void UpdateDetails()
        {
            var d = Data.For(current);
            Info.Text = current.Name + "\n" + sessions.State(current) + "  ·  " + d.Status + "\n" +
                    sessions.CheckState(current) + "\n\nFolders\n" + string.Join(", ",d.Folders) +
                    "\n\nTags\n" + string.Join(", ",d.Tags) + "\n\nNotes\n" + d.Note;
        }

        void UpdateFeedback()
        {
            Feedback.Text = sessions.Exiting ? "Waiting for Chrome to close…" :
                sessions.Feedback.Length > 0 ? sessions.Feedback :
                model.Rows.Count != sessions.Profiles.Count ? model.Rows.Count + " of " + sessions.Profiles.Count + " profiles" :
                sessions.Profiles.Count(p => p.Pid != 0) + " running   ·   " + sessions.Profiles.Count + " profiles";
        }

        void Update()
        {
            if (Data.Theme == "System") ApplyTheme(false);
            if (Views.SelectedIndex == 1) Refresh(false);
            else
            {
                foreach (var row in model.Rows) row.Update(false);
                if (Bulk.Visibility == Visibility.Visible) UpdateBatchButtons();
                UpdateFeedback();
                if (current != null) UpdateDetails();
            }
            if (editor != null) editor.UpdateCheck();
            if (!closing && sessions.Exiting && sessions.Profiles.All(p => p.Pid == 0))
            {
                closing = true;
                Close();
                closing = false;
            }
        }

        void Run(Action action)
        {
            try { action(); Refresh(true); }
            catch (Exception ex) { Error(ex.Message); }
        }

        void Save() { sessions.Save(); Reload(); }
        void Filter(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            sessions.Feedback = "";
            Refresh(false);
        }
        void ResetSearch(object s, RoutedEventArgs e)
        {
            Search.Clear();
            TagFilter.SelectedIndex = 0;
            Search.Focus();
        }
        void ThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            Data.Theme = (string)Theme.SelectedItem;
            ApplyTheme(true);
            Run(sessions.Save);
        }
        Profile Row(object s) { return ((ProfileRow)((FrameworkElement)s).DataContext).Profile; }
        void Favorite(object s, RoutedEventArgs e)
        {
            var d = Data.For(Row(s));
            d.Favorite = !d.Favorite;
            Run(Save);
        }
        void Details(object s, RoutedEventArgs e)
        {
            current = Row(s);
            if (ActualWidth < 820) Sidebar.Visibility = Visibility.Collapsed;
            Pane.Visibility = Visibility.Visible;
            Refresh(false);
        }
        void HidePane(object s, RoutedEventArgs e)
        {
            current = null;
            Pane.Visibility = Visibility.Collapsed;
            if (ActualWidth >= 900 && !collapsed && editor == null) Sidebar.Visibility = Visibility.Visible;
        }
        void Note(object s, RoutedEventArgs e) { EditNote(s,e,Row(s)); }
        void EditNote(object s, RoutedEventArgs e) { EditNote(s,e,current); }
        void EditNote(object s, RoutedEventArgs e, Profile p)
        {
            var d = Data.For(p);
            var field = new TextBox { AcceptsReturn = true, Text = d.Note, MaxLength = 4000, TextWrapping = TextWrapping.Wrap, MinHeight = 90 };
            if (Dialog("Notes · " + p.Name,field,"Save"))
            {
                d.Note = field.Text;
                Run(Save);
            }
        }

        void Create(object s, RoutedEventArgs e) { OpenEditor(null,false); }
        void Edit(object s, RoutedEventArgs e) { OpenEditor(((FrameworkElement)s).DataContext == model ? current : Row(s),false); }
        void OpenEditor(Profile p, bool copy)
        {
            editor = new ProfileEditor(this,sessions,p,copy,Folder);
            SidebarToggle.IsEnabled = false;
            Heading.Text = p == null ? "Create profile" : copy ? "Copy profile" : "Edit profile";
            EditorHost.Content = editor;
            EditorHost.Visibility = Visibility.Visible;
            Dashboard.Visibility = Sidebar.Visibility = Visibility.Collapsed;
        }
        public void Back()
        {
            editor = null;
            SidebarToggle.IsEnabled = true;
            EditorHost.Content = null;
            EditorHost.Visibility = Visibility.Collapsed;
            Dashboard.Visibility = Visibility.Visible;
            Sidebar.Visibility = collapsed || Width < 900 || editor != null ? Visibility.Collapsed : Visibility.Visible;
            Reload();
        }
        void Quick(object s, RoutedEventArgs e)
        {
            Run(() =>
            {
                int i = 1;
                while (sessions.Profiles.Any(p => p.Name.Equals("Profile " + i, StringComparison.OrdinalIgnoreCase))) i++;
                var profile = Profile.Create("Profile " + i);
                sessions.Profiles.Add(profile);
                var d = Data.For(profile);
                if (Folder != null) d.Folders.Add(Folder);
                d.Options.Folders = d.Folders.ToList();
                sessions.Feedback = profile.Name + " created";
                Save();
            });
        }
    }
}