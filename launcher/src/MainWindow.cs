// The window: background, home page, play button and the tab bar. The settings pages are in Pages.cs.
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Gow.Core;
using Path = System.IO.Path;
namespace Gow;

sealed partial class MainWindow : Window
{
    public static readonly string[] Pages = ["Home", "Graphics", "Performance", "Game", "Cheats", "Controls", "Trophies", "Mods", "Support", "Launcher"];
    static string PageName(string s) => s switch
    {
        "Home" => T("Home", "Start"), "Graphics" => T("Graphics", "Grafik"), "Performance" => T("Performance", "Leistung"), "Game" => T("Game", "Spiel"), "Controls" => T("Controls", "Steuerung"),
        "Trophies" => T("Trophies", "Trophäen"), "Support" => T("Support", "Hilfe"), "Setup" => T("Setup", "Einrichtung"), "Versions" => T("Versions", "Versionen"), _ => s
    };

    static readonly FontFamily Cinzel = new(new Uri("pack://application:,,,/God of War Collection;component/"), "./#Cinzel");
    static Brush P(string n) => (Brush)Application.Current.Resources[n];

    readonly Grid root = new();
    readonly ScaleTransform size = new(1, 1);
    readonly Canvas embers = new() { IsHitTestVisible = false };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    string page = "Home";
    ScrollViewer? scroller;
    Process? gameProcess; Game? runningGame; DateTime gameSince;
    TextBlock? runningText;

    public MainWindow()
    {
        Title = "God of War Collection"; Width = 1296; Height = 839; MinWidth = 900; MinHeight = 600;
        var a = SystemParameters.WorkArea;
        Width = Math.Min(Width, a.Width); Height = Math.Min(Height, a.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(13, 10, 10)); Foreground = P("Text"); FontFamily = new("Segoe UI"); FontSize = 15; UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/God of War Collection;component/icon.ico"));
        root.LayoutTransform = size; Content = root;
        PreviewKeyDown += KeyPressed; PreviewMouseDown += MousePressed;
        timer.Tick += (_, _) => OnTick();
        SourceInitialized += (_, _) => { var on = 1; DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(this).Handle, 20, ref on, 4); };   // dark title bar
        Closing += (_, e) => e.Cancel = setup != null && !Ask(T("The setup is still running. Stop it and close the launcher? It continues where it was the next time you start it.", "Die Einrichtung läuft noch. Abbrechen und den Launcher schließen? Beim nächsten Start geht sie dort weiter."));
        Closed += (_, _) => { timer.Stop(); pad?.Dispose(); setup?.Kill(true); };
        foreach (var s in Games)   // is a game from before still running (the launcher was closed)?
            foreach (var p in Process.GetProcessesByName(s.Id))
                try { if (gameProcess == null && string.Equals(p.MainModule?.FileName, s.Program, StringComparison.OrdinalIgnoreCase)) { _ = p.SafeHandle; gameProcess = p; runningGame = s; gameSince = p.StartTime; } }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }   // another program of the same name, or one that just ended
        ShowPage("Home");
        timer.Start();
        Loaded += async (_, _) => { if (await LoadCovers()) Rebuild(); };
        Loaded += async (_, _) => { Update.CleanUp(Root); if (W("updates") == "1") { await Update.Check(); if (Update.Newer != null || page is "Launcher" or "Versions") Rebuild(); } };
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int a, ref int w, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string? k, string t);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h, int c);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    public static void BringToFront() { var h = FindWindowW(null, "God of War Collection"); if (h != 0) { ShowWindow(h, 9); SetForegroundWindow(h); } }

    public bool ScrollTo(double y)
    {
        if (scroller == null || scroller.ScrollableHeight < 1) return false;
        scroller.ScrollToVerticalOffset(y); return true;
    }

    // ---- Building blocks -----------------------------------------------------------------------------------------
    static TextBlock Txt(string t, double g = 15, Brush? f = null, bool cinzel = false) => new()
    {
        Text = t, FontSize = g, Foreground = f ?? P("Text"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        FontFamily = cinzel ? Cinzel : new("Segoe UI"), FontWeight = cinzel ? FontWeights.Black : FontWeights.Normal,
    };
    static Button MakeButton(string t, Action f, bool red = false)
    {
        var k = new Button { Content = t };
        if (red) { k.Background = P("Red"); k.BorderBrush = P("Red"); k.FontWeight = FontWeights.SemiBold; }
        k.Click += (_, _) => f();
        return k;
    }
    static T Inset<T>(T e, double l = 0, double o = 0, double r = 0, double u = 0) where T : FrameworkElement { e.Margin = new(l, o, r, u); return e; }
    static StackPanel Row(double spacing, params UIElement[] t)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var e in t) { if (s.Children.Count > 0 && e is FrameworkElement f) f.Margin = new(spacing, 0, 0, 0); s.Children.Add(e); }
        return s;
    }
    static Border Chip(string t, Brush rand) => new() { BorderBrush = rand, BorderThickness = new(1), CornerRadius = new(10), Padding = new(9, 2, 9, 3), Background = new SolidColorBrush(Color.FromArgb(150, 20, 14, 14)), Child = Txt(t, 12.5) };
    static ImageSource? LoadImage(string file, int width)
    {
        if (!File.Exists(file)) return null;
        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new Uri(file); b.EndInit(); b.Freeze();
        return b;
    }
    /// <summary>A cover without the console's strip at the top, in the shape of the large tiles. What is missing below fades to black.</summary>
    public static void SaveCover(byte[] data, int top, string file)
    {
        const int w = 720, h = 1060;
        var b = BitmapFrame.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var cut = new CroppedBitmap(b, new(0, top, b.PixelWidth, b.PixelHeight - top)); var end = (double)w * cut.PixelHeight / cut.PixelWidth;
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var d = v.RenderOpen())
        {
            d.DrawRectangle(Brushes.Black, null, new(0, 0, w, h)); d.DrawImage(cut, new(0, 0, w, end));
            if (end < h) d.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90), null, new(0, end - 260, w, 261));
        }
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v);
        var j = new JpegBitmapEncoder { QualityLevel = 92 }; j.Frames.Add(BitmapFrame.Create(r));
        using var f = File.Create(file); j.Save(f);
    }
    static void OpenFolder(string folder) { Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); }
    static string Lifetime(long s) => s < 60 ? T("not played yet", "noch nicht gespielt") : s < 3600 ? $"{s / 60} min" : $"{s / 3600} h {s % 3600 / 60} min";
    bool Ask(string t) => MessageBox.Show(this, t, "God of War Collection", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    void Tell(string t) => MessageBox.Show(this, t, "God of War Collection", MessageBoxButton.OK, MessageBoxImage.Information);

    // ---- Layout --------------------------------------------------------------------------------------------------
    public void ShowPage(string s)
    {
        var top = s == page ? scroller?.VerticalOffset ?? 0 : 0;
        page = s; waiting = waitNext; waitNext = null; padPicture = null; runningText = null; scroller = null;
        size.ScaleX = size.ScaleY = int.Parse(W("size")) / 100.0;
        root.Children.Clear(); root.RowDefinitions.Clear();
        root.RowDefinitions.Add(new()); root.RowDefinitions.Add(new() { Height = new(52) });
        PaintBackground();
        var content = new Grid();
        root.Children.Add(content);
        if (s == "Home") content.Children.Add(HomePage());
        else
        {
            var wide = s is "Controls" or "Trophies" or "Mods" or "Support" or "Setup" or "Versions";
            content.ColumnDefinitions.Add(new() { Width = new(wide ? 780 : 670) }); content.ColumnDefinitions.Add(new());
            content.Children.Add(new Border { Background = P("Panel"), BorderBrush = P("Red"), BorderThickness = new(0, 0, 1, 0), Child = SettingsPage(s) });
            var r = RightSide(wide); Grid.SetColumn(r, 1); content.Children.Add(r);
        }
        var l = TabBar(); Grid.SetRow(l, 1); root.Children.Add(l);
        if (top > 0 && scroller != null) { var r = scroller; r.Loaded += (_, _) => r.ScrollToVerticalOffset(top); }
    }
    void Rebuild() => ShowPage(page);

    void PaintBackground()
    {
        static GradientBrush Glow(double x, double y, double rx, double ry, Color c) => new RadialGradientBrush { Center = new(x, y), GradientOrigin = new(x, y), RadiusX = rx, RadiusY = ry, GradientStops = { new(c, 0), new(Color.FromArgb(0, c.R, c.G, c.B), 1) } };
        foreach (var b in new Brush[] { new LinearGradientBrush(Color.FromRgb(15, 12, 12), Color.FromRgb(46, 10, 12), 90), Glow(.35, .95, .8, .5, Color.FromArgb(170, 110, 14, 16)), Glow(.85, 1.05, .6, .42, Color.FromArgb(200, 158, 66, 18)) })
            root.Children.Add(new Rectangle { Fill = b });
        embers.Children.Clear(); sparks.Clear();
        root.Children.Add(embers);
    }

    UIElement TabBar()
    {
        var g = new Grid { Background = new SolidColorBrush(Color.FromRgb(18, 14, 14)) };
        g.Children.Add(new Rectangle { Fill = P("Red"), Height = 1, VerticalAlignment = VerticalAlignment.Top });
        var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(12, 1, 0, 0) };
        foreach (var s in Pages)
        {
            var on = s == page;
            var t = Txt(PageName(s), 14.5, on ? P("RedLight") : P("Muted"), true);
            var k = new Button { Content = t, Padding = new(12, 0, 12, 0), BorderThickness = new(0, 0, 0, 3), BorderBrush = on ? P("RedLight") : Brushes.Transparent, Background = on ? P("Card") : Brushes.Transparent };
            System.Windows.Automation.AutomationProperties.SetName(k, PageName(s));
            k.MouseEnter += (_, _) => t.Foreground = P("Text"); k.MouseLeave += (_, _) => t.Foreground = on ? P("RedLight") : P("Muted");
            k.Click += (_, _) => ShowPage(s);
            r.Children.Add(k);
        }
        g.Children.Add(r);
        var v = setupTab = Txt("", 13, P("Muted")); ShowSetup(); v.HorizontalAlignment = HorizontalAlignment.Right; v.Margin = new(0, 0, 18, 0);
        g.Children.Add(v);
        return g;
    }

    UIElement Card(Game s, bool large)
    {
        var on = s == Selected; var reason = Obstacle(s);
        var g = new Grid { Clip = null };
        if (LoadImage(s.Picture, large ? 720 : 300) is { } q) g.Children.Add(new Border { CornerRadius = new(5), Background = new ImageBrush(q) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }, Opacity = reason != "" ? .35 : on ? 1 : .6 });
        g.Children.Add(new Border { CornerRadius = new(5), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(235, 8, 5, 5), 90) { StartPoint = new(0, .45), EndPoint = new(0, 1) } });
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = large ? new(16, 0, 16, 14) : new(8, 0, 8, 7) };
        t.Children.Add(Txt(s.Name, large ? 21 : 12.5, on ? P("Text") : P("Muted"), true));
        if (large) t.Children.Add(Inset(Txt(reason != "" ? reason : runningGame == s ? T("Running", "Läuft gerade") : Lifetime(long.Parse(Values["time." + s.Id])), 13.5, reason != "" ? P("RedLight") : P("Muted")), 0, 3));
        g.Children.Add(t);
        var k = new Button { Content = g, Padding = new(0), BorderThickness = new(on ? 2 : 1), BorderBrush = on ? P("RedLight") : P("Line"), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Background = Brushes.Transparent };
        System.Windows.Automation.AutomationProperties.SetName(k, s.Name);
        k.Click += (_, _) => { if (s != Selected) { Set("game", s.Id); Rebuild(); } };
        if (large) k.MouseDoubleClick += (_, _) => PlayGame();
        return k;
    }

    UIElement HomePage()
    {
        var g = new Grid { Margin = new(28, 22, 28, 20) };
        g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new()); g.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var header = new Grid { Margin = new(0, 0, 0, 16) };
        header.Children.Add(Txt(T("Which game?", "Welches Spiel?"), 24, null, true)); header.Children.Add(TopRight());
        g.Children.Add(header);
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, MaxHeight = 470 };
        foreach (var s in Games) cards.Children.Add(new Border { Margin = new(s == Games[0] ? 0 : 8, 0, s == Games[^1] ? 0 : 8, 0), Child = Card(s, true) });
        Grid.SetRow(cards, 1); g.Children.Add(cards);
        var p = GameBlock(true); Grid.SetRow(p, 2); g.Children.Add(p);
        return g;
    }

    /// <summary>Top right: version and language.</summary>
    FrameworkElement TopRight()
    {
        var language = MakeButton(Languages.Now.Name + "  ▾", () => { });
        var list = new StackPanel { Width = 150 };
        var menu = new System.Windows.Controls.Primitives.Popup { PlacementTarget = language, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, Child = new Border { Background = P("Panel"), BorderBrush = P("Red"), BorderThickness = new(1), Child = list } };
        foreach (var l in Languages.All) list.Children.Add(MakeButton(l.Name, () => { menu.IsOpen = false; Set("interface", l.Id); BuildOptions(); Rebuild(); }, l == Languages.Now));
        language.Click += (_, _) => menu.IsOpen = true;
        language.ToolTip = T("Choose the launcher's language", "Sprache des Launchers wählen");
        var version = MakeButton(Update.Newer is { } u ? T($"Update to {u.Version}", $"Update auf {u.Version}") : "Version " + Core.Version, () => ShowPage("Versions"), Update.Newer != null);
        version.ToolTip = T("All versions: update, try a preview, or go back", "Alle Versionen: aktualisieren, eine Vorschau ausprobieren oder zurückgehen");
        foreach (var k in new[] { language, version }) { k.Padding = new(10, 3, 10, 4); k.FontSize = 12.5; }
        var r = Row(8, version, language); r.HorizontalAlignment = HorizontalAlignment.Right; r.VerticalAlignment = VerticalAlignment.Top;
        return r;
    }

    FrameworkElement RightSide(bool narrow)
    {
        var g = new Grid { Margin = new(20, 22, 28, 20) };
        g.Children.Add(TopRight());
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Rows = narrow ? 2 : 1, Height = narrow ? 270 : 150, MaxWidth = narrow ? 290 : 560, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 0, 22) };
        foreach (var x in Games) cards.Children.Add(new Border { Margin = new(3), Width = narrow ? 130 : 128, Child = Card(x, false) });
        s.Children.Add(cards); s.Children.Add(GameBlock(false));
        g.Children.Add(s);
        return g;
    }

    FrameworkElement GameBlock(bool wide)
    {
        var s = Selected; var reason = Obstacle(s);
        var b = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var logo = new TextBlock { FontFamily = Cinzel, FontWeight = FontWeights.Black, FontSize = 38, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, wide ? 14 : 0, 0, 6), TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap,
            Foreground = new LinearGradientBrush(Color.FromRgb(238, 234, 228), Color.FromRgb(124, 118, 112), 90), Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .8 } };
        logo.Inlines.Add("God of War "); logo.Inlines.Add(new System.Windows.Documents.Run("Collection") { Foreground = new LinearGradientBrush(Color.FromRgb(232, 44, 40), Color.FromRgb(120, 10, 14), 90) });
        if (!wide) logo.FontSize = 30;
        b.Children.Add(logo);
        var running = gameProcess != null;
        var play = new Button { Content = Txt(running ? T("QUIT", "BEENDEN") : reason == "" ? T("PLAY", "SPIELEN") : T("SET UP", "EINRICHTEN"), 24, Brushes.White, true), Background = P("Red"), BorderBrush = P("RedLight"), MinWidth = 190, Height = 62, HorizontalAlignment = HorizontalAlignment.Right, IsDefault = !running };
        System.Windows.Automation.AutomationProperties.SetName(play, ((TextBlock)play.Content).Text);
        play.Click += (_, _) => { if (gameProcess != null) QuitGame(); else if (Obstacle(Selected) != "") ShowPage("Setup"); else PlayGame(); };
        b.Children.Add(play);
        var n = Saves(s); var k = Devices.Card;
        var chips = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0) };
        foreach (var c in new[] { Chip(n == 0 ? T("•  No saves yet", "•  Noch kein Spielstand") : $"✓  {n} " + (n == 1 ? T("save", "Spielstand") : T("saves", "Spielstände")), P(n == 0 ? "Line" : "Gold")), Chip(reason == "" ? $"✓  {s.Disc}" : reason, P(reason == "" ? "Gold" : "RedLight")), Chip(k == null ? "?" : $"✓  {k.Name}", P("Gold")) })
            chips.Children.Add(Inset(c, 6, 0, 0, 4));
        b.Children.Add(chips);
        var m = Output();
        var line = running ? "" : $"{m.B} × {m.H}  ·  {Framerate()} FPS  ·  {(W("display") == "1" ? T("Full screen", "Vollbild") : T("Window", "Fenster"))}  ·  Monitor {1 + Math.Max(0, Devices.Monitors.FindIndex(x => x.Name == W("monitor")))}";
        runningText = Txt(line, 13.5); runningText.TextAlignment = TextAlignment.Right; runningText.Margin = new(0, 8, 0, 0); b.Children.Add(runningText);
        var tip = Txt(T("In the game:  Esc quits  ·  F11 full screen  ·  F12 screenshot", "Im Spiel:  Esc beendet  ·  F11 Vollbild  ·  F12 Bildschirmfoto"), 12.5, P("Muted")); tip.TextAlignment = TextAlignment.Right; tip.Margin = new(0, 6, 0, 0); b.Children.Add(tip);
        return b;
    }

    // ---- Starting and ending a game ------------------------------------------------------------------------------
    void PlayGame()
    {
        if (gameProcess != null || Obstacle(Selected) != "") return;
        if (setup != null && !setupDone.Contains(Selected.Id)) { Tell(T($"{Selected.Name} may still be built again by the running setup. Please wait until it is done.", $"{Selected.Name} wird von der laufenden Einrichtung vielleicht noch neu gebaut. Bitte warte, bis sie fertig ist.")); return; }
        pad?.Dispose(); pad = null;   // the controller belongs to the game now
        runningGame = Selected; gameSince = DateTime.Now;
        try { gameProcess = StartGame(runningGame); }
        catch { runningGame = null; throw; }
        if (W("on_start") == "close" && setup == null) { Close(); return; }
        Rebuild();
        if (W("on_start") == "minimize") WindowState = WindowState.Minimized;
    }
    void QuitGame()
    {
        if (gameProcess == null || !Ask(T("Quit the game? Unsaved progress will be lost.", "Das Spiel beenden? Nicht gespeicherter Fortschritt geht verloren."))) return;
        if (!gameProcess.CloseMainWindow() || !gameProcess.WaitForExit(4000)) gameProcess.Kill();
    }
    void GameEnded()
    {
        var p = gameProcess!; var s = runningGame!; var sek = (long)(DateTime.Now - gameSince).TotalSeconds; var code = p.ExitCode;
        p.Dispose(); gameProcess = null; runningGame = null;
        Set("time." + s.Id, $"{long.Parse(Values["time." + s.Id]) + sek}");
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate(); Rebuild();
        Ending(s, code, sek);
        if (code != 0 && code != -1) if (Ask(T($"{s.Name} ended unexpectedly (code 0x{code:X8}).\n\nThe log is saved. Open the support page?", $"{s.Name} wurde unerwartet beendet (Code 0x{code:X8}).\n\nDas Protokoll ist gespeichert. Jetzt zur Hilfe-Seite?"))) ShowPage("Support");
    }

    // ---- Ticks: sparks, controller, running game -----------------------------------------------------------------
    readonly List<(Ellipse E, double X, double Y, double Vx, double Vy, double Age, double Lifetime)> sparks = [];
    readonly Random random = new();
    int counter;
    void OnTick()
    {
        if (setup != null && counter % 30 == 15) ShowSetup();   // the elapsed time
        if (++counter % 30 == 0 && gameProcess != null)
        {
            if (gameProcess.HasExited) { GameEnded(); return; }
            var d = DateTime.Now - gameSince;
            if (runningText != null) runningText.Text = T($"{runningGame!.Name} running for {(int)d.TotalMinutes}:{d.Seconds:00}", $"{runningGame!.Name} läuft seit {(int)d.TotalMinutes}:{d.Seconds:00}");
        }
        if (WindowState == WindowState.Minimized || !IsVisible) return;
        if (page == "Controls" && gameProcess == null && counter % 2 == 0) PadTick();
        if (W("effects") != "1" || !IsActive) return;
        double b = embers.ActualWidth, h = embers.ActualHeight;
        if (sparks.Count < 46 && b > 0 && counter % 6 == 0)
        {
            var g = 1.5 + random.NextDouble() * 2.5;
            var e = new Ellipse { Width = g, Height = g, Fill = new SolidColorBrush(Color.FromRgb(255, (byte)random.Next(90, 170), 40)), Opacity = 0 };
            embers.Children.Add(e); sparks.Add((e, random.NextDouble() * b, h + 4, random.NextDouble() * .5 - .1, -.5 - random.NextDouble() * .9, 0, 260 + random.Next(300)));
        }
        for (var i = sparks.Count - 1; i >= 0; i--)
        {
            var f = sparks[i];
            f.Age++; f.X += f.Vx + Math.Sin(f.Age / 40 + i) * .25; f.Y += f.Vy;
            if (f.Age > f.Lifetime) { embers.Children.Remove(f.E); sparks.RemoveAt(i); continue; }
            var l = f.Age / f.Lifetime; f.E.Opacity = .85 * Math.Min(1, l * 6) * (1 - l);
            Canvas.SetLeft(f.E, f.X); Canvas.SetTop(f.E, f.Y); sparks[i] = f;
        }
    }
}
