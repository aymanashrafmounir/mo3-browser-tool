using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow : Window
    {
        bool highContrast;
        void ApplyTheme(bool force)
        {
            bool next = Data.Theme == "Dark" || Data.Theme == "System" &&
                Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)) == 0;
            if (!force && dark == next && highContrast == SystemParameters.HighContrast) return;
            highContrast = SystemParameters.HighContrast;
            dark = next;
            Brand.Source = new System.Windows.Media.Imaging.BitmapImage(
                new Uri("pack://application:,,,/Tymra;component/Brand/" + (dark ? "Dark" : "Light") + ".png"));
            string[] keys = "Base Panel Hover Line Ink Muted Green Mint Primary Black Danger Focus".Split(' ');
            string[] values = (dark ? "13181F 1C242D 283542 748696 F4F7FA A8B6C5 4BDBD1 153B39 00A9A2 13181F FF8989 4BDBD1" :
                "F1F5F6 FFFFFF E7EFF0 73848B 13181F 465960 00645F DAF5EC 006F6A FFFFFF B72B3D 006F6A").Split(' ');
            if (SystemParameters.HighContrast)
            {
                var colors = new[] { SystemColors.WindowBrush,SystemColors.WindowBrush,SystemColors.ControlBrush,
                    SystemColors.WindowTextBrush,SystemColors.WindowTextBrush,SystemColors.WindowTextBrush,
                    SystemColors.HotTrackBrush,SystemColors.WindowBrush,SystemColors.HighlightBrush,
                    SystemColors.HighlightTextBrush,SystemColors.WindowTextBrush,SystemColors.HighlightBrush };
                for (int i = 0; i < keys.Length; i++) Application.Current.Resources[keys[i]] = colors[i];
                Refresh(true);
                return;
            }
            for (int i = 0; i < keys.Length; i++)
                Application.Current.Resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + values[i]));
            Refresh(true);
        }

        void Minimize(object s, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        void Maximize(object s, RoutedEventArgs e) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        void Exit(object s, RoutedEventArgs e) { Close(); }
        bool sidebarOpen;
        void SetSidebar(bool open, bool animate)
        {
            sidebarOpen = open;
            double from = Sidebar.Width;
            double target = open ? 200 : 0;
            Sidebar.BeginAnimation(WidthProperty, null);
            Sidebar.Width = target;
            Sidebar.IsHitTestVisible = open;
            Sidebar.Focusable = false;
            SidebarToggle.ToolTip = open ? "Collapse sidebar" : "Expand sidebar";
            if (!animate || !IsLoaded || !SystemParameters.ClientAreaAnimation || from == target)
            {
                Sidebar.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            Sidebar.Visibility = Visibility.Visible;
            var slide = new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            slide.Completed += (s,e) =>
            {
                if (!sidebarOpen && Sidebar.Width == 0) Sidebar.Visibility = Visibility.Collapsed;
            };
            Sidebar.BeginAnimation(WidthProperty, slide);
        }

        void Collapse(object s, RoutedEventArgs e)
        {
            SetSidebar(!sidebarOpen, true);
            if (ActualWidth < 900) return;
            collapsed = !sidebarOpen;
            Data.Collapsed = collapsed;
            Run(sessions.Save);
        }
        void ResizeDashboard(object sender, SizeChangedEventArgs e)
        {
            if (QuickButton == null) return;
            bool compact = Dashboard.ActualWidth < 720;
            ProxyArrow.Visibility = QuickButton.Visibility = ColumnButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            Overflow.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            TagFilter.Width = Dashboard.ActualWidth < 720 ? 85 : 122;
            Pane.Width = Dashboard.ActualWidth < 720 ? 210 : 260;
        }
        void MoreTools(object sender,RoutedEventArgs e)
        {
            var menu = Menu(Overflow);
            Item(menu,"Quick Profile",() => Quick(sender,e));
            Item(menu,"Create with proxy…",() => QuickProxy(sender,e));
            Item(menu,"Columns",() => Columns(sender,e));
            Item(menu,"Clear filters",() => ResetSearch(sender,e));
            menu.IsOpen = true;
        }
        void ResizeTable(object sender, SizeChangedEventArgs e) { LayoutColumns(); }
        void LayoutColumns()
        {
            if (Table == null || Table.Columns.Count < 10) return;
            double width = Table.ActualWidth;
            for (int i = 0; i < 9; i++)
            {
                bool hide = i == 3 && width < 950 || i == 7 && width < 790 || i == 4 && width < 690 ||
                    i == 5 && width < 590 || i == 8 && width < 490 || i == 1 && width < 360;
                if (i != 0 && i != 2 && i != 6 && Data.Hidden.Contains(i)) hide = true;
                Table.Columns[i].Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
            }
            for(int i=10;i<Table.Columns.Count;i++)
                Table.Columns[i].Visibility=Data.Metrics.Contains(i)?Visibility.Visible:Visibility.Collapsed;
            var columns = Table.Columns.Where(c => c.Visibility == Visibility.Visible).ToArray();
            double free = width - 18 - columns.Sum(c => c.MinWidth);
            double total = 0;
            foreach (int i in new[] {2,3,4,7})
                if (columns.Contains(Table.Columns[i])) total += i == 2 ? 2 : i == 7 ? 1.4 : 1;
            foreach (int i in new[] {2,3,4,7})
            {
                var col = Table.Columns[i];
                if (!columns.Contains(col)) continue;
                double weight = i == 2 ? 2 : i == 7 ? 1.4 : 1;
                col.Width = col.MinWidth + Math.Max(0,free) * weight / total;
            }
        }
        void Reordered(object s, DataGridColumnEventArgs e)
        {
            if (loading) return;
            Data.Order = Enumerable.Range(0,9).OrderBy(i => Table.Columns[i].DisplayIndex).ToList();
            Run(sessions.Save);
        }
    }
}
