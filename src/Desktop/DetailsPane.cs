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
        FrameworkElement detailsSource;
        void UpdateDetails()
        {
            var d = Data.For(current);
            Info.Text = current.Name + "\n" + d.Options.Icon + " · " + sessions.DisplayState(current) + "  ·  " + d.Status + "\n" +
                    "Verification · " + sessions.CheckState(current) + "\n\nFolders\n" + string.Join(", ",d.Folders) +
                    "\n\nTags\n" + string.Join(", ",d.Tags) + "\n\nNotes\n" + d.Note;
        }

        void Details(object s, RoutedEventArgs e)
        {
            current = Row(s);
            detailsSource = (FrameworkElement)s;
            if (ActualWidth < 820) Sidebar.Visibility = Visibility.Collapsed;
            Pane.Visibility = Visibility.Visible;
            Refresh(false);
        }
        void HidePane(object s, RoutedEventArgs e)
        {
            if (current != null && detailsSource != null && detailsSource.IsVisible) detailsSource.Focus();
            detailsSource = null;
            current = null;
            Pane.Visibility = Visibility.Collapsed;
            if (ActualWidth >= 900 && !collapsed && editor == null) Sidebar.Visibility = Visibility.Visible;
        }
    }
}
