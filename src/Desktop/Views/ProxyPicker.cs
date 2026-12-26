using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Switcher
{
    public sealed class ProxyPicker : StackPanel
    {
        readonly PasswordBox paste=new PasswordBox { MaxLength=2049, MinHeight=30, Padding=new Thickness(4) };
        readonly ComboBox entries=new ComboBox();
        readonly ComboBox protocol=new ComboBox { ItemsSource=new[]{"HTTP","HTTPS","SOCKS5"} };
        readonly Button check=new Button { Content="Check" };
        readonly Button remove=new Button { Content="Remove" };
        readonly Button import=new Button { Content="Import .txt" };
        readonly CheckBox batch=new CheckBox { Content="One per profile" };
        readonly TextBlock label=new TextBlock { TextWrapping=TextWrapping.Wrap };
        readonly TextBlock warning=new TextBlock { TextWrapping=TextWrapping.Wrap };
        readonly TextBlock message=new TextBlock { TextWrapping=TextWrapping.Wrap };
        ProxyRoute[] routes=new ProxyRoute[0];
        CancellationTokenSource pending;
        bool updating,invalid;
        int count=1;
        int version;
        public bool Dirty { get; private set; }
        public event Action Changed;
        public bool Ready { get { return !invalid && (routes.Length==0 ||
            (count==1?entries.SelectedIndex>=0:routes.Length==count && batch.IsChecked==true)); } }

        public ProxyPicker()
        {
            Children.Add(new TextBlock { Text="Proxy · paste endpoint", Margin=new Thickness(0,8,0,4) });
            AutomationProperties.SetName(paste,"Paste proxy");
            AutomationProperties.SetName(entries,"Choose one proxy");
            AutomationProperties.SetName(protocol,"Proxy protocol");
            paste.SetResourceReference(Control.BackgroundProperty,"Base");
            paste.SetResourceReference(Control.ForegroundProperty,"Ink");
            paste.SetResourceReference(Control.BorderBrushProperty,"Line");
            var row=new DockPanel();
            DockPanel.SetDock(protocol,Dock.Right);
            row.Children.Add(protocol);
            row.Children.Add(paste);
            Children.Add(row);
            Children.Add(entries);
            Children.Add(label);
            Children.Add(batch);
            var actions=new WrapPanel { Margin=new Thickness(0,4,0,4) };
            foreach(var button in new[]{import,check,remove}) actions.Children.Add(button);
            Children.Add(actions);
            Children.Add(new ProxyManual(Parse));
            Children.Add(warning);
            Children.Add(message);
            DataObject.AddPastingHandler(paste,(s,e)=>{
                e.CancelCommand();
                var text=e.DataObject.GetData(DataFormats.UnicodeText) as string;
                Parse(text??"");
            });
            paste.PasswordChanged+=(s,e)=>{if(!updating) Parse(paste.Password,false);};
            entries.SelectionChanged+=(s,e)=>{if(!updating) Update();};
            batch.Click+=(s,e)=>Update();
            protocol.SelectionChanged+=(s,e)=>{
                if (updating || Current==null || protocol.SelectedItem==null) return;
                try
                {
                    routes[entries.SelectedIndex]=Current.WithProtocol(protocol.SelectedItem.ToString().ToLowerInvariant());
                    updating=true;
                    entries.Items.Refresh();
                    updating=false;
                    Update();
                }
                catch (FormatException error) { Update(); message.Text=error.Message; }
            };
            import.Click+=Import;
            remove.Click+=(s,e)=>Set(new ProxyRoute[0],true);
            check.Click+=Check;
            Unloaded+=(s,e)=>Invalidate();
            Set(routes,true);
            Dirty=false;
        }

        ProxyRoute Current { get { return entries.SelectedItem as ProxyRoute; } }

        public async void Load(Profile profile)
        {
            if (profile==null) return;
            label.Text="Loading proxy…";
            int stamp=version;
            try
            {
                var route=await Task.Run(()=>ProxyRoute.Load(profile.Folder));
                if (stamp!=version || Dirty) return;
                if (route==null) { Render(); return; }
                Set(new[]{route},true,false);
            }
            catch
            {
                if(stamp==version) label.Text="Locked. Re-enter proxy or explicitly remove it.";
            }
        }

        public void Quantity(int value)
        {
            if(count==value)return;
            if(pending!=null)Invalidate();
            count=value;
            batch.IsChecked=false;
            Render();
        }

        public ProxyRoute[] Selection()
        {
            if(!Ready) throw new InvalidOperationException("Choose one proxy or match quantity and confirm One per profile.");
            if(routes.Length==0)return null;
            return count==1?new[]{Current}:routes.ToArray();
        }

        async void Import(object sender,RoutedEventArgs args)
        {
            var picker=new OpenFileDialog { Filter="Text files|*.txt" };
            if(picker.ShowDialog()!=true)return;
            Invalidate();
            int stamp=version;
            invalid=true;
            Update(false);
            try
            {
                var file=picker.FileName;
                var items=await Task.Run(()=>ProxyRoute.FromFile(file));
                if(stamp==version)Set(items,true);
            }
            catch(Exception error)
            {
                if(stamp==version)Fail(error);
            }
        }

        internal void Parse(string text,bool clear=true)
        {
            try { Set(ProxyRoute.Import(text),clear); }
            catch(Exception error) { Fail(error); }
        }

        void Fail(Exception error)
        {
            invalid=true;
            Update();
            message.Text=error is FormatException?error.Message:"Cannot read a bounded UTF-8 text file.";
        }

        void Set(ProxyRoute[] values,bool clear,bool changed=true)
        {
            updating=true;
            invalid=false;
            if(clear)paste.Clear();
            routes=values;
            entries.ItemsSource=values;
            entries.SelectedIndex=values.Length==1?0:-1;
            batch.IsChecked=false;
            updating=false;
            if (changed) Update(); else Render();
        }

        void Invalidate()
        {
            version++;
            if(pending!=null)pending.Cancel();
            pending=null;
            check.Content="Check";
        }

        void Update(bool invalidate=true)
        {
            if(invalidate)Invalidate();
            Dirty=true;
            Render();
            if(Changed!=null)Changed();
        }

        void Render()
        {
            updating=true;
            entries.Visibility=routes.Length>1?Visibility.Visible:Visibility.Collapsed;
            batch.Visibility=count>1 && count==routes.Length?Visibility.Visible:Visibility.Collapsed;
            protocol.SelectedItem=Current==null?"HTTP":Current.Protocol.ToUpperInvariant();
            protocol.IsEnabled=Current!=null;
            check.IsEnabled=Current!=null && !invalid;
            label.Text=Current!=null?Current.ToString():routes.Length==0?"System default":"Choose one of "+routes.Length;
            message.Text=count>1 && routes.Length!=0 && count!=routes.Length?"Match quantity and proxy count.":"";
            warning.Text=
                routes.Any(r=>r.Authenticated && r.Protocol=="http")?"HTTP sends credentials without transport encryption.":"";
            updating=false;
        }

        async void Check(object sender,RoutedEventArgs args)
        {
            if(pending!=null){Invalidate();Render();return;}
            var route=Current;
            if(route==null)return;
            using(var token=new CancellationTokenSource())
            {
                pending=token;
                check.Content="Cancel";
                message.Text="Checking via tymra.aymanashraf.me…";
                var result=await Task.Run(()=>ProxyCheck.Run(route,token.Token));
                if(pending!=token)return;
                pending=null;
                check.Content="Check";
                message.Text=result;
            }
        }
    }
}
