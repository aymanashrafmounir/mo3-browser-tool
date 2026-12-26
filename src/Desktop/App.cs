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
            try { await System.Threading.Tasks.Task.Run(() => LegacyRoot.Resolve()); }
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
                if (!instance.WaitOne(0)) { instance.Dispose(); Shutdown(); return; }
            }
            catch (AbandonedMutexException) { MessageBox.Show("Reopening after an interrupted session.","Tymra"); }
            Exit += (s,e) => { instance.ReleaseMutex(); instance.Dispose(); };
            try
            {
                var catalog = await System.Threading.Tasks.Task.Run(() => new StartupCatalog());
                await System.Threading.Tasks.Task.Run(() => { try { Installation.Refresh(); } catch { } });
                var window = new MainWindow(new Sessions(catalog)) { WindowState = WindowState.Maximized };
                window.Show();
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
