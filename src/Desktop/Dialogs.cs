using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Switcher
{
    public partial class MainWindow
    {
        public bool Dialog(string title, FrameworkElement content, string accept, bool destructive = false, Func<bool> validate = null)
        {
            var window = new Window
            {
                Owner = this, Title = title, Foreground = (Brush)FindResource("Ink"), FontSize = 14, FontFamily = FontFamily, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                Width = Math.Min(450, ActualWidth - 32), SizeToContent = SizeToContent.Height,
                MaxHeight = ActualHeight - 32
            };
            var panel = new DockPanel { Margin = new Thickness(24) };
            var heading = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,0,0,18) };
            DockPanel.SetDock(heading, Dock.Top);
            panel.Children.Add(heading);
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,18,0,0) };
            DockPanel.SetDock(footer, Dock.Bottom);
            panel.Children.Add(footer);
            if (accept != "OK")
                footer.Children.Add(new Button { Content = accept == "Discard" ? "Keep editing" : "Cancel", IsCancel = true, IsDefault = destructive });
            var save = new Button { Content = accept, IsDefault = !destructive, Margin = new Thickness(8,0,0,0) };
            save.Style = (Style)FindResource("PrimaryButton");
            if (destructive) save.Background = (Brush)FindResource("Danger");
            save.Click += (s,e) => window.DialogResult = true;
            if (validate != null)
            {
                save.IsEnabled = validate();
                var picker = content as ProxyPicker;
                if (picker != null) picker.Changed += () => save.IsEnabled = validate();
                content.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((s,e) => save.IsEnabled = validate()));
            }
            window.PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && !destructive && save.IsEnabled)
                {
                    e.Handled = true;
                    window.DialogResult = true;
                }
            };
            footer.Children.Add(save);
            panel.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            window.Content = new Border { Background = (Brush)FindResource("Panel"), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1), Child = panel };
            window.Loaded += (s,e) => { if (destructive) footer.Children[0].Focus(); else if (!content.Focus()) content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); };
            var notes = content as TextBox;
            if (notes != null && notes.AcceptsReturn)
            {
                string original = notes.Text;
                window.Closing += (s,e) =>
                {
                    if (window.DialogResult != true && original != notes.Text)
                        e.Cancel = MessageBox.Show(window,"Discard unsaved notes?",title,MessageBoxButton.YesNo,
                            MessageBoxImage.Warning,MessageBoxResult.No) != MessageBoxResult.Yes;
                };
            }
            return window.ShowDialog() == true;
        }

        public void Error(string message)
        {
            Dialog("Tymra", new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, "OK");
        }

        public string Prompt(string title, string value, int length)
        {
            var field = new TextBox { Text = value, MaxLength = length };
            return Dialog(title, field, "Save",false,() => field.Text.Trim().Length > 0) ? field.Text.Trim() : null;
        }

        void NewFolder(object s, RoutedEventArgs e) { Run(() => ChangeFolder(null)); }
        void FolderMenu(object s, MouseButtonEventArgs e)
        {
            var row = ItemsControl.ContainerFromElement(Views,e.OriginalSource as DependencyObject) as ListBoxItem;
            if (row == null || Views.Items.IndexOf(row.Content) < 3) return;
            OpenFolderMenu(row);
            e.Handled = true;
        }

        void OpenFolderMenu(ListBoxItem row)
        {
            var folder = (string)row.Content;
            var menu = Menu(row);
            menu.Items.Add(new MenuItem { Header = folder, IsEnabled = false });
            Item(menu,"Rename folder",() => ChangeFolder(folder));
            Item(menu,"Remove folder",() =>
            {
                if (!Dialog("Remove folder",new TextBlock { Text = folder + " · " + sessions.Profiles.Count(p => Data.For(p).Folders.Contains(folder)) + " profiles\nProfiles will stay in All Profiles.", TextWrapping = TextWrapping.Wrap },"Remove",true)) return;
                Data.Folders.Remove(folder);
                UpdateFolders(folder,null);
                Save();
            });
            menu.IsOpen = true;
        }

        void UpdateFolders(string old, string replacement)
        {
            foreach (var list in Data.Entries.Values.SelectMany(d => new[] {d.Folders,d.Options.Folders}).Concat(Data.Templates.Values.Select(t => t.Folders)))
                if (list.Remove(old) && replacement != null) list.Add(replacement);
        }

        void ChangeFolder(string old)
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "Folder name" });
            var field = new TextBox { Text = old ?? "", MaxLength = 48 };
            field.GotKeyboardFocus += (s,e) => field.SelectAll();
            panel.Children.Add(field);
            var reason = new TextBlock { Foreground = (Brush)FindResource("Danger") };
            panel.Children.Add(reason);
            System.Windows.Automation.AutomationProperties.SetName(field,"Folder name");
            System.Windows.Automation.AutomationProperties.SetLiveSetting(reason,System.Windows.Automation.AutomationLiveSetting.Assertive);
            if (!Dialog(old == null ? "New folder" : "Rename folder",panel,"Save",false,() =>
            {
                string input = field.Text.Trim();
                reason.Text = input == old ? "Enter a different name." :
                    Views.Items.Cast<string>().Contains(input,StringComparer.OrdinalIgnoreCase) ?
                    "Name already used. Choose another." : "";
                return input.Length > 0 && reason.Text.Length == 0;
            })) return;
            string name = field.Text.Trim();
            if (name.Length == 0 || Views.Items.Cast<string>().Any(f => f != old && f.Equals(name,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Choose a unique folder name.");
            if (old == null) Data.Folders.Add(name);
            else
            {
                Data.Folders[Data.Folders.IndexOf(old)] = name;
                UpdateFolders(old,name);
            }
            Save();
            Views.SelectedItem = name;
        }

        static string ProfileCount(int count)
        {
            return count + (count == 1 ? " profile" : " profiles");
        }

        void Organize(Profile[] items)
        {
            if(!items.All(p=>Allow(p))) return;
            if (Data.Folders.Count == 0) { ChangeFolder(null); if (Data.Folders.Count == 0) return; }
            var panel = new StackPanel();
            var choice = new ComboBox { ItemsSource = Data.Folders, SelectedIndex = 0 };
            panel.Children.Add(new TextBlock { Text = "Add to folder · keeps other memberships\nCurrent: " +
                string.Join(", ",items.SelectMany(p => Data.For(p).Folders).Distinct()), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(choice);
            var move = new CheckBox { Content = "Move from " + Folder, Margin = new Thickness(0,14,0,0) };
            if (Folder != null)
            {
                panel.Children.Add(move);
                Action update = () =>
                {
                    move.IsEnabled = (string)choice.SelectedItem != Folder;
                    if (!move.IsEnabled) move.IsChecked = false;
                };
                choice.SelectionChanged += (s,e) => update();
                update();
            }
            if (!Dialog("Organize " + ProfileCount(items.Length),panel,"Apply")) return;
            var destination = (string)choice.SelectedItem;
            if (move.IsChecked == true && destination == Folder) { Error("Choose a different folder."); return; }
            foreach (var p in items)
            {
                var folders = Data.For(p).Folders;
                if (!folders.Contains(destination)) folders.Add(destination);
                Data.For(p).Options.Folders = folders.ToList();
            }
            sessions.Save();
            if (move.IsChecked == true)
            {
                foreach (var p in items)
                {
                    Data.For(p).Folders.Remove(Folder);
                    Data.For(p).Options.Folders.Remove(Folder);
                }
            }
            Save();
        }

        public static string[] ParseTags(string input)
        {
            return input.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        void Tags(Profile[] items)
        {
            if(!items.All(p=>Allow(p))) return;
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "Tags separated by commas", Margin = new Thickness(0,0,0,8) });
            var field = new TextBox { MaxLength = 500 };
            panel.Children.Add(field);
            var chips = new WrapPanel();
            panel.Children.Add(chips);
            field.TextChanged += (s,e) =>
            {
                chips.Children.Clear();
                var values = ParseTags(field.Text);
                foreach (var tag in values)
                {
                    var chip = new Button { Content = tag + "  ×", Margin = new Thickness(0,4,4,0) };
                    chip.Click += (source,args) => field.Text = string.Join(", ",values.Where(t => t != tag));
                    chips.Children.Add(chip);
                }
            };
            var mode = new ComboBox { ItemsSource = new[] { "Add tags", "Remove tags" },
                SelectedIndex = 0, Margin = new Thickness(0,14,0,0) };
            panel.Children.Add(mode);
            if (!Dialog("Tags · " + ProfileCount(items.Length),panel,"Apply",false,() => ParseTags(field.Text).Length > 0)) return;
            var tags = ParseTags(field.Text);
            if (tags.Length == 0) { Error("Enter a tag."); return; }
            foreach (var p in items)
            {
                var d = Data.For(p);
                d.Tags = (mode.SelectedIndex == 1 ? d.Tags.Except(tags,StringComparer.OrdinalIgnoreCase) :
                    d.Tags.Union(tags,StringComparer.OrdinalIgnoreCase)).ToList();
            }
            Save();
        }
    }
}