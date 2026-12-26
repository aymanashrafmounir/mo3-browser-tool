using System;
using System.Threading;
using System.Windows;

namespace Switcher
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs args)
        {
            base.OnStartup(args);
            if (UpdateHandoff.Dispatch(args.Args, this)) return;
            string requested;
            try
            {
                requested=LaunchRequest.Parse(args.Args);
                await System.Threading.Tasks.Task.Run(() => LegacyRoot.Resolve());
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message + "\nCheck profiles.location in your Tymra data folder.","Tymra");
                Shutdown(1);
                return;
            }
            var key = LegacyBackup.MutexName(Storage.Root);
            var instance = new Mutex(false, key);
            try
            {
                if (!instance.WaitOne(0))
                {
                    instance.Dispose();
                    if(requested!=null)
                        try { await System.Threading.Tasks.Task.Run(()=>LaunchRequest.Send(requested)); }
                        catch(Exception) { MessageBox.Show("Tymra is busy. Try this shortcut again.","Tymra"); }
                    Shutdown();
                    return;
                }
            }
            catch (AbandonedMutexException) { MessageBox.Show("Reopening after an interrupted session.","Tymra"); }
            Exit += (s,e) => { instance.ReleaseMutex(); instance.Dispose(); };
            try
            {
                var catalog = await System.Threading.Tasks.Task.Run(() => new StartupCatalog());
                await System.Threading.Tasks.Task.Run(() => { try { Installation.Refresh(); } catch { } });
                var window = new MainWindow(new Sessions(catalog)) { WindowState = WindowState.Maximized };
                var listener=new LaunchRequest(id=>Dispatcher.InvokeAsync(()=>window.OpenRequest(id)));
                window.Closed+=(s,e)=>listener.Dispose();
                window.Show();
                if(requested!=null) window.OpenRequest(requested);
                window.StartUpdates();
                if (BrowserChoice.First) window.BrowserSettings(null,null);
            }
            catch (Exception error)
            {
                var recovery = new RecoveryWindow(error);
                MainWindow = recovery;
                recovery.Show();
            }
        }
    }
}
