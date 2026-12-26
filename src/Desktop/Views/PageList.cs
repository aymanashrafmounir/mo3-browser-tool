using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Collections.ObjectModel;
using Microsoft.Win32;

namespace Switcher
{
    internal static class PageList
    {
        internal static bool Edit(Window owner,Settings settings)
        {
            var w=new ToolWindow(owner,"Startup pages");
            var pages=new ObservableCollection<StartupPage>(StartupPage.Read(settings));
            var mode=w.Field("On startup",new ComboBox {ItemsSource=StartupPage.Modes,
                SelectedIndex=settings.Mode<0 ? (pages.Count==0?0:2) : settings.Mode});
            var list=w.Field("Pages · drag to reorder",new ListBox {Height=146,AllowDrop=true});
            var input=w.Field("Address or list · one HTTP or HTTPS URL per line",
                new TextBox {AcceptsReturn=true,Height=84,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var enabled=w.Toggle("Enabled",true);
            Action<int> refresh=i=>{
                list.ItemsSource=pages.Select(p=>(p.Enabled?"✓  ":"○  ")+p.Address).ToArray();
                list.SelectedIndex=i;
            };
            list.SelectionChanged+=(s,e)=>{
                int i=list.SelectedIndex;
                if(i<0) return;
                input.Text=pages[i].Address;
                enabled.IsChecked=pages[i].Enabled;
            };
            int drag=-1;
            Point start=new Point();
            list.PreviewMouseLeftButtonDown+=(s,e)=>{
                start=e.GetPosition(list);
                var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject);
                drag=item==null ? -1 : list.ItemContainerGenerator.IndexFromContainer(item);
            };
            list.PreviewMouseMove+=(s,e)=>{
                if(drag>=0 && e.LeftButton==MouseButtonState.Pressed && (e.GetPosition(list)-start).Length>6)
                {
                    DragDrop.DoDragDrop(list,list,DragDropEffects.Move);
                    drag=-1;
                }
            };
            Action<int,int> move=(a,b)=>{
                if(a>=0 && b>=0 && b<pages.Count) { pages.Move(a,b); refresh(b); }
            };
            list.Drop+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject);
                if(item!=null && e.Data.GetData(typeof(ListBox))==list) move(drag,list.ItemContainerGenerator.IndexFromContainer(item));
            };
            Action<string[],int> add=(lines,replace)=>{
                var copy=pages.Select(p=>p.Copy()).ToList();
                int index=replace<0?copy.Count:replace;
                if(replace>=0) copy.RemoveAt(replace);
                foreach(var line in lines.Where(x=>!string.IsNullOrWhiteSpace(x)))
                    copy.Insert(index++,new StartupPage {Address=StartupPage.Normalize(line),Enabled=enabled.IsChecked==true});
                if(index==(replace<0?pages.Count:replace)) throw new IOException("Enter an address.");
                new Settings {Pages=copy}.Page();
                pages=new ObservableCollection<StartupPage>(copy);
                mode.SelectedIndex=2;
                refresh(index-1);
                input.Clear();
                input.Focus();
            };
            w.Command("Add",()=>add(input.Text.Replace("\r","").Split('\n'),-1));
            w.Command("Update",()=>{
                if(list.SelectedIndex<0) throw new IOException("Select a page.");
                add(input.Text.Replace("\r","").Split('\n'),list.SelectedIndex);
            });
            w.Command("Remove",()=>{if(list.SelectedIndex>=0) { pages.RemoveAt(list.SelectedIndex);refresh(-1);input.Clear(); }});
            w.Command("↑ Up",()=>move(list.SelectedIndex,list.SelectedIndex-1));
            w.Command("↓ Down",()=>move(list.SelectedIndex,list.SelectedIndex+1));
            w.Command("Test URL",()=>{
                if(input.Text.Length==0 && list.SelectedIndex<0) throw new IOException("Select a page or type an address.");
                string url=StartupPage.Normalize(input.Text.Length>0 ? input.Text : pages[list.SelectedIndex].Address);
                if(w.Confirm("Open this URL in your Windows default browser, outside this profile?\n"+url))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
            });
            w.Command("Import",()=>{
                var file=new OpenFileDialog {Filter="URL list|*.txt"};
                if(file.ShowDialog(w)!=true) return;
                if(new FileInfo(file.FileName).Length>262144) throw new IOException("File too large.");
                add(File.ReadAllLines(file.FileName),-1);
            });
            w.Command("Export",()=>{
                var file=new SaveFileDialog {Filter="URL list|*.txt"};
                if(file.ShowDialog(w)==true) File.WriteAllLines(file.FileName,pages.Select(p=>p.Address));
            });
            w.Command("Apply",()=>{
                var next=settings.Copy();
                next.Pages=pages.ToList();
                next.StartPage="";
                next.Mode=mode.SelectedIndex;
                next.Page();
                settings.Mode=next.Mode;
                settings.Pages=next.Pages;
                settings.StartPage=pages.Count>0 ? pages[0].Address : "";
                w.Finish();
            },true);
            refresh(-1);
            w.ShowDialog();
            return w.Accepted;
        }
    }
}
