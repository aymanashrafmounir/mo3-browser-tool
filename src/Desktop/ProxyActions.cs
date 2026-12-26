using System;
using System.Windows;
using System.Threading.Tasks;

namespace Switcher
{
    public partial class MainWindow
    {
        void QuickProxy(object sender,RoutedEventArgs args) { ShowProxy(null); }
        void RowProxy(object sender,RoutedEventArgs args) { ShowProxy(Row(sender)); }

        async void ShowProxy(Profile profile)
        {
            if (sessions.Busy || !Allow(profile)) return;
            if (profile!=null && !sessions.CanProxy(profile))
            {
                Error("Stop the profile and wait for checks to finish before changing its proxy.");
                return;
            }
            var picker=new ProxyPicker();
            picker.Load(profile);
            bool quick=profile==null;
            if (!Dialog(quick?"Create with proxy…":"Proxy · "+profile.Name,picker,quick?"Create":"Apply",false,
                ()=>picker.Ready && picker.Dirty && (!quick || picker.Selection()!=null))) return;
            if (sessions.Busy || (!quick && !sessions.CanProxy(profile)))
            {
                Error("Stop the profile and wait for checks to finish.");
                return;
            }
            var selected=picker.Selection();
            var route=selected==null?null:selected[0];
            sessions.Pause();
            IsEnabled=false;
            try
            {
                if (quick)
                {
                    var folder=Folder;
                    await Task.Run(()=>CreateQuick(route,folder));
                }
                else
                {
                    await Task.Run(()=>profile.SetProxy(route));
                    sessions.Feedback=profile.Name+" · "+(route==null?"System default":route.Endpoint);
                }
            }
            catch (Exception error) { Error(error.Message); }
            finally
            {
                sessions.Resume();
                IsEnabled=true;
                Reload();
            }
        }
    }
}
