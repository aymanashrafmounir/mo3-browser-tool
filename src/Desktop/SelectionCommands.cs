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
        bool selecting;
        void Selection()
        {
            if (selecting) return;
            int count = Selected.Length;
            ((CheckBox)Table.Columns[0].Header).IsChecked = count == 0 ? false :
                count == model.Rows.Count ? true : (bool?)null;
            Count.Text = count + " selected";
            UpdateBatchButtons();
            Bulk.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Toolbar.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        void UpdateBatchButtons()
        {
            var items = Selected;
            StartBatch.Content = "Start (" + items.Count(sessions.CanStart) + ")";
            StopBatch.Content = "Stop (" + items.Count(p => p.Pid != 0 || sessions.State(p) == "Queued") + ")";
            StartBatch.IsEnabled = items.Any(sessions.CanStart);
            StopBatch.IsEnabled = items.Any(p => p.Pid != 0 || sessions.State(p) == "Queued");
        }
        void Clear(object s, RoutedEventArgs e)
        {
            selecting = true;
            try { foreach (var row in model.Rows) row.Selected = false; }
            finally { selecting = false; Selection(); }
        }
        void Start(object s, RoutedEventArgs e) { Run(() => sessions.Start(Selected)); }
        void Stop(object s, RoutedEventArgs e) { Run(() => sessions.Stop(Selected)); }
        void Launch(object s, RoutedEventArgs e)
        {
            var p = Row(s);
            Run(() => { if (sessions.State(p) == "Closed") sessions.Start(new[] {p}); else sessions.Stop(new[] {p}); });
        }
    }
}
