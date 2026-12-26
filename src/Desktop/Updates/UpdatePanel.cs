using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Switcher
{
    public partial class MainWindow
    {
        readonly UpdateFeed feed = new UpdateFeed(Installation.Root);
        readonly DispatcherTimer updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        CancellationTokenSource transfer;
        UpdateRelease offer;
        string metadata;
        bool ready, restart, stopped, downloading;
        string status = "Check for updates";
        int percent;
        Window updatePanel;
        TextBlock summary, message, notes;
        Button action;
        ProgressBar progress;

        internal void StartUpdates()
        {
            updateTimer.Tick += (s,e) =>
            {
                updateTimer.Interval = TimeSpan.FromHours(6);
                if (!ready && transfer == null) CheckUpdates(false);
            };
            updateTimer.Start();
            SizeChanged += (s,e) => PaintUpdates();
            Closed += (s,e) =>
            {
                stopped = true;
                updateTimer.Stop();
                if (transfer != null) transfer.Cancel();
                if (restart)
                {
                    try { UpdateHandoff.Start(feed); }
                    catch { MessageBox.Show("Could not start the updater. Reopen Tymra and retry.", "Tymra"); }
                }
            };
            PaintUpdates();
        }

        async void CheckUpdates(bool manual)
        {
            if (transfer != null || ready) return;
            bool checkingPending = true;
            transfer = new CancellationTokenSource();
            var cancel = transfer.Token;
            status = "Checking for updates…";
            PaintUpdates();
            try
            {
                var pending = await Task.Run(() => feed.Pending());
                checkingPending = false;
                if (pending != null)
                {
                    offer = pending;
                    ready = true;
                    status = "Update ready";
                    return;
                }
                metadata = await Task.Run(() => feed.Check(manual, cancel));
                offer = UpdateRelease.Parse(metadata, feed.Portable);
                status = offer == null ? "Tymra is up to date." : "Update available";
            }
            catch
            {
                status = "Check failed. Check your connection or retry later.";
                if (checkingPending && File.Exists(Path.Combine(feed.Folder, "pending.json")))
                {
                    try { File.Delete(Path.Combine(feed.Folder, "pending.json")); } catch { }
                    status = "Saved package could not be verified. Retry to check again.";
                }
            }
            finally { FinishTransfer(); }
        }

        void FinishTransfer()
        {
            transfer.Dispose();
            transfer = null;
            downloading = false;
            if (!stopped) PaintUpdates();
        }

        async void DownloadUpdate()
        {
            if (transfer != null || ready || offer == null) return;
            var source = transfer = new CancellationTokenSource();
            downloading = true;
            percent = 0;
            status = "Downloading…";
            PaintUpdates();
            var report = new Progress<int>(value =>
            {
                if (stopped || transfer != source) return;
                percent = value;
                status = value == 100 ? "Verifying signature…" : "Downloading " + value + "%";
                PaintUpdates();
            });
            try
            {
                await Task.Run(() => feed.Download(metadata, report, source.Token));
                ready = true;
                status = "Update ready";
            }
            catch
            {
                status = source.IsCancellationRequested ? "Download canceled." :
                    "Download or verification failed. Check your connection, signing key and disk space.";
            }
            finally { FinishTransfer(); }
        }

        void UpdateAction(object sender, RoutedEventArgs e)
        {
            if (downloading) { transfer.Cancel(); return; }
            if (transfer != null) return;
            if (offer == null) { CheckUpdates(true); return; }
            if (!ready) { DownloadUpdate(); return; }
            if (sessions.Busy || sessions.Exiting || editor != null ||
                sessions.Profiles.Any(p => !sessions.CanClean(p) || p.Closing || sessions.CheckState(p) == "Checking…"))
            {
                status = "Save and close the editor, finish pending work and stop active profiles before restarting.";
                PaintUpdates();
                return;
            }
            try { sessions.Save(); }
            catch { status = "Could not save your changes. Retry later."; PaintUpdates(); return; }
            updatePanel.Close();
            restart = true;
            try { Close(); }
            finally { restart = false; }
        }

        void PaintUpdates()
        {
            var label = ready ? "Update ready" : downloading ? percent + "%" :
                offer == null ? "Check for updates" : "Update available";
            UpdateButton.ToolTip = label + " · Tymra " + UpdateRelease.Current;
            AutomationProperties.SetName(UpdateButton, label);
            UpdateButton.Content = offer == null || ActualWidth < 820 ? "↓" : "↓  " + label;
            UpdateButton.Style = (Style)FindResource(offer == null ? "Plain" : "PrimaryButton");
            if (updatePanel == null) return;
            summary.Text = "Current version     " + UpdateRelease.Current + (offer == null ? "" :
                "\nNew version           " + offer.Version + "\nDownload size       " + offer.Size.ToString("N0") + " bytes");
            notes.Text = offer == null || offer.Notes.Length == 0 ? "" : "What’s new\n" + offer.Notes;
            message.Text = status;
            progress.Visibility = downloading ? Visibility.Visible : Visibility.Collapsed;
            progress.Value = percent;
            action.Content = downloading ? "Cancel download" : ready ? "Restart & Update" :
                status.Contains("failed") || status.Contains("Retry") ? "Retry" : offer == null ? "Check for updates" : "Update";
            action.IsEnabled = transfer == null || downloading;
        }

        void ShowUpdates(object sender, RoutedEventArgs args)
        {
            if (updatePanel != null) { updatePanel.Activate(); return; }
            updatePanel = new Window { Owner = this, Title = "Tymra updates", Width = Math.Min(420, SystemParameters.WorkArea.Width),
                SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height * .9,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontSize = 14 };
            updatePanel.SetResourceReference(BackgroundProperty, "Panel");
            updatePanel.SetResourceReference(ForegroundProperty, "Ink");
            var body = new StackPanel { Margin = new Thickness(24) };
            message = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            summary = new TextBlock { Margin = new Thickness(0,16,0,16), LineHeight = 24 };
            notes = new TextBlock { TextWrapping = TextWrapping.Wrap };
            progress = new ProgressBar { Height = 8, Margin = new Thickness(0,12,0,0) };
            AutomationProperties.SetName(progress,"Download progress");
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,20,0,0) };
            var later = new Button { Content = "Later", Margin = new Thickness(0,0,8,0) };
            later.Click += (s,e) => updatePanel.Close();
            action = new Button { Style = (Style)FindResource("PrimaryButton") };
            action.Click += UpdateAction;
            buttons.Children.Add(later);
            buttons.Children.Add(action);
            foreach (var item in new UIElement[] { message, summary, notes, progress, buttons }) body.Children.Add(item);
            updatePanel.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            updatePanel.PreviewKeyDown += (s,e) => { if (e.Key == Key.Escape) updatePanel.Close(); };
            updatePanel.Closed += (s,e) => updatePanel = null;
            PaintUpdates();
            updatePanel.Show();
            later.Focus();
            if (offer == null && transfer == null) CheckUpdates(true);
        }
    }
}
