using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Threading;

namespace Switcher
{
    internal sealed class ToolWindow : Window
    {
        internal readonly StackPanel Body = new StackPanel();
        internal readonly WrapPanel Commands = new WrapPanel();
        internal readonly TextBlock Status = Label("");
        internal readonly Button CancelOperation = new Button { Content="Cancel operation",Visibility=Visibility.Collapsed };
        internal bool Accepted;
        CancellationTokenSource pending;

        internal ToolWindow(Window owner,string title,int width=690)
        {
            Owner=owner;
            Title=title;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Width=Math.Min(width,SystemParameters.WorkArea.Width);
            Height=Math.Min(720,SystemParameters.WorkArea.Height);
            MinWidth=380;
            MinHeight=350;
            SetResourceReference(BackgroundProperty,"Panel");
            SetResourceReference(ForegroundProperty,"Ink");
            FontFamily=owner.FontFamily;
            FontSize=14;
            UseLayoutRounding=true;
            var panel=new DockPanel { Margin=new Thickness(20) };
            var caption=Label(title);
            caption.FontSize=21;
            caption.FontWeight=FontWeights.SemiBold;
            Add(panel,caption,Dock.Top);
            Add(panel,Commands,Dock.Bottom);
            Add(panel,CancelOperation,Dock.Bottom);
            Status.SetResourceReference(ForegroundProperty,"Muted");
            AutomationProperties.SetLiveSetting(Status,AutomationLiveSetting.Polite);
            Add(panel,Status,Dock.Bottom);
            panel.Children.Add(new ScrollViewer { Content=Body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
            Content=panel;
            CancelOperation.Click+=(s,e)=>{ if(pending!=null) pending.Cancel(); };
            Closing+=(s,e)=>{ if(pending!=null) { pending.Cancel(); e.Cancel=true; } };
            PreviewKeyDown+=(s,e)=>{ if(e.Key==System.Windows.Input.Key.Escape) Close(); };
        }
        internal static void Add(DockPanel host,UIElement child,Dock side)
        {
            DockPanel.SetDock(child,side);
            host.Children.Add(child);
        }
        internal static TextBlock Label(string text)
        {
            return new TextBlock {Text=text, TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6)};
        }
        internal T Field<T>(string name,T control) where T:FrameworkElement
        {
            AutomationProperties.SetName(control,name);
            Body.Children.Add(Label(name));
            Body.Children.Add(control);
            return control;
        }
        internal TextBox Input(string name,string value="",int length=512)
        {
            return Field(name,new TextBox { Text=value??"",MaxLength=length });
        }
        internal CheckBox Toggle(string name,bool on)
        {
            var box=new CheckBox { Content=name,IsChecked=on,Margin=new Thickness(0,10,0,6) };
            Body.Children.Add(box);
            return box;
        }
        internal Button Command(string text,Action action,bool primary=false,Panel host=null)
        {
            var b=new Button {Content=text,Margin=new Thickness(0,8,8,0)};
            if(primary) b.Style=(Style)FindResource("PrimaryButton");
            b.Click+=(s,e)=>{
                try { action(); }
                catch(Exception ex) { Status.Text=ex.Message; }
            };
            (host??Commands).Children.Add(b);
            return b;
        }
        internal void Finish() { Accepted=true; Close(); }
        internal bool Confirm(string message)
        {
            return MessageBox.Show(this,message,Title,MessageBoxButton.OKCancel,MessageBoxImage.Warning,
                MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        internal async Task Work(Func<CancellationToken,string> action,Action done=null)
        {
            if(pending!=null) return;
            pending=new CancellationTokenSource();
            Body.IsEnabled=Commands.IsEnabled=false;
            CancelOperation.Visibility=Visibility.Visible;
            Status.Text="Working…";
            try
            {
                Status.Text=await Task.Run(()=>action(pending.Token));
                if(done!=null) done();
            }
            catch(OperationCanceledException) { Status.Text="Canceled"; }
            catch(Exception error) { Status.Text=error.Message; }
            finally
            {
                Body.IsEnabled=Commands.IsEnabled=true;
                CancelOperation.Visibility=Visibility.Collapsed;
                pending.Dispose();
                pending=null;
            }
        }
    }
}
