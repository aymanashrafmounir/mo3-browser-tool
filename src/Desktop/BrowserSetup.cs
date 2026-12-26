using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow
    {
        public void BrowserSettings(object sender,RoutedEventArgs args)
        {
            Run(() =>
            {
                Profile.Refresh(sessions.Profiles);
                if (sessions.Profiles.Any(p => sessions.State(p) != "Closed"))
                    throw new IOException("Close active browsers and cancel queued starts before switching.");
                var setup = new BrowserSetup(sessions.Profiles.Count) { Owner = this };
                if (setup.ShowDialog() == true && sessions.Profiles.Count == 0 && editor == null)
                    OpenEditor(null,false);
                sessions.Feedback = BrowserChoice.Ready ? "Browser ready · " + BrowserChoice.Family :
                    "Open Browser to set up Start and Verify.";
            });
        }
    }

    public sealed class BrowserSetup : Window
    {
        readonly ComboBox choices = new ComboBox();
        readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,12) };
        readonly StackPanel actions = new StackPanel();
        readonly Button later = new Button { Content = "Set up later", Margin = new Thickness(0,12,0,0) };
        CancellationTokenSource pending;

        readonly bool firstProfile;
        public BrowserSetup(int profiles)
        {
            firstProfile = profiles == 0;
            Title = "Settings · Browser";
            Width = 540;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty,"Panel");
            SetResourceReference(ForegroundProperty,"Ink");
            var panel = new StackPanel { Margin = new Thickness(24) };
            panel.Children.Add(new TextBlock { Text = "Choose your browser", FontSize = 22 });
            panel.Children.Add(new TextBlock {
                Text = "Tymra keeps your everyday browser data separate. Existing profiles (" + profiles +
                    ") stay tied to their browser family. Switching may require a new profile.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,12) });
            panel.Children.Add(actions);
            System.Windows.Automation.AutomationProperties.SetName(choices,"Installed browser");
            System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
            actions.Children.Add(choices);
            choices.SelectionChanged += (s,e) =>
            {
                var path = choices.SelectedItem as string;
                if (path != null && File.Exists(path))
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    status.Text = info.ProductName + " · " + info.ProductVersion + "\n" + path +
                        "\nPublisher and x64 compatibility checked before testing.";
                }
            };
            Add("Use and test selected browser",() => Test(false));
            Add("Locate browser",() =>
            {
                var picker = new OpenFileDialog { Filter = "Browser|chrome.exe;msedge.exe;brave.exe;firefox.exe" };
                if (picker.ShowDialog(this) != true) return;
                if (!choices.Items.Contains(picker.FileName)) choices.Items.Add(picker.FileName);
                choices.SelectedItem = picker.FileName;
            });
            Add("Rescan",Scan);
            Add("Locate previous Profiles folder",async () =>
            {
                try
                {
                    actions.IsEnabled = false;
                    if (await LegacyRoot.Review(this)) status.Text = "Restart Tymra to open the selected profiles.";
                }
                catch (Exception error) { status.Text = error.Message; }
                finally { actions.IsEnabled = true; }
            });
            Add("Install / repair Chromium 162.0.8241.0 · x64 · 503 MB",() => Test(true));
            Add("Check Chromium updates",() => Manage(false));
            Add("Remove managed Chromium",() => Manage(true));
            panel.Children.Add(new TextBlock { Text = "Chromium snapshot 1782511 · 2.2 GB free required · no auto-updates",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,0) });
            panel.Children.Add(status);
            panel.Children.Add(later);
            later.Click += (s,e) => Close();
            Closing += (s,e) =>
            {
                if (!actions.IsEnabled && pending == null) { e.Cancel = true; return; }
                if (pending != null) { pending.Cancel(); e.Cancel = true; return; }
                try { if (BrowserChoice.First)
                    {
                        BrowserChoice.Set(null,true);
                        SetupJournal.Save(SetupStep.Deferred,choices.SelectedItem as string);
                    } }
                catch (Exception error) { MessageBox.Show(this,error.Message,"Could not save setup choice"); }
            };
            MaxHeight = SystemParameters.WorkArea.Height - 40;
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Scan();
            try
            {
                SetupStep step;
                var last = SetupJournal.Resume(out step);
                if (last != null && choices.Items.Contains(last)) choices.SelectedItem = last;
                if (step != SetupStep.Discovery && step != SetupStep.Ready && step != SetupStep.Deferred)
                    status.Text = "Previous setup stopped at " + step + ". Retry, rescan or choose a different browser.";
            }
            catch (IOException ex) { status.Text = ex.Message; }
        }

        void Add(string caption,Action action)
        {
            var button = new Button { Content = caption, Margin = new Thickness(0,8,0,0) };
            button.Click += (s,e) => action();
            actions.Children.Add(button);
        }

        void Scan()
        {
            choices.Items.Clear();
            foreach (var path in BrowserChoice.Discover()) choices.Items.Add(path);
            if (BrowserChoice.Ready && !choices.Items.Contains(BrowserChoice.Selected)) choices.Items.Add(BrowserChoice.Selected);
            if (BrowserChoice.Ready) choices.SelectedItem = BrowserChoice.Selected;
            else if (choices.Items.Count > 0) choices.SelectedIndex = 0;
            else status.Text = "No browser detected. Browse, install Chromium or set up later.";
        }

        async void Manage(bool remove)
        {
            if (remove && MessageBox.Show(this,"Remove only managed Chromium? Profiles will remain.",
                Title,MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            actions.IsEnabled = false;
            status.Text = remove ? "Checking installed files…" : "Checking upstream…";
            try
            {
                if (!remove) status.Text = await ManagedFiles.CheckUpdate();
                else
                {
                    await Task.Run(() => Chromium.Uninstall());
                    Scan();
                    status.Text = "Managed Chromium removed. Choose a browser to start profiles.";
                }
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { actions.IsEnabled = true; }
        }

        async void Test(bool install)
        {
            string path = install ? Chromium.Executable : choices.SelectedItem as string;
            if (path == null) { status.Text = "Select a browser first."; return; }
            pending = new CancellationTokenSource(TimeSpan.FromMinutes(20));
            var token = pending.Token;
            actions.IsEnabled = false;
            later.Content = "Cancel";
            status.Text = install ? "Downloading Chromium…" : "Validating and testing…";
            var progress = new Progress<string>(value => status.Text = value);
            bool ready = false;
            try
            {
                await Task.Run(async () =>
                {
                    SetupJournal.Save(SetupStep.Validation,path);
                    if (install) await Chromium.Install(progress,token);
                    else Chromium.Smoke(path,token);
                    token.ThrowIfCancellationRequested();
                    BrowserChoice.Set(path,true);
                    SetupJournal.Save(SetupStep.Ready,path);
                });
                ready = true;
            }
            catch (OperationCanceledException) { status.Text = "Canceled or timed out. Retry or choose another browser."; }
            catch (Exception ex) { status.Text = ex.Message + " Retry or choose another browser."; }
            finally
            {
                pending.Dispose();
                pending = null;
                later.Content = "Set up later";
                actions.IsEnabled = true;
            }
            if (ready)
            {
                actions.Children.Clear();
                status.Text = BrowserChoice.Family + " passed the local browser check.";
                if (firstProfile) Add("Create your first profile",() => DialogResult = true);
                later.Content = "Open profiles";
            }
            else if (token.IsCancellationRequested)
            {
                try { SetupJournal.Save(SetupStep.Canceled,path); }
                catch (IOException ex) { status.Text = ex.Message; }
            }
        }
    }
}
