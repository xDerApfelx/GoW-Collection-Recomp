// The pages with the settings (left side of the window).
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Gow.Core;
using Path = System.IO.Path;
namespace Gow;

sealed partial class MainWindow
{
    UIElement SettingsPage(string s)
    {
        var g = new Grid { Margin = new(28, 20, 12, 12) };
        g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new());
        var header = new Grid { Margin = new(0, 0, 18, 10) };
        header.Children.Add(Txt(PageName(s), 28, null, true));
        if (Options.Any(o => o.Page == s))
        {
            var r = Row(12, Txt(T("Saved immediately", "Wird sofort gespeichert"), 12.5, P("Muted")), MakeButton(T("Defaults", "Standardwerte"), () =>
            {
                if (!Ask(T("Reset this page to its defaults?", "Diese Seite auf die Standardwerte zurücksetzen?"))) return;
                foreach (var o in Options.Where(o => o.Page == s)) Values[Place(o.Id)] = o.Default;
                if (s == "Controls") foreach (var t in Keys) { Values["key." + t.Id] = t.Keys; if (t.Pad != "") Values["pad." + t.Id] = t.Pad; }
                SaveSettings(); BuildOptions(); Rebuild();
            }));
            r.HorizontalAlignment = HorizontalAlignment.Right; header.Children.Add(r);
        }
        g.Children.Add(header);
        var l = new StackPanel { Margin = new(0, 0, 14, 10) };
        scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = l, Focusable = false };
        Grid.SetRow(scroller, 1); g.Children.Add(scroller);
        if (OwnPages.Contains(s)) l.Children.Add(OwnRow());
        if (s == "Graphics") PresetRow(l);
        if (s == "Controls") BuildPadPicture(l);
        foreach (var gr in Options.Where(o => o.Page == s && (o.OnlyFor(Selected) || !o.Id.StartsWith("resolution"))).GroupBy(o => o.Group))
        {
            Heading(l, gr.Key);
            foreach (var o in gr) l.Children.Add(OptionRow(o));
        }
        switch (s)
        {
            case "Graphics": GraphicsExtra(l); break;
            case "Performance": ShaderRow(l); break;
            case "Game": GameExtra(l); break;
            case "Cheats": Cheats(l); break;
            case "Controls": Binding(l); break;
            case "Trophies": TrophiesPage(l); break;
            case "Mods": ModPage(l); break;
            case "Support": SupportPage(l); break;
            case "Launcher": LauncherExtra(l); break;
            case "Setup": SetupPage(l); break;
            case "Versions": VersionPage(l); break;
        }
        return g;
    }

    static void Heading(Panel l, string t)
    {
        l.Children.Add(Inset(Txt(t, 16.5, P("RedLight"), true), 0, l.Children.Count == 0 ? 4 : 20, 0, 5));
        l.Children.Add(new Rectangle { Height = 1, Fill = P("Line"), Margin = new(0, 0, 0, 5) });
    }
    static Grid Line(string title, string hint, FrameworkElement right, double width = 300)
    {
        var g = new Grid { Margin = new(0, 6, 0, 6) };
        g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = double.IsNaN(width) ? GridLength.Auto : new(width) });
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 16, 0) };
        t.Children.Add(Txt(title));
        if (hint != "") t.Children.Add(Inset(Txt(hint, 12.5, P("Muted")), 0, 1));
        g.Children.Add(t);
        right.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(right, 1); g.Children.Add(right);
        return g;
    }
    static Grid Disabled(string title, string reason)
    {
        var z = Line(title, reason, new CheckBox { IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Left });
        z.Opacity = .55; return z;
    }

    FrameworkElement OwnRow()
    {
        var s = Selected; var own = "own." + s.Id;
        var c = new CheckBox { IsChecked = Values[own] == "1", HorizontalAlignment = HorizontalAlignment.Left };
        void Use(string w) { Set(own, w); Dispatcher.BeginInvoke(Rebuild); }
        c.Checked += (_, _) => Use("1"); c.Unchecked += (_, _) => Use("0");
        var title = T($"Separate settings for {s.Name}", $"Eigene Einstellungen für {s.Name}"); System.Windows.Automation.AutomationProperties.SetName(c, title);
        return Line(title, Values[own] == "1" ? T("What you change under Graphics, Performance, Game and Cheats now counts for this game only. Turning this off goes back to the shared settings.", "Was du unter Grafik, Leistung, Spiel und Cheats änderst, gilt jetzt nur für dieses Spiel. Ausschalten kehrt zu den gemeinsamen Einstellungen zurück.")
            : T("Off: all four games share the settings of these pages.", "Aus: Alle vier Spiele teilen sich die Einstellungen dieser Seiten."), c);
    }

    FrameworkElement OptionRow(Option o)
    {
        var now = o.Id.StartsWith("resolution") ? $"{Scale(Selected)}" : W(o.Id);
        var on = o.OnlyFor(Selected) && (o.Id != "window" || W("display") == "0") && (o.Id != "monitor" || Devices.Monitors.Count > 1) && (!o.Id.StartsWith("fps_") || o.Id == "fps_limit" || W("fps") == "1");
        FrameworkElement e;
        // Rebuild after a change: sizes, disabled rows and the texts on the right depend on each other.
        void Remember(string w) { if (w == now) return; Set(Place(o.Id), w); if (o.Id is "interface" or "card") BuildOptions(); Dispatcher.BeginInvoke(Rebuild); }
        if (o.Slider)
        {
            var number = Txt(W(o.Id) + o.Unit, 14); number.Width = 56; number.TextAlignment = TextAlignment.Right;
            var r = new Slider { Maximum = o.Max, TickFrequency = o.Step, IsSnapToTickEnabled = true, SmallChange = o.Step, LargeChange = o.Step * 2, Value = int.Parse(W(o.Id)) };
            r.ValueChanged += (_, _) => { number.Text = $"{(int)r.Value}{o.Unit}"; Values[Place(o.Id)] = $"{(int)r.Value}"; };
            r.LostMouseCapture += (_, _) => SaveSettings(); r.LostKeyboardFocus += (_, _) => SaveSettings(); r.Unloaded += (_, _) => SaveSettings();
            var d = new DockPanel(); DockPanel.SetDock(number, Dock.Right); d.Children.Add(number); d.Children.Add(r); e = d;
        }
        else if (o.OnOff)
        {
            var c = new CheckBox { IsChecked = W(o.Id) == "1", HorizontalAlignment = HorizontalAlignment.Left };
            c.Checked += (_, _) => Remember("1"); c.Unchecked += (_, _) => Remember("0"); e = c;   // not Click: accessibility tools would not trigger it
        }
        else
        {
            var c = new ComboBox();
            if (o.Id == "window" && W("display") == "1")   // greyed out: show what is used instead of the window's size
                c.Items.Add(new ComboBoxItem { Content = $"{Output().B} × {Output().H}  ({T("full screen", "Vollbild")})", Tag = W(o.Id), IsSelected = true });
            else foreach (var (w, t, why) in o.Choices!(Selected))
                c.Items.Add(new ComboBoxItem { Content = why == null ? t : $"{t}  ({why})", Tag = w, IsEnabled = why == null, IsSelected = w == now });
            c.SelectionChanged += (_, _) => { if (c.SelectedItem is ComboBoxItem i) Remember((string)i.Tag); }; e = c;
        }
        System.Windows.Automation.AutomationProperties.SetName(e is DockPanel p ? p.Children[1] : e, o.Title);
        e.IsEnabled = on;
        return Line(o.Title, string.Join(" ", new[] { o.Hint, o.OriginalHint(Selected), o.Id == "scaling" ? FsrUsed() : o.Id.StartsWith("resolution") ? Drawing() : "" }.Where(x => x != "")), e);
    }

    // ---- Graphics ------------------------------------------------------------------------------------------------
    void PresetRow(Panel l)
    {
        Heading(l, T("Presets", "Schnellwahl"));
        var best = Recommended(); var text = ""; var i = 0;
        var r = new WrapPanel { Margin = new(0, 6, 0, 0) };
        foreach (var (name, what, values) in Presets())
        {
            var on = values.All(w => W(w.Key) == w.Value);
            var k = MakeButton(name + (i == best ? T(" (recommended)", " (empfohlen)") : ""), () => { foreach (var (id, w) in values) Values[Place(id)] = w; SaveSettings(); Rebuild(); });
            k.ToolTip = what;
            if (on) { k.BorderBrush = P("RedLight"); k.Foreground = P("RedLight"); text = what; }
            r.Children.Add(Inset(k, 0, 0, 8, 4)); i++;
        }
        l.Children.Add(r);
        l.Children.Add(Inset(Txt((text == "" ? T("Your own mix.", "Deine eigene Mischung.") : text) + T(" A preset sets upscaler, step, anti-aliasing, filtering and sharpness for your monitor.", " Die Schnellwahl stellt Upscaler, Stufe, Kantenglättung, Filterung und Schärfe passend zu deinem Monitor ein."), 12.5, P("Muted")), 0, 4));
    }
    static void GraphicsExtra(Panel l)
    {
        Heading(l, T("Still in progress", "Noch in Arbeit"));
        l.Children.Add(Disabled(T("Frame generation", "Zwischenbilder (Frame Generation)"), T("Not finished. All games can run at real 120 frames and more instead.", "Noch nicht fertig. Alle Spiele können stattdessen mit echten 120 Bildern und mehr laufen.")));
        l.Children.Add(Disabled(T("Turn off motion blur", "Bewegungsunschärfe abschalten"), T("Has to be found in each game first.", "Muss in jedem Spiel erst gefunden werden.")));
        l.Children.Add(Disabled(T("Turn off depth of field", "Tiefenunschärfe abschalten"), T("Has to be found in each game first.", "Muss in jedem Spiel erst gefunden werden.")));
        l.Children.Add(Disabled(T("HUD size", "Größe der Anzeigen im Spiel (HUD)"), T("Has to be found in each game first.", "Muss in jedem Spiel erst gefunden werden.")));
    }

    // ---- Performance ---------------------------------------------------------------------------------------------
    void ShaderRow(Panel l)
    {
        var s = Selected;
        long n = Directory.Exists(s.ShaderFolder) ? new DirectoryInfo(s.ShaderFolder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
        var k = MakeButton(T("Clear", "Leeren"), () =>
        {
            if (!Ask(T($"Delete the stored shaders of {s.Name}?\n\nSaves stay. The next session stutters a little until they are back.", $"Die gespeicherten Shader von {s.Name} löschen?\n\nSpielstände bleiben. Beim nächsten Spielen ruckelt es am Anfang etwas, bis sie wieder da sind."))) return;
            Directory.Delete(s.ShaderFolder, true); Directory.CreateDirectory(s.ShaderFolder); Rebuild();   // empty, not gone: otherwise the next start copies the old ones back in
        });
        k.HorizontalAlignment = HorizontalAlignment.Left; k.IsEnabled = n > 0 && gameProcess == null;
        l.Children.Add(Line(T("Shader cache of ", "Shader-Speicher von ") + s.Name, T($"Uses {n / 1048576.0:0.0} MB. Clearing helps with picture errors after an update.", $"Belegt {n / 1048576.0:0.0} MB. Leeren hilft bei Bildfehlern nach einem Update."), k));
    }

    // ---- Game ----------------------------------------------------------------------------------------------------
    void GameExtra(Panel l)
    {
        var s = Selected; var all = Backups(s);
        var now = MakeButton(T("Back up now", "Jetzt sichern"), () => { Tell(BackUp(s, true) is { } z ? T("Backed up: ", "Gesichert: ") + Path.GetFileName(z) : T("There is no save yet.", "Es gibt noch keinen Spielstand.")); Rebuild(); });
        now.IsEnabled = Saves(s) > 0;
        l.Children.Add(Line(s.Name, Saves(s) == 0 ? T("No saves yet.", "Noch kein Spielstand vorhanden.") : T($"{Saves(s)} saves, {all.Length} backups.", $"{Saves(s)} Spielstände, {all.Length} Sicherungen."),
            Row(8, now, MakeButton(T("Open folder", "Ordner öffnen"), () => OpenFolder(s.SaveFolder)))));
        if (all.Length > 0)
        {
            var c = new ComboBox { SelectedIndex = 0 };
            foreach (var z in all) c.Items.Add(new ComboBoxItem { Content = Path.GetFileNameWithoutExtension(z).Replace('_', ' '), Tag = z });
            l.Children.Add(Line(T("Restore a backup", "Sicherung zurückholen"), T("The current saves are backed up first.", "Der jetzige Stand wird vorher selbst gesichert."), c));
            var k = MakeButton(T("Restore", "Zurückholen"), () =>
            {
                if (!Ask(T($"Restore the backup of {((ComboBoxItem)c.SelectedItem).Content}?", $"Die Sicherung vom {((ComboBoxItem)c.SelectedItem).Content} zurückholen?"))) return;
                RestoreBackup(s, (string)((ComboBoxItem)c.SelectedItem).Tag); Tell(T("Done.", "Fertig.")); Rebuild();
            });
            k.HorizontalAlignment = HorizontalAlignment.Right; k.IsEnabled = gameProcess == null; l.Children.Add(k);
        }
        void Import(string from)
        {
            try { Tell(T($"Saves taken over: {ImportSaves(s, from)}. The old state is in the backups.", $"Übernommene Spielstände: {ImportSaves(s, from)}. Der alte Stand liegt in den Sicherungen.")); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { Tell(e.Message); }
            Rebuild();
        }
        var export = MakeButton(T("Export", "Exportieren"), () =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP|*.zip", FileName = $"{s.Id}-saves_{Timestamp()}.zip" };
            if (d.ShowDialog(this) == true) { ExportSaves(s, d.FileName); Tell(T("Saved: ", "Gespeichert: ") + d.FileName); }
        });
        export.IsEnabled = Saves(s) > 0;
        var zip = MakeButton(T("Import ZIP", "ZIP importieren"), () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" }; if (d.ShowDialog(this) == true) Import(d.FileName); });
        var folder = MakeButton(T("Import folder", "Ordner importieren"), () => { var d = new Microsoft.Win32.OpenFolderDialog(); if (d.ShowDialog(this) == true) Import(d.FolderName); });
        zip.IsEnabled = folder.IsEnabled = gameProcess == null;
        l.Children.Add(Line(T("Take saves with you", "Spielstände mitnehmen"), T("Saves are inside the launcher's folder: export them before you delete it or move to another PC. Importing also takes RPCS3's savedata folder (not tested yet).", "Spielstände liegen im Ordner des Launchers: vor dem Löschen oder einem PC-Wechsel exportieren. Importieren geht auch mit dem Ordner savedata von RPCS3 (noch nicht getestet)."),
            Row(8, export, zip, folder), double.NaN));
        Heading(l, T("Screenshots", "Bildschirmfotos"));
        var o = MakeButton(T("Open folder", "Ordner öffnen"), () => OpenFolder(ScreenshotsFolder)); o.HorizontalAlignment = HorizontalAlignment.Left;
        l.Children.Add(Line(T("F12 in the game", "F12 im Spiel"), T("Saves the picture as a PNG.", "Speichert das Bild als PNG."), o));
    }

    static void Cheats(Panel l)
    {
        l.Children.Add(Inset(Txt(T("Applies from the next game start.", "Gilt ab dem nächsten Start eines Spiels."), 12.5, P("Muted")), 0, 4));
    }

    // ---- Controls ------------------------------------------------------------------------------------------------
    Pad? pad;
    Dictionary<string, Shape>? padPicture;
    Ellipse? stickL, stickR; TextBlock? padText; Button? rumble;
    (string Id, int Slot)? waiting;

    void BuildPadPicture(Panel l)
    {
        if (gameProcess == null) pad ??= new Pad();
        padPicture = [];
        var c = new Canvas { Width = 440, Height = 236 };
        void Add(Shape s, double x, double y, string? id = null) { Canvas.SetLeft(s, x); Canvas.SetTop(s, y); c.Children.Add(s); if (id != null) padPicture[id] = s; }
        Shape Form(Shape s, double b, double h) { s.Width = b; s.Height = h; s.Stroke = P("Muted"); s.StrokeThickness = 1.5; s.Fill = P("Card"); return s; }
        Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M92,48 C130,36 310,36 348,48 C392,60 424,150 420,206 C418,236 384,238 370,212 C354,184 340,170 312,170 L128,170 C100,170 86,184 70,212 C56,238 22,236 20,206 C16,150 48,60 92,48 Z"), Stroke = P("Muted"), StrokeThickness = 1.5, Fill = new SolidColorBrush(Color.FromRgb(26, 20, 20)) }, 0, 0);
        foreach (var (id, x, y, b) in new[] { ("lt", 88, 2, 62), ("lb", 80, 24, 78), ("rt", 290, 2, 62), ("rb", 282, 24, 78) }) Add(Form(new Rectangle { RadiusX = 7, RadiusY = 7 }, b, 18), x, y, id);
        foreach (var (id, x, y) in new[] { ("up", 98, 66), ("down", 98, 110), ("left", 76, 88), ("right", 120, 88) }) Add(Form(new Rectangle { RadiusX = 4, RadiusY = 4 }, 21, 21), x, y, id);
        foreach (var (id, x, y) in new[] { ("y", 322, 62), ("a", 322, 110), ("x", 298, 86), ("b", 346, 86) }) Add(Form(new Ellipse(), 24, 24), x, y, id);
        Add(Form(new Rectangle { RadiusX = 5, RadiusY = 5 }, 26, 11), 158, 72, "back"); Add(Form(new Rectangle { RadiusX = 5, RadiusY = 5 }, 26, 11), 256, 72, "start"); Add(Form(new Ellipse(), 22, 22), 209, 92, "guide");
        Add(Form(new Ellipse(), 48, 48), 142, 120, "ls"); Add(Form(new Ellipse(), 48, 48), 250, 120, "rs");
        stickL = new Ellipse { Width = 22, Height = 22, Fill = P("Gold"), IsHitTestVisible = false }; stickR = new Ellipse { Width = 22, Height = 22, Fill = P("Gold"), IsHitTestVisible = false };
        Add(stickL, 155, 133); Add(stickR, 263, 133);
        l.Children.Add(c);
        padText = Txt("", 14); padText.TextAlignment = TextAlignment.Center;
        rumble = MakeButton(T("Test vibration", "Vibration testen"), () => pad?.Rumble());
        var r = Row(14, padText, rumble); r.HorizontalAlignment = HorizontalAlignment.Center; r.Margin = new(0, 6, 0, 0); l.Children.Add(r);
        PadTick();
    }
    void PadTick()
    {
        if (padPicture == null || padText == null) return;
        var before = pad?.Name ?? "";
        pad?.Read();
        rumble!.IsEnabled = pad?.Connected == true;
        padText.Text = pad?.Connected == true ? pad.Name : gameProcess != null ? T("The game is using the controller.", "Der Controller gehört gerade dem Spiel.") : T("No controller found. Just connect one: PS5, PS4, PS3, Xbox and others.", "Kein Controller gefunden. Einfach anschließen: PS5, PS4, PS3, Xbox und andere.");
        if (pad == null) return;
        foreach (var (id, s) in padPicture) s.Fill = pad.Pressed.Contains(id) ? P("RedLight") : P("Card");
        var tot = int.Parse(W("deadzone")) / 100.0;
        void Stick(Ellipse e, double x, double y, double mx, double my) { if (Math.Sqrt(x * x + y * y) < tot) x = y = 0; Canvas.SetLeft(e, mx + x * 13); Canvas.SetTop(e, my + y * 13); }
        Stick(stickL!, pad.Axes[0], pad.Axes[1], 155, 133); Stick(stickR!, pad.Axes[2], pad.Axes[3], 263, 133);
        if (pad.Name != before && IsLoaded) Dispatcher.BeginInvoke(Rebuild);   // the button names below depend on the controller
    }
    string ButtonName(string k)
    {
        var ps = pad?.Connected != true || pad.PlayStation;
        return k switch
        {
            "a" => ps ? T("✕ Cross", "✕ Kreuz") : "A", "b" => ps ? T("○ Circle", "○ Kreis") : "B", "x" => ps ? T("□ Square", "□ Quadrat") : "X", "y" => ps ? T("△ Triangle", "△ Dreieck") : "Y",
            "lb" => ps ? "L1" : "LB", "rb" => ps ? "R1" : "RB", "lt" => ps ? "L2" : "LT", "rt" => ps ? "R2" : "RT", "ls" => ps ? "L3" : T("Left stick", "Linker Stick"), "rs" => ps ? "R3" : T("Right stick", "Rechter Stick"),
            "back" => ps ? "Share / Select" : "View", "start" => ps ? "Options / Start" : "Menu", "guide" => ps ? T("PS button", "PS-Taste") : T("Xbox button", "Xbox-Taste"),
            "up" => T("D-pad ↑", "Steuerkreuz ↑"), "down" => T("D-pad ↓", "Steuerkreuz ↓"), "left" => T("D-pad ←", "Steuerkreuz ←"), "right" => T("D-pad →", "Steuerkreuz →"), _ => T("Not assigned", "Nicht belegt"),
        };
    }
    void Binding(Panel l)
    {
        Heading(l, T("Keyboard and mouse", "Tastatur und Maus"));
        l.Children.Add(Inset(Txt(T("Click a field and press the new key. Esc cancels, right click clears the field.", "Auf ein Feld klicken und die neue Taste drücken. Esc bricht ab, Rechtsklick leert das Feld."), 12.5, P("Muted")), 0, 2, 0, 4));
        foreach (var t in Keys)
        {
            var b = Values["key." + t.Id].Split(',', StringSplitOptions.RemoveEmptyEntries);
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            for (var i = 0; i < 2; i++)
            {
                var slot = i; var here = waiting == (t.Id, i);
                var k = MakeButton(here ? T("Press a key …", "Taste drücken …") : i < b.Length ? Devices.KeyText(b[i]) : "–", () => { waiting = (t.Id, slot); RefreshBinding(); });
                k.Margin = new(i == 0 ? 0 : 4, 0, i == 0 ? 4 : 0, 0); if (here) { k.BorderBrush = P("RedLight"); k.Foreground = P("RedLight"); }
                k.PreviewMouseRightButtonDown += (_, e) => { if (waiting != null) return; e.Handled = true; Assign(t.Id, slot, null); };
                g.Children.Add(k);
            }
            var z = Line(T(t.En, t.De), "", g, 330); z.Margin = new(0, 3, 0, 3); l.Children.Add(z);
        }
        Heading(l, "Controller");
        l.Children.Add(Inset(Txt(T("Which controller button presses which PS3 button.", "Welcher Knopf am Controller welche Taste der PS3 drückt."), 12.5, P("Muted")), 0, 2, 0, 4));
        foreach (var t in Keys.Where(t => t.Pad != ""))
        {
            var c = new ComboBox();
            foreach (var k in PadButtons) c.Items.Add(new ComboBoxItem { Content = ButtonName(k), Tag = k, IsSelected = Values["pad." + t.Id] == k });
            c.SelectionChanged += (_, _) => { if (c.SelectedItem is ComboBoxItem i) Set("pad." + t.Id, (string)i.Tag); };
            var z = Line(T(t.En, t.De), "", c, 330); z.Margin = new(0, 3, 0, 3); l.Children.Add(z);
        }
    }
    void RefreshBinding() { var w = waiting; Dispatcher.BeginInvoke(() => { waitNext = w; Rebuild(); }); }
    (string, int)? waitNext;

    void Assign(string id, int slot, string? key) { AssignKey(id, slot, key); waiting = null; Dispatcher.BeginInvoke(Rebuild); }
    void KeyPressed(object o, KeyEventArgs e)
    {
        if (waiting is not { } w) return;
        e.Handled = true;
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k == Key.Escape) { waiting = null; Dispatcher.BeginInvoke(Rebuild); return; }
        if (Devices.KeyName(KeyInterop.VirtualKeyFromKey(k)) is { } n) Assign(w.Id, w.Slot, n);
    }
    void MousePressed(object o, MouseButtonEventArgs e)
    {
        if (waiting is not { } w) return;
        e.Handled = true;
        Assign(w.Id, w.Slot, "Mouse" + e.ChangedButton switch { MouseButton.Left => 1, MouseButton.Right => 2, MouseButton.Middle => 3, MouseButton.XButton1 => 4, _ => 5 });
    }

    // ---- Trophies ------------------------------------------------------------------------------------------------
    bool showSecret;
    void TrophiesPage(Panel l)
    {
        var s = Selected; var all = Trophies(s); var n = all.Count(t => t.When != null);
        Heading(l, s.Name);
        if (all.Count == 0) { l.Children.Add(Txt(T("No trophies found.", "Keine Trophäen gefunden."), 14, P("Muted"))); return; }
        var bar = new Grid { Height = 8, Margin = new(0, 6, 0, 8) };
        bar.ColumnDefinitions.Add(new() { Width = new(n, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new() { Width = new(all.Count - n, GridUnitType.Star) });
        var hg = new Rectangle { Fill = P("Card"), RadiusX = 4, RadiusY = 4 }; Grid.SetColumnSpan(hg, 2); bar.Children.Add(hg); bar.Children.Add(new Rectangle { Fill = P("Gold"), RadiusX = 4, RadiusY = 4 });
        l.Children.Add(bar);
        var button = MakeButton(showSecret ? T("Hide secret ones", "Geheime verbergen") : T("Show secret ones", "Geheime zeigen"), () => { showSecret = !showSecret; Rebuild(); });
        l.Children.Add(Line(T($"{n} of {all.Count} earned", $"{n} von {all.Count} erreicht"), T("Trophies stay on your PC. They are not sent to the PlayStation Network.", "Trophäen bleiben auf deinem PC. Sie gehen nicht an das PlayStation Network."), button, double.NaN));
        foreach (var t in all.OrderByDescending(t => t.When))
        {
            var why = t.Secret && t.When == null && !showSecret;
            var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = new(64) }); g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            if (!why && t.Picture != null)
            {
                var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.DecodePixelWidth = 104; b.StreamSource = new MemoryStream(t.Picture); b.EndInit();
                g.Children.Add(new Image { Source = b, Width = 52, Height = 52, HorizontalAlignment = HorizontalAlignment.Left });
            }
            else { var f = Txt("?", 26, P("Muted"), true); f.Margin = new(16, 0, 0, 0); g.Children.Add(f); }
            var m = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            m.Children.Add(Txt(why ? T("Secret trophy", "Geheime Trophäe") : t.Name, 14.5)); m.Children.Add(Txt(why ? "" : t.Text, 12.5, P("Muted")));
            Grid.SetColumn(m, 1); g.Children.Add(m);
            var (kind, color) = t.Kind switch { 'P' => (T("Platinum", "Platin"), "#B9C7E0"), 'G' => ("Gold", "#D9A93F"), 'S' => (T("Silver", "Silber"), "#B8B8B8"), _ => ("Bronze", "#B4713D") };
            var r = Txt(kind + (t.When is { } w ? $"\n{w:d}" : ""), 12.5, (Brush)new BrushConverter().ConvertFromString(color)!); r.TextAlignment = TextAlignment.Right; r.Margin = new(12, 0, 4, 0); Grid.SetColumn(r, 2); g.Children.Add(r);
            l.Children.Add(new Border { Background = P("Card"), CornerRadius = new(5), Padding = new(8, 6, 8, 6), Margin = new(0, 0, 0, 6), Opacity = t.When == null ? .55 : 1, Child = g });
        }
    }

    // ---- Mods ----------------------------------------------------------------------------------------------------
    void ModPage(Panel l)
    {
        var s = Selected; var on = ActiveMods(s); var all = on.Concat(AllMods(s).Except(on)).ToList();
        Heading(l, s.Name);
        l.Children.Add(Line(T("Add a mod", "Mod hinzufügen"), T("Choose a ZIP file or drag it onto this page. The game's own files are never changed.", "Eine ZIP-Datei auswählen oder in diese Seite ziehen. Die Dateien des Spiels selbst werden nie verändert."), Row(8, MakeButton(T("Choose ZIP", "ZIP wählen"), () =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" };
            if (d.ShowDialog(this) == true) AddMod([d.FileName]);
        }, true), MakeButton(T("Open folder", "Ordner öffnen"), () => OpenFolder(s.ModFolder))), double.NaN));
        scroller!.AllowDrop = true; scroller.Background = Brushes.Transparent;
        scroller.Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f) AddMod(f); };
        if (all.Count == 0) l.Children.Add(Inset(Txt(T("No mods installed yet.", "Noch keine Mods installiert."), 14, P("Muted")), 0, 14));
        else l.Children.Add(Inset(Txt(T("The higher one wins when two mods change the same file.", "Weiter oben gewinnt, wenn zwei Mods dieselbe Datei ändern."), 12.5, P("Muted")), 0, 10, 0, 6));
        foreach (var m in all)
        {
            var i = on.IndexOf(m);
            var c = new CheckBox { IsChecked = i >= 0 }; System.Windows.Automation.AutomationProperties.SetName(c, m);
            void Toggle(bool use) { SetMods(s, use ? on.Append(m) : on.Where(x => x != m)); Dispatcher.BeginInvoke(Rebuild); }
            c.Checked += (_, _) => Toggle(true); c.Unchecked += (_, _) => Toggle(false);
            Button Slide(string t, int by) { var k = MakeButton(t, () => { on.RemoveAt(i); on.Insert(i + by, m); SetMods(s, on); Rebuild(); }); k.IsEnabled = i >= 0 && i + by >= 0 && i + by < on.Count; return k; }
            var skip = MakeButton(T("Remove", "Entfernen"), () =>
            {
                if (!Ask(T($"Move the mod “{m}” to the recycle bin?", $"Die Mod „{m}“ in den Papierkorb legen?"))) return;
                SetMods(s, on.Where(x => x != m));
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(Path.Combine(s.ModFolder, m), Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); Rebuild();
            });
            var d = new DockPanel(); var right = Row(6, Slide("↑", -1), Slide("↓", 1), skip); DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); d.Children.Add(Row(12, c, Txt(m, 14.5)));
            l.Children.Add(new Border { Background = P("Card"), CornerRadius = new(5), Padding = new(12, 8, 10, 8), Margin = new(0, 0, 0, 6), Child = d });
        }
        Heading(l, T("Where to get mods", "Woher Mods kommen"));
        l.Children.Add(Txt(T("We do not know of any finished mods for these PS3 versions yet. Mods for the PS2, PSP or PC games do not fit, because their files and texture names are different.", "Fertige Mods für diese PS3-Fassungen kennen wir noch keine. Mods für die Spiele auf PS2, PSP oder PC passen nicht, weil Dateien und Texturnamen dort anders sind."), 13.5, P("Muted")));
        Heading(l, T("How a mod is built", "So ist eine Mod aufgebaut"));
        l.Children.Add(Txt(T("Files are placed as in the game's USRDIR folder. New textures go in a “textures” subfolder as PNG or DDS.", "Dateien liegen wie im Ordner USRDIR des Spiels. Neue Texturen kommen in einen Unterordner „textures“ als PNG oder DDS."), 13.5, P("Muted")));
        l.Children.Add(OptionRow(Options.First(o => o.Id == "texture_dump")));
        var pictures = MakeButton(T("Open folder", "Ordner öffnen"), () => OpenFolder(s.TextureFolder)); pictures.HorizontalAlignment = HorizontalAlignment.Left;
        l.Children.Add(Line(T("Make your own textures", "Eigene Texturen machen"), T("1. Turn on saving and play the spot. 2. Edit a saved picture, larger is fine, but keep its file name. 3. Put it into a folder “textures”, zip that folder and add it above. The saved pictures belong to the game: share only your own.", "1. Speichern einschalten und die Stelle spielen. 2. Ein gespeichertes Bild bearbeiten, größer ist erlaubt, der Dateiname bleibt. 3. In einen Ordner „textures“ legen, den Ordner als ZIP packen und oben hinzufügen. Die gespeicherten Bilder gehören zum Spiel: nur eigene weitergeben."), pictures));
    }
    void AddMod(string[] files)
    {
        foreach (var f in files.Where(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
            try { InstallMod(Selected, f); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { Tell(Path.GetFileName(f) + ":\n" + e.Message); }
        Rebuild();
    }

    // ---- Support -------------------------------------------------------------------------------------------------
    void SupportPage(Panel l)
    {
        var s = Selected;
        Heading(l, T("Report and logs", "Melden und Protokolle"));
        void Form(string template) => Update.Open($"https://github.com/{Update.Repo}/issues/new?template={template}.yml&game={Uri.EscapeDataString(s.Name)}&system={Uri.EscapeDataString(Anonymise(SystemText()))}");
        l.Children.Add(Line(T("Something does not work", "Etwas funktioniert nicht"), T("Puts a report with logs, settings and PC details on your desktop and opens a form on GitHub. Drag the ZIP file into the form. Your Windows name is removed, and nothing is sent until you press Submit there.", "Legt einen Bericht mit Protokollen, Einstellungen und PC-Daten auf den Desktop und öffnet ein Formular bei GitHub. Zieh die ZIP-Datei in das Formular. Dein Windows-Name wird entfernt, und gesendet wird erst, wenn du dort auf Absenden drückst."), MakeButton(T("Report a problem", "Problem melden"), () =>
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"gow-report_{Timestamp()}.zip");
            ExportLogs(f); System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{f}\""); Form("problem");
        }, true), double.NaN));
        l.Children.Add(Line(T("An idea or a wish", "Eine Idee oder ein Wunsch"), T("A new option, better graphics, anything else.", "Eine neue Option, bessere Grafik oder etwas anderes."), MakeButton(T("Suggest", "Vorschlagen"), () => Form("idea")), double.NaN));
        l.Children.Add(Line(T("A wrong or odd translation", "Eine falsche oder komische Übersetzung"), T("Opens a short form on GitHub. Just write what you would say instead, in any language.", "Öffnet ein kurzes Formular auf GitHub. Schreib einfach, wie du es sagen würdest, in jeder Sprache."), MakeButton(T("Report it", "Melden"), () => Update.Open($"https://github.com/{Update.Repo}/issues/new?template=translation.yml&language={Uri.EscapeDataString(Languages.Now.Name)}")), double.NaN));
        l.Children.Add(Line(T("How does it run on your PC?", "Wie läuft es auf deinem PC?"), T("Especially welcome for NVIDIA and Intel cards, which we cannot test ourselves.", "Besonders hilfreich bei NVIDIA- und Intel-Karten, die wir selbst nicht testen können."), MakeButton(T("Give feedback", "Rückmeldung geben"), () => Form("feedback")), double.NaN));
        l.Children.Add(Line(T("Only the report", "Nur der Bericht"), T("Saves the same ZIP file where you like.", "Speichert dieselbe ZIP-Datei, wo du möchtest."), MakeButton(T("Export", "Exportieren"), () =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP|*.zip", FileName = $"gow-report_{Timestamp()}.zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
            if (d.ShowDialog(this) != true) return;
            ExportLogs(d.FileName); Tell(T("Saved: ", "Gespeichert: ") + d.FileName);
        }), double.NaN));
        l.Children.Add(Line(T("Logs of ", "Protokolle von ") + s.Name, T("Every start is recorded. The last 20 are kept.", "Jeder Start wird aufgezeichnet. Die letzten 20 bleiben."), MakeButton(T("Open folder", "Ordner öffnen"), () => OpenFolder(s.LogFolder)), double.NaN));
        if (LatestLog(s) is { } p && File.Exists(Path.Combine(p, "game.log")))
        {
            var lines = Read(Path.Combine(p, "game.log")).Split('\n');
            l.Children.Add(Inset(Txt(T("Last start: ", "Letzter Start: ") + Path.GetFileName(p).Replace('_', ' '), 12.5, P("Muted")), 0, 6, 0, 4));
            var box = new TextBox { Text = string.Join('\n', lines.TakeLast(200)), IsReadOnly = true, Height = 190, FontFamily = new("Consolas"), FontSize = 12, Padding = new(6), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            box.Loaded += (_, _) => box.ScrollToEnd(); l.Children.Add(box);
        }
        Heading(l, T("Your PC", "Dein PC"));
        l.Children.Add(Txt(SystemText(), 13, P("Muted")));
        Heading(l, T("When something is wrong", "Wenn etwas nicht stimmt"));
        foreach (var (a, b) in new[] {
            (T("The picture stutters", "Das Bild ruckelt"), T("Normal the first time while shaders are prepared. It becomes smooth afterwards.", "Beim ersten Mal normal: die Shader werden vorbereitet. Danach wird es flüssig.")),
            (T("Wrong colours or flickering", "Falsche Farben oder flackernde Flächen"), T("Clear the shader cache under Performance and start again.", "Unter Leistung den Shader-Speicher leeren und neu starten.")),
            (T("The controller does not react", "Der Controller reagiert nicht"), T("Check under Controls whether the buttons light up. Steam can block it.", "Unter Steuerung prüfen, ob die Knöpfe im Bild aufleuchten. Steam kann ihn blockieren.")) })
            { l.Children.Add(Inset(Txt(a, 14), 0, 6)); l.Children.Add(Txt(b, 12.5, P("Muted"))); }
    }

    // ---- Setup (reached from the home and launcher pages) --------------------------------------------------------
    void SetupPage(Panel l)
    {
        var busy = setup != null || checking != "";
        void Pick(string key, string title, string hint, params (string Text, Func<string?> Choose)[] ways)
        {
            var row = Row(8, [.. ways.Select(w => MakeButton(w.Text, () => { if (w.Choose() is { } p) UseCopy(key, p); })), MakeButton("✕", () => { Set(key, ""); Rebuild(); })]);
            row.IsEnabled = !busy;
            l.Children.Add(Line(title, checking == key ? T("Checking ...", "Wird geprüft ...") : Values[key] == "" ? hint : Values[key], row, double.NaN));
        }
        string? Folder() { var d = new Microsoft.Win32.OpenFolderDialog(); return d.ShowDialog(this) == true ? d.FolderName : null; }
        string? File(string filter) { var d = new Microsoft.Win32.OpenFileDialog { Filter = filter }; return d.ShowDialog(this) == true ? d.FileName : null; }
        Heading(l, T("1. Your own games", "1. Deine eigenen Spiele"));
        l.Children.Add(Inset(Txt(T("The European discs BCES00791 and BCES01277, as an extracted folder, a jailbreak folder or a decrypted ISO. Your copy is only read, never changed. A folder stays where it is. An ISO is unpacked and needs its size in free space again. Other editions, such as the American one, have never been tested. You are welcome to try yours: the setup checks whether it fits. Please report whether it works.",
            "Die europäischen Discs BCES00791 und BCES01277, als entpackter Ordner, Jailbreak-Ordner oder entschlüsselte ISO. Deine Kopie wird nur gelesen, nie verändert. Ein Ordner bleibt, wo er ist. Eine ISO wird entpackt und braucht ihre Größe noch einmal als freien Platz. Andere Ausgaben, zum Beispiel die amerikanische, wurden nie getestet. Probier deine gern aus: Die Einrichtung prüft, ob sie passt. Bitte melde, ob es geht."), 13, P("Muted")), 0, 2, 0, 4));
        foreach (var (key, title, _) in Collections)
            Pick(key, title, T("Not chosen. One of the two is enough.", "Nicht gewählt. Eine von beiden reicht."), (T("Folder", "Ordner"), Folder), ("ISO", () => File("ISO|*.iso")));
        Heading(l, T("2. Build the games", "2. Spiele bauen"));
        var go = setup == null ? MakeButton(T("Start setup", "Einrichtung starten"), StartSetup, true) : MakeButton(T("Stop", "Abbrechen"), () => setup?.Kill(true));
        go.IsEnabled = setup != null || gameProcess == null && checking == "";
        l.Children.Add(Line(T("This is all you need", "Mehr brauchst du nicht"), T("The first time it downloads about 0.4 GB of free tools into this folder, then it builds each game in a few minutes. Everything stays inside the launcher's folder. If it stops, starting it again continues where it was.", "Beim ersten Mal lädt der Launcher etwa 0,4 GB freie Werkzeuge in diesen Ordner, dann baut er jedes Spiel in ein paar Minuten. Alles bleibt im Ordner des Launchers. Nach einem Abbruch geht es beim nächsten Start dort weiter."), go, double.NaN));
        setupText = Txt("", 15); setupDetail = Txt("", 13, P("Muted")); setupTime = Txt("", 12.5, P("Muted")); setupNumber = Txt("", 20, P("RedLight"), true);
        setupBar = new ProgressBar { Height = 12, Foreground = P("Red"), Background = P("Panel"), BorderThickness = new(0), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 0) };
        System.Windows.Automation.AutomationProperties.SetName(setupBar, T("Progress", "Fortschritt"));
        if (setupStep != "") l.Children.Add(Inset(setupText, 0, 8, 0, 2));
        if (setup != null)
        {
            var d = new DockPanel { Margin = new(0, 2, 0, 2) }; setupNumber.Width = 64; setupNumber.TextAlignment = TextAlignment.Right; DockPanel.SetDock(setupNumber, Dock.Right); d.Children.Add(setupNumber); d.Children.Add(setupBar);
            l.Children.Add(d); l.Children.Add(setupDetail); l.Children.Add(Inset(setupTime, 0, 2, 0, 8));
        }
        setupRows.Clear(); setupWas.Clear();
        foreach (var s in Games) { setupWas[s.Id] = (Obstacle(s), Outdated(s)); setupRows[s.Id] = Txt("", 14); l.Children.Add(Inset(setupRows[s.Id], 0, 4)); }
        ShowSetup();
    }

    static (string Key, string Title, string Disc)[] Collections => [("setup.1", "God of War Collection", "BCES00791"), ("setup.2", "God of War Collection: Volume II", "BCES01277")];
    string checking = "";
    /// <summary>Looks at once whether the chosen copy is the right one, and says so if it is not.</summary>
    async void UseCopy(string key, string path)
    {
        checking = key; Rebuild();
        var (disc, problem, note) = await Identify(path);
        checking = "";
        if (problem != "") { Rebuild(); MessageBox.Show(this, $"{problem}\n\n{path}", "God of War Collection", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        if (note != "") MessageBox.Show(this, note, "God of War Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        var right = Collections.FirstOrDefault(c => c.Disc == disc, Collections.First(c => c.Key == key));
        Set(right.Key, path); Rebuild();
        if (right.Key != key) MessageBox.Show(this, T($"This is {right.Title} ({disc}), not {Collections.First(c => c.Key == key).Title}. It was put into its own field.", $"Das ist {right.Title} ({disc}), nicht {Collections.First(c => c.Key == key).Title}. Sie steht jetzt in ihrem eigenen Feld."), "God of War Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // The setup runs on its own: the pages only show these values, so changing pages or the language never touches it.
    System.Diagnostics.Process? setup; string setupStep = "", setupWhat = ""; int setupPercent; DateTime setupSince; Game? setupGame; readonly HashSet<string> setupDone = [];
    TextBlock? setupText, setupDetail, setupTime, setupNumber, setupTab; ProgressBar? setupBar; readonly Dictionary<string, TextBlock> setupRows = []; readonly Dictionary<string, (string Why, bool Old)> setupWas = [];
    void StartSetup()
    {
        setupPercent = 0; setupStep = T("Starting ...", "Startet ..."); setupWhat = ""; setupGame = null; setupDone.Clear(); setupSince = DateTime.Now;
        setup = Setup(line => Dispatcher.BeginInvoke(() => SetupLine(line)));
        if (setup is not { } p) { setupStep = ""; Tell(T("Python 3.12 or newer is missing. The release from GitHub brings its own; the source code needs it from python.org.", "Python 3.12 oder neuer fehlt. Das fertige Paket von GitHub bringt es mit, der reine Quellcode braucht es von python.org.")); return; }
        p.Exited += (_, _) => { p.WaitForExit(); Dispatcher.BeginInvoke(() => { if (setupStep.StartsWith('[')) setupStep = T("Stopped. Starting it again continues where it was.", "Abgebrochen. Beim nächsten Start geht es dort weiter."); setup = null; setupGame = null; p.Dispose(); Rebuild(); }); };
        Rebuild();
    }
    void SetupLine(string line)
    {
        if (System.Text.RegularExpressions.Regex.Match(line, @"^\s*(\d+) %(?:  (.*))?$") is { Success: true } m) { setupPercent = int.Parse(m.Groups[1].Value); if (m.Groups[2].Value != "") setupWhat = m.Groups[2].Value; }
        else if (line.StartsWith('['))
        {
            if (setupGame != null) setupDone.Add(setupGame.Id);
            setupGame = line.StartsWith("[4") ? Games.FirstOrDefault(s => line.Contains($" {s.Name} (")) : null;
            setupStep = line; setupWhat = ""; setupPercent = 0;
            if (page is "Home" or "Setup") Rebuild();   // a game was finished or got its picture
        }
        else if (line.Trim() != "") { if (setup == null || !line.StartsWith(' ')) setupStep = line.Trim(); else { setupStep = setupStep.Split('\n')[0] + "\n" + line.Trim(); setupWhat = ""; setupPercent = 0; } }
        ShowSetup();
    }
    void ShowSetup()
    {
        if (setupTab != null) setupTab.Text = (setup == null ? "" : T("Setup", "Einrichtung") + (setupGame == null ? "" : $" {setupGame.Name}") + $" {setupPercent} %  ·  ") + $"v{Core.Version}  ·  Windows";
        if (page != "Setup" || setupText == null) return;
        setupText.Text = setupStep; setupDetail!.Text = setupWhat; setupBar!.Value = setupPercent; setupNumber!.Text = $"{setupPercent} %";
        var d = DateTime.Now - setupSince;
        setupTime!.Text = T($"Running for {(int)d.TotalMinutes}:{d.Seconds:00}. You can use all other pages meanwhile.", $"Läuft seit {(int)d.TotalMinutes}:{d.Seconds:00}. Alle anderen Seiten kannst du solange benutzen.");
        foreach (var s in Games)
        {
            var (row, (why, old)) = (setupRows[s.Id], setupWas[s.Id]);
            var (sign, text, ready) = setup != null && s == setupGame ? ("▸", T($": {setupPercent} %", $": {setupPercent} %"), true)
                : setup != null && !setupDone.Contains(s.Id) && setupGame != null && Array.IndexOf(Games, s) > Array.IndexOf(Games, setupGame) ? ("–", T(": waiting", ": wartet"), false)
                : why != "" ? ("–", ": " + why, false) : old ? ("↻", T(": an update is ready to be built", ": Update bereit zum Bauen"), true) : ("✓", T(": ready, 100 %", ": fertig, 100 %"), true);
            row.Text = $"{sign}  {s.Name}{text}"; row.Foreground = P(ready ? "Gold" : "Muted");
        }
    }

    // ---- Launcher ------------------------------------------------------------------------------------------------
    /// <summary>Installs a release, newer or older, or opens its page where that is not possible.</summary>
    Button InstallButton(Update.Release r, bool red)
    {
        Button? go = null;
        var older = Update.Older(r);
        return go = MakeButton(!Update.CanInstall(r, Root) ? T("Open the download page", "Download-Seite öffnen") : older ? T($"Go back to {r.Name}", $"Zurück zu {r.Name}") : T($"Install {r.Name} ({r.Package!.Value.Size >> 20} MB)", $"{r.Name} installieren ({r.Package!.Value.Size >> 20} MB)"), async () =>
        {
            if (!Update.CanInstall(r, Root)) { Update.Open(r.Link); return; }
            if (gameProcess != null) { Tell(T("Please quit the game first.", "Bitte erst das Spiel beenden.")); return; }
            if (setup != null) { Tell(T("The setup is still running. Please wait until it is done.", "Die Einrichtung läuft noch. Bitte warte, bis sie fertig ist.")); return; }
            if (older && !Ask(T($"Go back to version {r.Name}?\n\nSaves, settings and mods stay. The games have to be built again afterwards, which takes a few minutes each. You can return to version {Core.Version} the same way.",
                $"Zurück zu Version {r.Name}?\n\nSpielstände, Einstellungen und Mods bleiben. Die Spiele müssen danach neu gebaut werden, das dauert je einige Minuten. Zu Version {Core.Version} kommst du genauso wieder zurück."))) return;
            if (r.Preview && !Ask(T($"{r.Name} is a preview: new things to try, not fully tested yet.\n\nYour saves are backed up first, and you can go back at any time. Install it?",
                $"{r.Name} ist eine Vorschau: Neues zum Ausprobieren, noch nicht fertig getestet.\n\nVorher werden deine Spielstände gesichert, und du kannst jederzeit zurück. Installieren?"))) return;
            go!.IsEnabled = false;
            try
            {
                foreach (var s in Games) BackUp(s);
                if (File.Exists(SettingsFile)) File.Copy(SettingsFile, Path.Combine(Root, "launcher", $"settings.before-{r.Name}.json"), true);
                await Update.Install(r, Root, n => Dispatcher.BeginInvoke(() => go.Content = $"{n} %"));
            }
            catch (Exception e) when (e is IOException or System.Net.Http.HttpRequestException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException) { Tell(e.Message); Rebuild(); return; }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Root, "God of War Collection.exe"), "--updated") { WorkingDirectory = Root }); Close();
        }, red);
    }

    // ---- Versions (reached from the version number at the top right) ---------------------------------------------
    void VersionPage(Panel l)
    {
        l.Children.Add(Txt(T($"Installed: {Core.Version}", $"Installiert: {Core.Version}"), 16));
        l.Children.Add(Inset(Txt(T("Updates, previews that are not fully tested yet, and every older version. Saves, settings and mods stay with every change, and a backup of your saves is made first.",
            "Updates, noch nicht fertig getestete Vorschauen und jede ältere Version. Spielstände, Einstellungen und Mods bleiben bei jedem Wechsel, und vorher werden deine Spielstände gesichert."), 13, P("Muted")), 0, 4, 0, 8));
        if (Update.Managed) { l.Children.Add(Txt(T("RecompLauncher installs the versions of this program. Choose one there.", "RecompLauncher installiert die Versionen dieses Programms. Wähle sie dort."), 13)); return; }
        l.Children.Add(Inset(Row(8, MakeButton(T("Check now", "Jetzt suchen"), async () => { await Update.Check(); if (page == "Versions") Rebuild(); }), MakeButton("GitHub", () => Update.Open(Update.Page)), Txt(Update.State, 12.5, P("Muted"))), 0, 0, 0, 8));
        foreach (var r in Update.All)
        {
            var here = r.Name == Core.Version;
            var mark = here ? T("Installed", "Installiert") : r.Preview ? T("Preview", "Vorschau") : r == Update.All.FirstOrDefault(x => !x.Preview) ? T("Latest", "Neueste") : "";
            FrameworkElement right = here ? Txt("✓", 16, P("Gold")) : InstallButton(r, r == Update.Newer);
            l.Children.Add(Line($"{r.Name}{(mark == "" ? "" : "  ·  " + mark)}", r.Date == default ? "" : r.Date.ToLocalTime().ToString("d"), right, double.NaN));
            if (r.Notes.Trim() != "") l.Children.Add(Inset(new Expander { Header = Txt(T("What changed", "Was sich geändert hat"), 12.5, P("Muted")), Foreground = P("Muted"), Content = Inset(Txt(r.Notes.Trim(), 12.5, P("Muted")), 20, 4, 0, 6) }, 0, 0, 0, 8));
        }
    }

    void LauncherExtra(Panel l)
    {
        Button K(string t, Action f) { var k = MakeButton(t, f); k.HorizontalAlignment = HorizontalAlignment.Left; return k; }
        void Shortcut(string name, string command)
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var v = sh.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name + ".lnk"));
            v.TargetPath = Environment.ProcessPath; v.Arguments = command; v.WorkingDirectory = Root; v.Save();
            Tell(T("The shortcut is on the desktop.", "Die Verknüpfung liegt auf dem Desktop."));
        }
        Heading(l, "Updates");
        l.Children.Add(Inset(Row(8, K(T("Check now", "Jetzt suchen"), async () => { await Update.Check(); Rebuild(); }), K(T("All versions", "Alle Versionen"), () => ShowPage("Versions")), Txt(Update.State, 12.5, P("Muted"))), 0, 6, 0, 0));
        if (Update.Newer is { } r)
        {
            l.Children.Add(Inset(Txt(r.Title, 16), 0, 12)); l.Children.Add(Inset(Txt(r.Notes.Trim(), 13, P("Muted")), 0, 2, 0, 8));
            var go = InstallButton(r, true);
            go.HorizontalAlignment = HorizontalAlignment.Left; l.Children.Add(go);
        }
        Heading(l, T("Tools", "Werkzeuge"));
        l.Children.Add(Line(T("Set up games", "Spiele einrichten"), T("Choose your discs again, or build the games after an update.", "Discs neu wählen oder die Spiele nach einem Update bauen."), K(T("Open", "Öffnen"), () => ShowPage("Setup"))));
        l.Children.Add(Line(T("Launcher on the desktop", "Launcher auf dem Desktop"), "", K(T("Create", "Anlegen"), () => Shortcut("God of War Collection", ""))));
        l.Children.Add(Line(Selected.Name + T(" on the desktop", " auf dem Desktop"), T("Starts this game at once, without the launcher.", "Startet dieses Spiel sofort, ohne den Launcher."), K(T("Create", "Anlegen"), () => Shortcut(Selected.Name, "--start " + Selected.Id))));
        l.Children.Add(Line(T("Reset everything", "Alles zurücksetzen"), T("All settings and keys. Saves and mods stay.", "Alle Einstellungen und Tasten. Spielstände und Mods bleiben."), K(T("Reset", "Zurücksetzen"), () =>
        {
            if (!Ask(T("Really reset all settings?", "Wirklich alle Einstellungen zurücksetzen?"))) return;
            foreach (var k in Values.Keys.Where(k => !k.StartsWith("time.") && !k.StartsWith("mods.") && k is not ("game" or "interface")).ToList()) Values.Remove(k);
            SaveSettings(); LoadSettings(); SaveSettings(); Rebuild();
        })));
        Heading(l, T("What's new", "Neuigkeiten"));
        foreach (var (title, points) in News.List)
        {
            l.Children.Add(Inset(Txt(title, 14), 0, 2));
            foreach (var z in points) l.Children.Add(Inset(Txt("•  " + z, 13, P("Muted")), 8, 2));
        }
        Heading(l, T("About", "Über"));
        l.Children.Add(Txt(T($"Version {Core.Version}. A private fan project, not by Sony. You need your own games.", $"Version {Core.Version}. Ein privates Fanprojekt, nicht von Sony. Du brauchst die eigenen Spiele."), 13, P("Muted")));
        l.Children.Add(Inset(Txt(T("Built on GoW-Ascension-Recomp by BilalReloaded and ps3recomp by sp00nznet. All credits are in CREDITS.md.", "Baut auf GoW-Ascension-Recomp von BilalReloaded und ps3recomp von sp00nznet auf. Alle Namen stehen in CREDITS.md."), 12.5, P("Muted")), 0, 4));
    }
}
