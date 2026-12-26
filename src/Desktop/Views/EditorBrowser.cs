using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Switcher
{
    public partial class ProfileEditor
    {
        Settings extra=new Settings();
        internal void ApplyTemplate(string key)
        {
            TemplateChoice.SelectedItem=key;
        }
        void SyncBrowser()
        {
            bool firefox=(FamilyChoice.SelectedIndex<=0?BrowserChoice.Family:(string)FamilyChoice.SelectedItem)=="Firefox";
            LanguageChoice.IsEnabled=SizeChoice.IsEnabled=Lock0.IsEnabled=Lock3.IsEnabled=!firefox;
            if(!firefox) return;
            bool wasLoading=loading;
            loading=true;
            LanguageChoice.SelectedItem="System";
            SizeChoice.SelectedItem="Default";
            if(extra.Mode==3)
            {
                extra.Mode=0;
                EditPages.Content="Browser default · manage pages";
            }
            loading=wasLoading;
        }
        void LoadExtras(Settings value)
        {
            extra=value.Copy();
            FamilyChoice.SelectedItem=value.Browser??"Default";
            FamilyChoice.IsEnabled=model.Editing==null;
            Startup.IsReadOnly=value.Mode>=0;
            EditPages.Content=value.Mode>=0?StartupPage.Modes[value.Mode]+" · "+StartupPage.Read(value).Count:"Manage startup pages";
        }
        void PagesClick(object sender,RoutedEventArgs args)
        {
            var s=Read();
            if(!PageList.Edit(owner,s)) return;
            loading=true;
            LoadExtras(s);
            Startup.Text=s.StartPage;
            loading=false;
            Changed(null,null);
        }
        void ChooseTemplate(Settings t)
        {
            Fill(t);
            if(model.Editing!=null)
            {
                FamilyChoice.SelectedItem=sessions.Data.For(model.Editing).BrowserFamily??previous.Browser??"Default";
                return;
            }
            if(!String.IsNullOrWhiteSpace(t.Pattern)) ProfileName.Text=t.Pattern;
            Tags.Text=t.DefaultTags??"";
            Notes.Text=t.DefaultNote??"";
            if(!String.IsNullOrEmpty(t.ProxyReference)) Proxy.Parse(t.ProxyReference);
            model.Name=ProfileName.Text;
        }
        Settings ReadTemplate()
        {
            var result=Read();
            result.DefaultNote=Notes.Text;
            result.DefaultTags=Tags.Text;
            if(ProfileName.Text.Contains("{number}")) result.Pattern=ProfileName.Text.Trim();
            return result;
        }
        void SaveTemplate(object sender, RoutedEventArgs e)
        {
            var name = owner.Prompt("Template name","",48);
            if (name == null) return;
            if (name.Length == 0 || TemplateChoice.Items.Cast<string>().Contains(name,StringComparer.OrdinalIgnoreCase))
            {
                owner.Error("Choose a unique template name.");
                return;
            }
            try
            {
                if(!owner.AllowEditor(source)) return;
                var template=ReadTemplate();
                Templates.Validate(name,template);
                sessions.Data.Templates.Add(name,template);
                sessions.Save();
                loading = true;
                TemplateChoice.ItemsSource = new[] {"Custom"}.Concat(sessions.Data.Templates.Keys).ToArray();
                TemplateChoice.SelectedItem = name;
                loading = false;
            }
            catch (Exception error) { owner.Error(error.Message); }
        }
    }
}
