using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Switcher
{
    internal sealed class ProxyManual : Expander
    {
        readonly TextBox endpoint=new TextBox { MaxLength=280 };
        readonly PasswordBox username=new PasswordBox { MaxLength=256 };
        readonly PasswordBox password=new PasswordBox { MaxLength=512 };
        readonly ComboBox scheme=new ComboBox { ItemsSource=new[]{"HTTP","HTTPS","SOCKS5"}, SelectedIndex=0 };
        readonly StackPanel fields=new StackPanel();

        public ProxyManual(Action<string,bool> parse)
        {
            Header="Manual entry";
            Content=fields;
            SetResourceReference(ForegroundProperty,"Ink");
            Add("Protocol",scheme);
            Add("Host and port",endpoint);
            Add("Username",username);
            Add("Password",password);
            var apply=new Button { Content="Use endpoint", Margin=new Thickness(0,4,0,0) };
            fields.Children.Add(apply);
            apply.Click+=(s,e)=>{
                var address=endpoint.Text;
                if (address.IndexOfAny(new[]{'@','/','?','#'})>=0 ||
                    !System.Text.RegularExpressions.Regex.IsMatch(address,@"^(\[[\da-fA-F:.]+\]|[a-zA-Z0-9.-]+):[0-9]+$"))
                {
                    parse("",true);
                    return;
                }
                string auth=username.Password.Length==0 && password.Password.Length==0 ? "" :
                    Uri.EscapeDataString(username.Password)+":"+Uri.EscapeDataString(password.Password)+"@";
                parse(scheme.SelectedItem.ToString().ToLowerInvariant()+"://"+auth+address,true);
                IsExpanded=false;
            };
            Collapsed+=(s,e)=>{username.Clear();password.Clear();endpoint.Clear();};
        }

        void Add(string label,Control input)
        {
            fields.Children.Add(new TextBlock { Text=label });
            AutomationProperties.SetName(input,label);
            if (input is PasswordBox)
            {
                input.MinHeight=30;
                input.SetResourceReference(BackgroundProperty,"Base");
                input.SetResourceReference(ForegroundProperty,"Ink");
            }
            fields.Children.Add(input);
        }
    }
}
