using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace Switcher
{
    public partial class ProfileEditor
    {
        void ConfigureProxy()
        {
            Proxy.Load(model.Editing);
            Proxy.IsEnabled=model.Editing==null || sessions.CanProxy(model.Editing);
            Proxy.ToolTip="Stop this profile and finish checks before changing its proxy.";
            System.Windows.Controls.ToolTipService.SetShowOnDisabled(Proxy,true);
            Proxy.Changed+=()=>{
                if (loading) return;
                model.Dirty=HasChanges();
                UpdateCheck();
                Draw();
            };
        }

        string RouteLabel(int i)
        {
            if (!Proxy.Ready) return "Unassigned";
            var selected=Proxy.Selection();
            return selected==null?"System default":selected[i].ToString();
        }

        async Task<bool> SaveDraft()
        {
            if (sessions.Busy || !Proxy.Ready || !owner.AllowEditor(model.Editing)) return false;
            if (model.Editing!=null && Proxy.Dirty && !sessions.CanProxy(model.Editing))
                throw new InvalidOperationException("Stop the profile and finish checks before saving proxy changes.");
            model.ChangeRoute=Proxy.Dirty;
            model.Shortcut=ShortcutBox.IsChecked==true;
            model.Routes=Proxy.Selection();
            if (model.Routes!=null && model.Routes.Length>1)
            {
                var lines=model.Routes.Select((r,i)=>model.DraftName(i)+" · "+r).Skip(model.Completed);
                if (!owner.Dialog("Preview proxy assignments",new TextBlock {
                    Text=String.Join("\n",lines),TextWrapping=System.Windows.TextWrapping.Wrap },"Create")) return false;
            }
            string notes=Notes.Text, status=(string)Status.SelectedItem, tags=Tags.Text;
            if (!Proxy.Dirty)
            {
                model.Commit(notes,status,tags);
                return true;
            }
            sessions.Pause();
            owner.IsEnabled=false;
            try { await Task.Run(()=>model.Commit(notes,status,tags)); }
            finally { sessions.Resume(); owner.IsEnabled=true; }
            return true;
        }
    }
}
