using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Gow;

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        try
        {
            if (a is ["--test", var target]) { File.WriteAllText(target, SelfTest.All(out var good)); return good ? 0 : 1; }
            if (a is ["--change", var zip, var into, var said]) { File.WriteAllText(said, SelfTest.Change(zip, into, out var right)); return right ? 0 : 1; }   // for build.yml
            if (a is ["--echo"]) { Console.Out.WriteLine("to stdout"); Console.Error.WriteLine("to stderr"); return 0; }   // for --test
            if (a is ["--start", var id, .. var more])   // Direct start, for a shortcut for example: --start gow1 [setting=value ...], for this start only
            {
                Core.LoadSettings();
                var s = Core.Games.FirstOrDefault(x => x.Id == id) ?? throw new ArgumentException($"Unknown game: {id}");
                if (Core.Obstacle(s) is { Length: > 0 } h) throw new InvalidOperationException(h);
                foreach (var (k, w) in more.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).Select(x => (x[0], x[1])))
                    if (Core.Options.FirstOrDefault(o => o.Id == k) is not { } o) Core.Extra[k] = w;
                    else if (o.Valid(w)) Core.Values[k] = Core.Values[$"{s.Id}.{k}"] = w;
                    else throw new ArgumentException($"{k}={w}");
                using var p = Core.StartGame(s);
                if (Update.Managed) p.WaitForExit();   // it counts the time and copies the saves when this program ends
                return 0;
            }
            using var single = new Mutex(true, "GowCollectionLauncher", out var fresh);
            if (a is ["--updated"]) Thread.Sleep(1500);   // the old launcher is just closing
            else if (!fresh && a.Length == 0) { MainWindow.BringToFront(); return 0; }
            Core.LoadSettings();
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/God of War Collection;component/style.xaml", UriKind.Relative));
            app.DispatcherUnhandledException += (_, e) =>
            {
                e.Handled = true;
                ShowError(e.Exception);
            };
            var f = new MainWindow();
            if (a is ["--pictures", var folder]) { Pictures(f, folder); return 0; }   // every page as a picture, for checking
            app.Run(f);
            return 0;
        }
        catch (Exception e) { ShowError(e); return 1; }
    }
    static void ShowError(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Core.SavesFolder, "launcher-error.log"), $"{DateTime.Now}\r\n{e}\r\n\r\n"); } catch (Exception) { }
        MessageBox.Show(e.InnerException?.Message ?? e.Message, "God of War Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    static void Pictures(MainWindow f, string folder)
    {
        Directory.CreateDirectory(folder);
        f.ShowInTaskbar = false; f.ShowActivated = false; f.WindowStartupLocation = WindowStartupLocation.Manual; f.Left = -8000; f.Top = 0;
        f.Show();
        void Snap(string name)
        {
            for (var i = 0; i < 3; i++) f.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var w = (FrameworkElement)f.Content;
            var b = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            b.Render(w);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b));
            using var s = File.Create(Path.Combine(folder, name + ".png")); p.Save(s);
        }
        foreach (var s in MainWindow.Pages.Append("Setup").Append("Versions"))
        {
            f.ShowPage(s); Snap(s);
            if (f.ScrollTo(100000)) Snap(s + "_bottom");
        }
        f.Close();
    }
}
