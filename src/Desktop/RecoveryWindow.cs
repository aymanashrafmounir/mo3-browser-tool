using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Switcher
{
    public sealed class RecoveryWindow : Window
    {
        public RecoveryWindow(Exception error)
        {
            Title = "Tymra · Read-only recovery";
            Width = 560;
            Height = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var panel = new DockPanel { Margin = new Thickness(24) };
            var reason = new TextBlock {
                Text = "Read-only mode\n" + error.Message +
                    "\nNo changes will be saved. Close other managers, verify folder permissions or restore your backup before reopening.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,16) };
            DockPanel.SetDock(reason,Dock.Top);
            panel.Children.Add(reason);
            var list = new ListBox();
            panel.Children.Add(list);
            Content = panel;
            Loaded += async (s,e) =>
            {
                try
                {
                    if (Directory.Exists(Profile.Root))
                        list.ItemsSource = await System.Threading.Tasks.Task.Run(() => Profile.Load().Select(p => p.Name).ToList());
                }
                catch (Exception ex) { reason.Text += "\n" + ex.Message; }
            };
        }
    }
}
