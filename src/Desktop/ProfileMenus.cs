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
        ContextMenu Menu(FrameworkElement anchor)
        {
            var menu = new ContextMenu { PlacementTarget = anchor };
            return menu;
        }

        MenuItem Item(ContextMenu menu, string caption, Action action)
        {
            var item = new MenuItem { Header = caption };
            item.Click += (s,e) => Run(action);
            menu.Items.Add(item);
            return item;
        }

        void Columns(object sender, RoutedEventArgs e)
        {
            var menu = Menu((Button)sender);
            foreach (int i in new[] {1,3,4,5,7,8})
            {
                var item = Item(menu, i == 1 ? "Favorite" : Table.Columns[i].Header.ToString(), () =>
                {
                    if (!Data.Hidden.Remove(i)) Data.Hidden.Add(i);
                    LayoutColumns();
                    sessions.Save();
                });
                item.IsChecked = !Data.Hidden.Contains(i);
                item.StaysOpenOnClick = true;
                item.IsCheckable = true;
            }
            Item(menu,"Reset defaults",() =>
            {
                Data.Hidden.Clear();
                int at = 0;
                foreach (int id in new[] {0,1,2,6,5,8,4,7,3}) Table.Columns[id].DisplayIndex = at++;
                LayoutColumns();
                sessions.Save();
            });
            menu.IsOpen = true;
        }

        void MenuKeys(object sender,KeyEventArgs e)
        {
            bool menu = e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift);
            if (Views.IsKeyboardFocusWithin && Views.SelectedIndex >= 3 && menu)
            {
                var box = Views.ItemContainerGenerator.ContainerFromIndex(Views.SelectedIndex) as ListBoxItem;
                if (box != null) OpenFolderMenu(box);
                e.Handled = true;
            }
            var row = Table.SelectedItem as ProfileRow;
            if (!Table.IsKeyboardFocusWithin || row == null) return;
            if (menu)
            {
                ShowMenu(Table,new[] { row.Profile },true);
                e.Handled = true;
            }
            if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control)
            {
                row.Data.Favorite = !row.Data.Favorite;
                Run(Save);
                e.Handled = true;
            }
        }

        void RightClick(object sender, MouseButtonEventArgs e)
        {
            var row = ItemsControl.ContainerFromElement(Table, e.OriginalSource as DependencyObject) as DataGridRow;
            if (row == null) return;
            ShowMenu(row, new[] { ((ProfileRow)row.Item).Profile }, true);
            e.Handled = true;
        }

        void RowMenu(object s, RoutedEventArgs e) { ShowMenu((Button)s,new[] {Row(s)},true); }
        void BulkMenu(object s, RoutedEventArgs e) { ShowMenu((Button)s,Selected,false); }

        void ShowMenu(FrameworkElement anchor, Profile[] items, bool single)
        {
            var menu = Menu(anchor);
            if (single)
            {
                var p = items[0];
                Item(menu,"Edit",() => OpenEditor(p,false));
                Item(menu,"Edit notes",() => EditNote(null,null,p));
                Item(menu,"Copy profile",() => OpenEditor(p,true));
                Item(menu,"Verify",() => sessions.Verify(p)).IsEnabled = sessions.CanVerify(p);
                if (sessions.State(p) == "Closed")
                    Item(menu,"Start",() => sessions.Start(items)).IsEnabled = sessions.CanStart(p);
                else Item(menu,p.Pid == 0 ? "Cancel queued start" : "Stop",() => sessions.Stop(items));
            }
            Item(menu,"Organize folders",() => Organize(items));
            Item(menu,"Manage tags",() => Tags(items));
            foreach (bool add in new[] {true,false})
                if (items.Any(p => Data.For(p).Favorite != add)) Item(menu,add ? "Add to Favorites" : "Remove from Favorites",() =>
                {
                    foreach (var p in items) Data.For(p).Favorite = add;
                    Save();
                });
            if (Folder != null)
                Item(menu,"Remove from folder",() =>
                {
                    foreach (var p in items)
                    {
                        Data.For(p).Folders.Remove(Folder);
                        Data.For(p).Options.Folders.Remove(Folder);
                    }
                    Save();
                });
            Item(menu,"Clean cache",() => sessions.CleanOrDelete(items,false)).IsEnabled = items.Any(sessions.CanClean);
            if (Views.SelectedIndex == 0)
                Item(menu,"Delete permanently",() => Delete(items)).IsEnabled = items.Any(sessions.CanDelete);
            menu.IsOpen = true;
        }

        void Delete(Profile[] items)
        {
            var targets = items.Where(sessions.CanDelete).ToArray();
            var text = "Permanently delete " + ProfileCount(targets.Length) + " and all associated data?\n\n" + string.Join("\n",targets.Select(p => p.Name)) +
                (items.Length == targets.Length ? "" : "\n\nExcluded:\n" +
                    string.Join("\n",items.Except(targets).Select(p => p.Name + " · " + sessions.State(p))));
            if (Dialog("Delete permanently",new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },"Delete",true))
            {
                sessions.CleanOrDelete(targets,true);
                Reload();
            }
        }

    }
}
