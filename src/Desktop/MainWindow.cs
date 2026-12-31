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
            new WindowWorkArea(this);
            SizeChanged += (s,e) =>
            {
                if (e.PreviousSize.Width == 0 || (e.PreviousSize.Width < 900) != (e.NewSize.Width < 900))
                    SetSidebar(e.NewSize.Width >= 900 && !collapsed && editor == null, false);
            };
            DataContext = model;
            BindProtection();
            SetupBin();
            ConfigureMonitor();
            ScheduleCleaning();
            model.SelectionChanged += Selection;
            FamilyFilter.ItemsSource=new[]{"All browsers"}.Concat(BrowserAdapter.All.Select(x=>x.Family)).ToArray();
            FamilyFilter.SelectedIndex=0;
            Theme.ItemsSource = new[] { "Dark", "Light", "System" };
            Theme.SelectedItem = Data.Theme;
            collapsed = Data.Collapsed;
            SetSidebar(!collapsed && Width >= 900, false);
            var order = Data.Order.Concat(Enumerable.Range(0,9)).Where(i => i >= 0 && i < 9).Distinct().ToList();
            if (Data.Order.Count == 0) order = new[] {0,1,2,6,5,8,4,7,3}.ToList();
            for (int i = 0; i < order.Count; i++) Table.Columns[order[i]].DisplayIndex = i;
            Table.Columns[0].Header = new CheckBox { ToolTip = "Select visible profiles" };
            System.Windows.Automation.AutomationProperties.SetName((CheckBox)Table.Columns[0].Header,"Select visible profiles");
            ((CheckBox)Table.Columns[0].Header).Click += (s,e) =>
            {
                bool select = model.Rows.Any(r => !r.Selected);
                selecting = true;
                try { foreach (var r in model.Rows) r.Selected = select; }
                finally { selecting = false; Selection(); }
            };
            Reload();
            ApplyTheme(true);
            sessions.Changed += Update;
            Closing += (s,e) =>
            {
                try
                {
                    if (sessions.Busy) { e.Cancel = true; return; }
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
            model.Browser=FamilyFilter.SelectedIndex<=0?null:(string)FamilyFilter.SelectedItem;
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

        void UpdateFeedback()
        {
            Feedback.Text = sessions.Exiting ? "Waiting for the browser to close…" :
                sessions.Feedback.Length > 0 ? sessions.Feedback :
                model.Rows.Count != sessions.Profiles.Count ? model.Rows.Count + " of " + sessions.Profiles.Count + " profiles" :
                sessions.Profiles.Count(p => p.Pid != 0) + " running   ·   " + sessions.Profiles.Count + " profiles";
        }

        void Update()
        {
            if (CancelBatch.Visibility != Visibility.Visible) IsEnabled = !sessions.Busy;
            if (sessions.Busy) { UpdateFeedback(); return; }
            if (Data.Theme == "System" || highContrast != SystemParameters.HighContrast) ApplyTheme(false);
            if (Views.SelectedIndex == 1) Refresh(false);
            else
            {
                foreach (var row in model.Rows) row.Update(false);
                if (Bulk.Visibility == Visibility.Visible) UpdateBatchButtons();
                UpdateFeedback();
                if (current != null) UpdateDetails();
            }
            if (editor != null) editor.UpdateCheck();
            if(closedForCleanup.Count>0) Maintenance(false);
            if (!closing && sessions.Exiting && sessions.Profiles.All(p => p.Pid == 0))
            {
                closing = true;
                Close();
                closing = false;
            }
        }

        void Run(Action action)
        {
            try { action(); if (!sessions.Busy) Refresh(true); }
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
            TagFilter.SelectedIndex = FamilyFilter.SelectedIndex = 0;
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
            if(!Allow(Row(s))) return;
            var d = Data.For(Row(s));
            d.Favorite = !d.Favorite;
            Run(Save);
        }
        void Note(object s, RoutedEventArgs e) { EditNote(s,e,Row(s)); }
        void EditNote(object s, RoutedEventArgs e) { EditNote(s,e,current); }
        void EditNote(object s, RoutedEventArgs e, Profile p)
        {
            if(!Allow(p)) return;
            var d = Data.For(p);
            var field = new TextBox { AcceptsReturn = true, Text = d.Note, MaxLength = 4000, TextWrapping = TextWrapping.Wrap, MinHeight = 90 };
            if (Dialog("Notes · " + p.Name,field,"Save") && Allow(p))
            {
                d.Note = field.Text;
                Run(Save);
            }
        }

        void Create(object s, RoutedEventArgs e) { OpenEditor(null,false); }
        void Edit(object s, RoutedEventArgs e) { OpenEditor(((FrameworkElement)s).DataContext == model ? current : Row(s),false); }
        void OpenEditor(Profile p, bool copy)
        {
            if(!Allow(p)) return;
            editor = new ProfileEditor(this,sessions,p,copy,Folder);
            if(p==null && Data.DefaultTemplate!=null) editor.ApplyTemplate(Data.DefaultTemplate);
            SidebarToggle.IsEnabled = false;
            Heading.Text = p == null ? "Create profile" : copy ? "Copy profile" : "Edit profile";
            EditorHost.Content = editor;
            EditorHost.Visibility = Visibility.Visible;
            Dashboard.Visibility = Visibility.Collapsed;
            SetSidebar(false, true);
        }
        public void Back()
        {
            editor = null;
            SidebarToggle.IsEnabled = true;
            EditorHost.Content = null;
            EditorHost.Visibility = Visibility.Collapsed;
            Dashboard.Visibility = Visibility.Visible;
            SetSidebar(!collapsed && ActualWidth >= 900, true);
            Reload();
        }
        void Quick(object s, RoutedEventArgs e)
        {
            Run(() => { CreateQuick(null,Folder); Reload(); });
        }
        void CreateQuick(ProxyRoute route,string folder)
        {
            QuickProfile(route,folder);
        }
    }
}
