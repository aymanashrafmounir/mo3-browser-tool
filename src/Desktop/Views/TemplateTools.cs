using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Switcher
{
    public partial class MainWindow
    {
        void ManageTemplates(object sender,RoutedEventArgs args)
        {
            var w=new ToolWindow(this,"Profile templates");
            var list=w.Field("Saved templates",new ListBox {Height=150});
            var description=ToolWindow.Label("");
            w.Body.Children.Add(description);
            Func<string> selected=()=>{
                if(list.SelectedItem==null) throw new IOException("Select a template.");
                return (string)list.SelectedItem;
            };
            Action<string> refresh=name=>{
                list.ItemsSource=Data.Templates.Keys.OrderBy(x=>x).ToArray();
                list.SelectedItem=name;
                if(list.SelectedIndex<0 && list.Items.Count>0) list.SelectedIndex=0;
                w.Status.Text="Quick Profile · "+(Data.DefaultTemplate??"Standard settings");
                if(list.Items.Count==0) description.Text="Create a template or add a preset.";
            };
            list.SelectionChanged+=(s,e)=>{
                if(list.SelectedIndex<0) return;
                var t=Data.Templates[selected()];
                description.Text=(t.Description??"")+"\n"+(t.Browser??"Default browser")+" · "+t.Language+" · "+t.Size+
                    " · "+t.Icon+" · "+t.Color+"\n"+t.Pattern+" · "+t.DefaultTags+"\n"+
                    String.Join("\n",StartupPage.Read(t).Select(p=>(p.Enabled?"":"Disabled · ")+p.Address));
            };
            Action<string,Settings> edit=(prior,options)=>{
                var t=options.Copy();
                var box=new ToolWindow(w,prior==null?"Create template":"Edit template");
                var name=box.Input("Template name",prior??"",48);
                var pattern=box.Input("Profile name · {number} and {date}",t.Pattern??"Profile-{number}",48);
                var info=box.Input("Description",t.Description);
                var browser=box.Field("Browser",new ComboBox {ItemsSource=new[]{"Default"}.Concat(BrowserAdapter.All.Select(x=>x.Family)),
                    SelectedItem=t.Browser??"Default"});
                var icon=box.Field("Icon",new ComboBox {ItemsSource=DraftService.Icons,SelectedItem=t.Icon});
                var shade=box.Field("Color",new ComboBox {ItemsSource=new[]{"Teal","Blue","Amber","Rose"},SelectedItem=t.Color??"Teal"});
                var lang=box.Field("Language",new ComboBox {ItemsSource=DraftService.Languages,SelectedItem=t.Language});
                var size=box.Field("Window",new ComboBox {ItemsSource=DraftService.Sizes,SelectedItem=t.Size});
                var tags=box.Input("Tags",t.DefaultTags);
                var note=box.Input("Default notes",t.DefaultNote,4000);
                var groups=box.Field("Folders",new ListBox {ItemsSource=Data.Folders,Height=86,SelectionMode=SelectionMode.Multiple});
                foreach(var folder in t.Folders.Intersect(Data.Folders)) groups.SelectedItems.Add(folder);
                var proxy=box.Input("Optional proxy endpoint · no username or password",t.ProxyReference);
                box.Command("Startup pages",()=>PageList.Edit(box,t));
                box.Command("Save",()=>{
                    string key=name.Text.Trim();
                    if(Data.Templates.Keys.Any(k=>k!=prior && k.Equals(key,StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Choose a unique name.");
                    t.Pattern=pattern.Text.Trim();
                    t.Description=info.Text;
                    t.Icon=(string)icon.SelectedItem;
                    t.Color=(string)shade.SelectedItem;
                    t.Language=(string)lang.SelectedItem;
                    t.Size=(string)size.SelectedItem;
                    t.DefaultTags=tags.Text;
                    t.DefaultNote=note.Text;
                    t.Folders=groups.SelectedItems.Cast<string>().ToList();
                    t.Browser=browser.SelectedIndex<=0?null:(string)browser.SelectedItem;
                    t.ProxyReference=null;
                    if(proxy.Text.Trim().Length>0)
                    {
                        var endpoint=ProxyRoute.Parse(proxy.Text.Trim());
                        if(endpoint.Authenticated) throw new IOException("Credentials cannot be added to a template.");
                        t.ProxyReference=endpoint.Endpoint;
                    }
                    Templates.Validate(key,t);
                    if(prior!=null)
                    {
                        Data.Templates.Remove(prior);
                        if(Data.DefaultTemplate==prior) Data.DefaultTemplate=key;
                    }
                    Data.Templates[key]=t;
                    sessions.Save();
                    refresh(key);
                    box.Finish();
                },true);
                box.ShowDialog();
            };
            var presets=w.Field("Optional preset",new ComboBox {ItemsSource=Templates.Names,SelectedIndex=0});
            w.Command("Add preset",()=>edit(null,Templates.Preset((string)presets.SelectedItem)));
            w.Command("New",()=>edit(null,new Settings()));
            w.Command("Edit / rename",()=>edit(selected(),Data.Templates[selected()]));
            w.Command("Duplicate",()=>edit(null,Data.Templates[selected()]));
            w.Command("Toggle default",()=>{
                var key=selected();
                Data.DefaultTemplate=key==Data.DefaultTemplate?null:key;
                sessions.Save();
                refresh(key);
            });
            w.Command("Delete",()=>{
                var key=selected();
                if(!w.Confirm("Delete "+key+"? Existing profiles will stay.")) return;
                Data.Templates.Remove(key);
                if(Data.DefaultTemplate==key) Data.DefaultTemplate=null;
                sessions.Save();
                refresh(null);
            });
            w.Command("Import",()=>{
                var file=new OpenFileDialog {Filter="Tymra template|*.json"};
                if(file.ShowDialog(w)!=true) return;
                var item=Templates.Import(file.FileName);
                if(Data.Templates.Keys.Contains(item.Name,StringComparer.OrdinalIgnoreCase)) throw new IOException("Name already in use.");
                item.Options.Folders=item.Options.Folders.Intersect(Data.Folders).ToList();
                Data.Templates.Add(item.Name,item.Options);
                sessions.Save();
                refresh(item.Name);
            });
            w.Command("Export",()=>{
                var key=selected();
                if(!w.Confirm("Review URLs, folders, tags and description for sensitive information. Notes and proxy will be excluded.")) return;
                var file=new SaveFileDialog {Filter="Tymra template|*.json"};
                if(file.ShowDialog(w)==true) Templates.Export(file.FileName,key,Data.Templates[key]);
            });
            w.Command("Create profiles",()=>{var key=selected();w.Close();OpenEditor(null,false);editor.ApplyTemplate(key);},true);
            refresh(Data.DefaultTemplate);
            w.ShowDialog();
        }
    }
}
