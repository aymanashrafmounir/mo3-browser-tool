using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Switcher;

static class BrowserLifecycle
{
    static async Task Wait(Func<bool> check,Sessions session)
    {
        var clock = Stopwatch.StartNew();
        while (!check())
        {
            if (clock.Elapsed.TotalSeconds > 45) throw new TimeoutException(session.Feedback);
            await Task.Delay(50);
        }
    }

    static void Capture(Window window,string id)
    {
        window.UpdateLayout();
        var image = new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
        image.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id + ".png")))
            encoder.Save(stream);
    }

    [STAThread]
    static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/Tymra;component/Desktop/Themes/Controls.xaml",UriKind.Relative));
        app.Startup += async (s,e) =>
        {
            try
            {
                using (var session = new Sessions())
                {
                    BrowserChoice.Set(BrowserChoice.Discover().First(),true);
                    var first = Profile.Create("Design 01");
                    var second = Profile.Create("Research 02");
                    session.Profiles.AddRange(new[] {first,second});
                    session.Data.For(first).Options.Language = "en-US";
                    session.Data.For(first).Status = "Paused";
                    session.Save();
                    var window = new MainWindow(session);
                    window.Show();
                    Exception failure = null;
                    try
                    {
                        session.Start(session.Profiles);
                        await Wait(() => !session.Busy,session);
                        if (first.Pid == 0 || session.State(second) != "Queued") throw new Exception(session.Feedback);
                        Capture(window,"18");
                        session.Stop(new[] { second });
                        if (session.State(second) != "Closed") throw new Exception("Cancellation failed");
                        await Wait(() => session.Data.For(first).Last != null,session);
                        if (!session.Data.For(first).Last.Values[2].StartsWith("en")) throw new Exception("Language mismatch");
                        ((ListBox)window.FindName("Views")).SelectedIndex = 1;
                        Capture(window,"19");
                        var open = typeof(MainWindow).GetMethod("OpenEditor",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        open.Invoke(window,new object[] {first,false});
                        var editor = (ProfileEditor)((ContentControl)window.FindName("EditorHost")).Content;
                        ((Button)editor.FindName("CompareButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Capture(window,"20");
                        window.Back();
                        session.CleanOrDelete(new[] {first},true);
                        if (!session.Profiles.Contains(first)) throw new Exception("Active deletion");
                        session.Start(new[] {second});
                        await Wait(() => !session.Busy && session.Data.For(second).Last != null,session);
                        if (first.Pid == second.Pid || first.Data == second.Data) throw new Exception("Isolation failed");
                        using (var other = Process.GetProcessById(second.Pid))
                            if (!other.CloseMainWindow()) throw new Exception("External close failed");
                        await Wait(() => second.Pid == 0,session);
                        if (first.Pid == 0) throw new Exception("Unexpected shutdown");
                        session.Stop(new[] {first});
                        await Wait(() => first.Pid == 0 && !Directory.Exists(first.Cache),session);
                        if (Profile.Load().Count != 2 || Organization.Load().For(first).Last == null)
                            throw new Exception("Restart data missing");
                        Console.WriteLine("Two browsers, verification, isolation, queue cancellation, external close and cleanup passed.");
                    }
                    catch (Exception ex) { failure = ex; }
                    {
                        await Wait(() => !session.Busy,session);
                        session.Stop(session.Profiles);
                        await Wait(() => session.Profiles.TrueForAll(p => p.Pid == 0),session);
                        window.Close();
                        if (failure != null) throw failure;
                    }
                }
                app.Shutdown(0);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                app.Shutdown(1);
            }
        };
        return app.Run();
    }
}
