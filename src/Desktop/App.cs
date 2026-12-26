using System;
using System.Threading;
using System.Windows;

namespace Switcher
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs args)
        {
            base.OnStartup(args);
            try { LegacyRoot.Resolve(); }
            catch (Exception error)
            {
                MessageBox.Show(error.Message + "\nCheck profiles.location in your Tymra data folder.","Tymra");
                Shutdown(1);
                return;
            }
            var key = @"Local\ChromeProfileManager-" + (System.IO.Path.GetDirectoryName(Profile.Root) + "\\").ToUpperInvariant().Replace('\\', '/');
            var instance = new Mutex(false, key);
            try
            {
                if (!instance.WaitOne(0)) { instance.Dispose(); Shutdown(); return; }
            }
            catch (AbandonedMutexException) { MessageBox.Show("Reopening after an interrupted session.","Tymra"); }
            Exit += (s,e) => { instance.ReleaseMutex(); instance.Dispose(); };
            try
            {
                var window = new MainWindow(new Sessions());
                window.Show();
                if (BrowserChoice.First) window.BrowserSettings(null,null);
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Tymra");
                Shutdown(1);
            }
        }
    }
}