using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Switcher
{
    public partial class ProfileEditor : UserControl
    {
        readonly MainWindow owner;
        readonly Profile source;
        readonly Sessions sessions;
        readonly ProfileEditorViewModel model;
        readonly CheckBox[] locks;
        bool loading = true;
        bool comparing;
        bool showPreview;
        int index;
        string lastCheck;
        Settings previous;

        public ProfileEditor(MainWindow owner, Sessions sessions, Profile profile, bool copy, string folder)
        {
            this.owner = owner;
            source=profile;
            this.sessions = sessions;
            model = new ProfileEditorViewModel(sessions, copy ? null : profile);
            InitializeComponent();
            DataContext = model;
            ConfigureProxy();
            ShortcutBox.IsChecked=sessions.Data.AutoShortcut;
            ShortcutButton.Visibility=model.Editing!=null?Visibility.Visible:Visibility.Collapsed;
            ShortcutBox.Visibility=model.Editing==null?Visibility.Visible:Visibility.Collapsed;
            FamilyChoice.ItemsSource=new[]{"Default"}.Concat(BrowserAdapter.All.Select(x=>x.Family)).ToArray();
            locks = new[] { Lock0, Lock1, Lock2, Lock3, Lock4 };
            LanguageChoice.ItemsSource = DraftService.Languages;
            SizeChoice.ItemsSource = DraftService.Sizes;
            IconChoice.ItemsSource = DraftService.Icons;
            Status.ItemsSource = new[] { "New","Ready","Working","Paused" };
            Quantity.Text = "1";
            BatchSize.Visibility = model.Editing == null ? Visibility.Visible : Visibility.Collapsed;
            VerifyButton.IsEnabled = model.Editing != null && sessions.CanVerify(model.Editing);
            PreviewKeyDown += (s,e) => { if (e.Key == Key.Escape) { e.Handled = true; Cancel(s,e); } };
            TemplateChoice.ItemsSource = new[] {"Custom"}.Concat(sessions.Data.Templates.Keys).ToArray();
            TemplateChoice.SelectedIndex = 0;
            foreach (var f in sessions.Data.Folders)
            {
                var box = new CheckBox { Content = f, Margin = new Thickness(0,4,0,4) };
                box.Click += Changed;
                Folders.Children.Add(box);
            }
            var details = profile == null ? new Details() : sessions.Data.For(profile);
            var initial = details.Options.Copy();
            initial.Browser=profile==null?sessions.Data.LastBrowser:details.BrowserFamily??initial.Browser;
            initial.Folders = details.Folders.ToList();
            if (profile == null && folder != null) initial.Folders.Add(folder);
            ProfileName.Text = profile == null ? "" : copy ? profile.Name.Substring(0,Math.Min(43,profile.Name.Length)) + " copy" : profile.Name;
            if (copy)
            {
                int suffix = 2;
                while (sessions.Profiles.Any(p => p.Name.Equals(ProfileName.Text,StringComparison.OrdinalIgnoreCase)))
                    ProfileName.Text = profile.Name.Substring(0,Math.Min(34,profile.Name.Length)) + " copy " + suffix++;
            }
            Status.SelectedItem = copy ? "New" : details.Status;
            if (Status.SelectedIndex < 0) Status.SelectedIndex = 0;
            if (profile != null)
            {
                Notes.Text = details.Note;
                Tags.Text = string.Join(", ",details.Tags);
            }
            Fill(initial);
            model.Name = ProfileName.Text;
            previous = Read();
            model.Drafts.Add(previous.Copy());
            loading = false;
            original = Snapshot();
            Draw();
        }

        void Fill(Settings value)
        {
            LoadExtras(value);
            LanguageChoice.SelectedItem = value.Language;
            SizeChoice.SelectedItem = value.Size;
            IconChoice.SelectedItem = value.Icon;
            Startup.Text = value.StartPage;
            foreach (CheckBox box in Folders.Children) box.IsChecked = value.Folders.Contains((string)box.Content);
            for (int i = 0; i < locks.Length; i++) locks[i].IsChecked = value.Locks[i];
            SyncBrowser();
        }

        Settings Read()
        {
            return new Settings
            {
                Browser=FamilyChoice.SelectedIndex<=0?null:(string)FamilyChoice.SelectedItem,
                Color=extra.Color,Mode=extra.Mode,Pages=extra.Copy().Pages,
                Language = (string)LanguageChoice.SelectedItem, Size = (string)SizeChoice.SelectedItem,
                StartPage = Startup.Text.Trim(), Icon = (string)IconChoice.SelectedItem,
                Folders = Folders.Children.Cast<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToList(),
                Locks = locks.Select(c => c.IsChecked == true).ToArray()
            };
        }

        void Changed(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            if(sender==FamilyChoice) SyncBrowser();
            model.Name = ProfileName.Text;
            var value = Read();
            foreach (var d in model.Drafts)
            {
                if (value.Locks[0] || value.Language != previous.Language) d.Language = value.Language;
                if (value.Locks[1] || value.StartPage != previous.StartPage) d.StartPage = value.StartPage;
                if (value.Locks[2] || !value.Folders.SequenceEqual(previous.Folders)) d.Folders = value.Folders.ToList();
                if (value.Locks[3] || value.Size != previous.Size) d.Size = value.Size;
                if (value.Locks[4] || value.Icon != previous.Icon) d.Icon = value.Icon;
                d.Locks = (bool[])value.Locks.Clone();
                d.Browser=value.Browser;
                d.Color=value.Color;
                d.Mode=value.Mode;
                d.Pages=value.Pages;
            }
            previous = value;
            model.Dirty = HasChanges();
            Draw();
        }

        int QuantityValue
        {
            get
            {
                int n;
                return int.TryParse(Quantity.Text, out n) && n >= 1 && n <= 100 ? n : 0;
            }
        }
        void Increase(object s, RoutedEventArgs e) { Quantity.Text = Math.Min(100, QuantityValue + 1).ToString(); }
        void Decrease(object s, RoutedEventArgs e) { Quantity.Text = Math.Max(1, QuantityValue - 1).ToString(); }
        void QuantityChanged(object sender, TextChangedEventArgs e)
        {
            if (loading) return;
            model.Dirty = true;
            if (QuantityValue > 0) Regenerate(false);
            else Draw();
        }
        void Generate(object sender, RoutedEventArgs e) { Regenerate(false); }
        void Shuffle(object sender, RoutedEventArgs e) { Regenerate(true); }
        void Regenerate(bool random)
        {
            model.Dirty = true;
            previous = Read();
            if (QuantityValue == 0) return;
            model.Generate(previous,QuantityValue,random);
            comparing = false;
            index = 0;
            model.Dirty = HasChanges();
            Draw();
        }

        void TemplateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || TemplateChoice.SelectedIndex <= 0) return;
            loading = true;
            if (model.Dirty && !owner.Dialog("Replace settings?",new TextBlock { Text = "Apply saved values and locks?" },"Apply",true))
            {
                TemplateChoice.SelectedIndex = 0;
                loading = false;
                return;
            }
            ChooseTemplate(sessions.Data.Templates[(string)TemplateChoice.SelectedItem]);
            loading = false;
            Regenerate(false);
        }

        public void UpdateCheck()
        {
            Proxy.IsEnabled = model.Editing == null || sessions.CanProxy(model.Editing);
            VerifyButton.IsEnabled = !Proxy.Dirty && model.Editing != null && sessions.CanVerify(model.Editing);
            if (comparing && model.Editing != null && lastCheck != sessions.CheckState(model.Editing)) Compare();
        }
        void Verify(object s, RoutedEventArgs e)
        {
            if (model.Drafts[0].Key != sessions.Data.For(model.Editing).Options.Key)
            {
                owner.Error("Save changes before checking.");
                return;
            }
            try { CompareClick(s,e); sessions.Verify(model.Editing); }
            catch (Exception error) { owner.Error(error.Message); }
        }
        void CompareClick(object s, RoutedEventArgs e)
        {
            if (!comparing) index = Math.Max(0,Preview.SelectedIndex);
            comparing = showPreview = true;
            Compare();
            Layout();
        }
        void PreviewClick(object s, RoutedEventArgs e)
        {
            showPreview = true;
            comparing = false;
            Draw();
            Preview.SelectedIndex = index;
            Layout();
        }
        void ManageShortcut(object s,RoutedEventArgs e) { owner.Shortcuts(new[]{model.Editing}); }
        void SettingsClick(object s, RoutedEventArgs e) { showPreview = false; Layout(); }
        void ResizeEditor(object s, SizeChangedEventArgs e) { Layout(); }
        void Layout()
        {
            if (Form == null) return;
            bool narrow = ActualWidth < 770;
            SettingsTab.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
            Form.Visibility = narrow && showPreview ? Visibility.Collapsed : Visibility.Visible;
            PreviewPanel.Visibility = narrow && !showPreview ? Visibility.Collapsed : Visibility.Visible;
            Left.Width = new GridLength(narrow ? 0 : 330);
            Grid.SetColumn(Form,narrow ? 1 : 0);
            SizePreview();
        }

        public bool CanLeave()
        {
            return !model.Dirty || owner.Dialog("Discard changes?",new TextBlock { Text = "Unsaved changes will be lost." },"Discard",true);
        }
        void Cancel(object s, RoutedEventArgs e) { if (CanLeave()) owner.Back(); }
        async void Save(object s, RoutedEventArgs e)
        {
            try
            {
                if (!await SaveDraft()) return;
                owner.Back();
            }
            catch (Exception error)
            {
                if (model.Editing == null && model.Completed > 0)
                {
                    Form.IsEnabled = GenerateButton.IsEnabled = Randomize.IsEnabled = false;
                    Commit.Content = "Retry remaining";
                    Message.Text = model.Completed + " saved";
                }
                owner.Error(error.Message);
            }
        }
    }
}