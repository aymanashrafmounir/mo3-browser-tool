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
            foreach(int i in new[]{10,11,12})
            {
                var option=Item(menu,Table.Columns[i].Header.ToString(),()=>{
                    if(!Data.Metrics.Remove(i)) Data.Metrics.Add(i);
                    LayoutColumns();
                    SamplingInterval();
                    sessions.Save();
                });
                option.IsChecked=Data.Metrics.Contains(i);
                option.IsCheckable=true;
            }
            Item(menu,"Reset defaults",() =>
            {
                Data.Hidden.Clear();
                Data.Metrics.Clear();
                SamplingInterval();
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
                if(!Allow(row.Profile)) return;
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
            if(single)
            {
                Item(menu,"Security…",()=>Protect(items[0]));
                Item(menu,"Lock now",()=>sessions.Access.Lock(Data.For(items[0]).Guard)).IsEnabled=Data.For(items[0]).Guard.Mode!=0;
            }
            if (single)
            {
                var p = items[0];
                if(Data.For(p).BrowserFamily==null && System.IO.Directory.Exists(p.Data))
                    Item(menu,"Confirm previous browser…",()=>ConfirmPreviousBrowser(p));
                Item(menu,"Edit",() => OpenEditor(p,false));
                Item(menu,"Copy to another browser…",()=>OpenEditor(p,true));
                Item(menu,"Save as template",()=>{if(Allow(p,true)) SaveAsTemplate(p);});
                Item(menu,"Open startup pages again",()=>{if(Allow(p)) ReopenPages(p);}).IsEnabled=p.Pid!=0;
                Item(menu,"Edit notes",() => EditNote(null,null,p));
                Item(menu,"Copy profile",() => OpenEditor(p,true));
                Item(menu,"Verify",() => sessions.Verify(p)).IsEnabled = sessions.CanVerify(p);
                if (sessions.State(p) == "Closed")
                    Item(menu,"Start",() => sessions.Start(items)).IsEnabled = sessions.CanStart(p);
                else Item(menu,p.Pid == 0 ? "Cancel queued start" : "Stop",() => sessions.Stop(items));
            }
            Item(menu,"Desktop shortcuts…",()=>Shortcuts(items));
            if(single && items[0].Pid!=0) Item(menu,"Focus window",()=>FocusProfile(items[0]));
            Item(menu,"Organize folders",() => Organize(items));
            Item(menu,"Manage tags",() => Tags(items));
            foreach (bool add in new[] {true,false})
                if (items.Any(p => Data.For(p).Favorite != add))
                    Item(menu,(add ? "Add to Favorites" : "Remove from Favorites") +
                        (single ? "" : " (" + items.Count(p => Data.For(p).Favorite != add) + ")"),() =>
                {
                    if(!items.All(p=>Allow(p))) return;
                    foreach (var p in items) Data.For(p).Favorite = add;
                    Save();
                });
            if (Folder != null)
                Item(menu,"Remove from folder",() =>
                {
                    if(!items.All(p=>Allow(p))) return;
                    foreach (var p in items)
                    {
                        Data.For(p).Folders.Remove(Folder);
                        Data.For(p).Options.Folders.Remove(Folder);
                    }
                    Save();
                });
            menu.Items.Add(new Separator());
            int eligible = items.Count(sessions.CanClean);
            if (eligible < items.Length)
                menu.Items.Add(new MenuItem { Header = (items.Length - eligible) + " active, queued or unavailable", IsEnabled = false });
            Item(menu,"Clean cache (" + eligible + ")",() => ShowCleanup(items)).IsEnabled = eligible > 0;
            if (Views.SelectedIndex == 0)
                Item(menu,"Move to Recycle Bin",() => Delete(items)).IsEnabled = items.Any(sessions.CanDelete);
            if (single) Item(menu,"Proxy…",() => ShowProxy(items[0])).IsEnabled = sessions.CanProxy(items[0]);
            menu.IsOpen = true;
        }

        async void RunBatch(Profile[] items,bool delete)
        {
            if (sessions.Busy || (delete && Views.SelectedIndex != 0)) return;
            if(!items.All(p=>Allow(p))) return;
            var batch = new ProfileBatch(sessions,delete);
            sessions.Pause();
            Dashboard.IsEnabled = Sidebar.IsEnabled = Theme.IsEnabled = BrowserButton.IsEnabled = false;
            var cancel = new System.Threading.CancellationTokenSource();
            CancelBatch.Visibility = Visibility.Visible;
            RoutedEventHandler cancelClick = (sender,args) => cancel.Cancel();
            CancelBatch.Click += cancelClick;
            try
            {
                await batch.Apply(items,cancel.Token,new Progress<string>(text => Feedback.Text = text));
                sessions.Feedback = batch.ToString();
                if(delete && batch.Completed>0) RememberDeletion(items);
            }
            catch (Exception error) { sessions.Feedback = "Catalog write failed. " + error.Message; }
            finally
            {
                CancelBatch.Visibility = Visibility.Collapsed;
                CancelBatch.Click -= cancelClick;
                cancel.Dispose();
                Dashboard.IsEnabled = Sidebar.IsEnabled = Theme.IsEnabled = BrowserButton.IsEnabled = true;
                sessions.Resume();
                Reload();
            }
            if (batch.Failed.Count > 0 && Dialog(batch.ToString(),new TextBlock
                { Text = string.Join("\n",batch.Report), TextWrapping = TextWrapping.Wrap },"Retry failed",delete))
            {
                if (delete) Delete(batch.Failed.ToArray());
                else RunBatch(batch.Failed.ToArray(),false);
            }
        }

        void Delete(Profile[] items)
        {
            var targets = items.Where(sessions.CanDelete).ToArray();
            if(!targets.All(p=>Allow(p,true))) return;
            var text = "Move " + ProfileCount(targets.Length) + " to the Recycle Bin? Automatic removal after 7 days, on " + DateTime.Now.AddHours(168).ToString("g") + ".\n\n" + string.Join("\n",targets.Select(p => p.Name)) +
                (items.Length == targets.Length ? "" : "\n\nExcluded:\n" +
                    string.Join("\n",items.Except(targets).Select(p => p.Name + " · " + sessions.State(p))));
            if (Dialog("Move to Recycle Bin",new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },"Delete",true))
            {
                RunBatch(targets,true);
            }
        }

    }
}
