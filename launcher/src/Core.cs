// The launcher without its window: settings, state of the games, starting, backups, logs, mods, trophies.
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
namespace Gow;

record Game(string Id, string Name, string Elf, string Disc, int Width, int Height, string Trophies)
{
    public bool IsVolume2 => Disc == "BCES01277";
    public string Folder => Path.Combine(Core.SavesFolder, Id);
    public string Program => Path.Combine(Core.Root, "build", Id, Id + ".exe");
    public string Picture => new[] { Path.Combine(Core.Root, "work", "launcher", Id + "_cover.jpg"), Path.Combine(Core.Root, "work", "disc", Disc, "PS3_GAME", "PIC1.PNG") }.FirstOrDefault(File.Exists) ?? "";
    public string SaveFolder => Path.Combine(Folder, "gamedata", "dev_hdd0", "home", "00000001", "savedata");
    public string ShaderFolder => Path.Combine(Folder, "scratch", "rsx_shader_cache_v2");
    public string ModFolder => Path.Combine(Core.Root, "mods", Id);
    public string TextureFolder => Path.Combine(Core.Root, "textures", Id);
    public string LogFolder => Path.Combine(Folder, "logs");
    public string BackupFolder => Path.Combine(Folder, "backups");
}

/// <summary>One setting. Choices: fixed values. Slider: a number from 0 to Max. On/off: the values 0 and 1.</summary>
class Option
{
    public required string Id, Page, Group, Title, Hint, Default;
    public Func<Game, (string Value, string Text, string? Disabled)[]>? Choices;
    public int Max, Step = 5;
    public string Unit = " %";
    public bool Slider => Max > 0;
    public bool OnOff => Choices == null && !Slider;
    public Func<Game, bool> OnlyFor = _ => true;
    /// <summary>What the PS3 did: one of the values, or a text of its own.</summary>
    public string? Original, OriginalText;
    public string OriginalHint(Game s) => (OriginalText ?? (Original == null ? null : OnOff ? Original == "1" ? Core.T("on", "an") : Core.T("off", "aus") : Slider ? Original + Unit : Choices!(s).FirstOrDefault(a => a.Value == Original).Text)) is { } t ? Core.T($"Original: {t}.", $"Original: {t}.") : "";
    public bool Valid(string w)
    {
        if (OnOff) return w is "0" or "1";
        if (Slider) return int.TryParse(w, out var z) && z >= 0 && z <= Max;
        if (Id.StartsWith("resolution")) return w is "100" or "200" or "300" or "400";   // what fits the monitor is decided in Core.Scale
        return Id is "monitor" or "card" || Core.Games.Any(s => Choices!(s).Any(a => a.Value == w && a.Disabled == null));
    }
}

static class Core
{
    public static readonly string Root = Find();
    public static readonly string SavesFolder = Path.Combine(Root, "saves");
    public static readonly string ScreenshotsFolder = Path.Combine(Root, "screenshots");
    public static string SettingsFile = Environment.GetEnvironmentVariable("GOW_SETTINGS") ?? Path.Combine(Root, "launcher", "settings.json");   // the tests use the variable
    /// <summary>As in Launcher.csproj, with the ending of a preview: 0.5.0 or 0.5.0-preview1.</summary>
    public static readonly string Version = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(Core).Assembly)!.InformationalVersion;
    public static Dictionary<string, string> Values = [];
    static readonly JsonElement Data = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "launcher", "games.json"))).RootElement;
    public static readonly Game[] Games = Data.GetProperty("games").EnumerateObject().Select(p =>
    {
        string S(string k) => p.Value.GetProperty(k).GetString()!;
        return new Game(p.Name, S("name"), S("elf"), S("disc"), p.Value.GetProperty("width").GetInt32(), p.Value.GetProperty("height").GetInt32(), S("trophies"));
    }).ToArray();

    public static bool German => Languages.Now.Id == "de";
    /// <summary>The text in the chosen language, in English where the language has no translation of it.</summary>
    public static string T(string en, string de) => German ? de : Languages.Now.Texts.GetValueOrDefault(en, en);
    public static string T(Words en, Words de) => German ? de.ToString() : en.In(Languages.Now.Texts.GetValueOrDefault(en.Key, en.Key));
    public static Game Selected => Games.FirstOrDefault(s => s.Id == Values.GetValueOrDefault("game")) ?? Games[0];

    static string Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "launcher", "games.json"))) return d.FullName;
        throw new FileNotFoundException("launcher\\games.json was not found. The program has to stay in the folder of the collection.");
    }

    // ---- Settings ------------------------------------------------------------------------------------------------
    static (string, string, string?)[] A(params (string, string)[] a) => a.Select(x => (x.Item1, x.Item2, (string?)null)).ToArray();

    /// <summary>Size of the picture on the monitor: full screen = the monitor, otherwise the window.</summary>
    public static (int B, int H) Output()
    {
        if (W("display") == "1") { var m = Devices.Monitors.FirstOrDefault(x => x.Name == W("monitor")) ?? Devices.Monitors.FirstOrDefault(x => x.Primary); if (m != null) return (m.B, m.H); }
        var f = W("window").Split('x');
        return (int.Parse(f[0]), int.Parse(f[1]));
    }
    public static string Level(double r) => r > 1.01 ? T("above the monitor", "über dem Monitor") : r > .99 ? T("Native", "Nativ") : r >= .72 ? "Ultra Quality"
        : r >= .62 ? T("Quality", "Qualität") : r >= .55 ? T("Balanced", "Ausgewogen") : r >= .45 ? "Performance" : "Ultra Performance";
    /// <summary>FSR 4 and 3.1: they enlarge to the size of the monitor, so the game never has to draw more than that.</summary>
    static bool Temporal => W("scaling") is "fsr3" or "fsr31";
    static double Share(Game s, int percent) => s.Height * percent / 100.0 / Output().H;
    /// <summary>The sizes the renderer can draw in (whole multiples only), in percent of the PS3's.</summary>
    static int[] Percents(Game s) => Enumerable.Range(1, s.IsVolume2 ? 3 : 4).Select(i => i * 100).ToArray();
    static (string, string, string?)[] Steps(Game s) => Percents(s).Where(p => !Temporal || p == 100 || Share(s, p) <= 1)
        .Select(p => ($"{p}", $"{Level(Share(s, p))}  ·  {s.Width * p / 100} × {s.Height * p / 100}{(p == 100 ? "  (PS3)" : "")}", (string?)null)).ToArray();
    /// <summary>The size that is really drawn in, in percent of the PS3's. A step from a larger monitor falls back to the best one that fits.</summary>
    public static int Scale(Game s)
    {
        var chosen = int.Parse(W(s.IsVolume2 ? "resolution2" : "resolution"));
        return Steps(s).Select(x => int.Parse(x.Item1)).Where(p => p <= chosen).DefaultIfEmpty(100).Max();
    }
    /// <summary>The step closest to a share of the monitor's height, for the presets.</summary>
    static string Nearest(bool volume2, double share)
    {
        var s = Games.First(x => x.IsVolume2 == volume2);
        return $"{Percents(s).Where(p => p == 100 || Share(s, p) <= 1).MinBy(p => Math.Abs(Share(s, p) - share))}";
    }
    public static string Drawing()
    {
        var s = Selected; var (b, h) = Output(); var p = Scale(s);
        return T($"Draws {s.Width * p / 100} × {s.Height * p / 100}, shows {b} × {h}.", $"Zeichnet in {s.Width * p / 100} × {s.Height * p / 100}, zeigt {b} × {h}.")
            + (Temporal ? T(" A lower step is faster, a higher one sharper.", " Eine niedrige Stufe ist schneller, eine hohe schärfer.") : T(" More than the monitor smooths edges, but costs a lot.", " Mehr als der Monitor glättet Kanten, kostet aber viel Leistung."));
    }
    /// <summary>Folder with AMD's FidelityFX files, empty if they are missing.</summary>
    public static string FsrFolder => new[] { Path.Combine(Root, "fidelityfx"), Path.Combine(Root, "deps", "fidelityfx-2.4.0") }
        .FirstOrDefault(o => File.Exists(Path.Combine(o, "amd_fidelityfx_loader_dx12.dll")) && File.Exists(Path.Combine(o, "amd_fidelityfx_upscaler_dx12.dll"))) ?? "";
    /// <summary>FSR 4 uses machine learning: Radeon RX 6000, 7000 and 9000 by AMD's list. Everywhere else AMD's file picks FSR 3.1 by itself.</summary>
    static bool Fsr4Card => Devices.Card is { Vendor: 0x1002 } k && System.Text.RegularExpressions.Regex.IsMatch(k.Name, @"RX [679]\d{3}");
    /// <summary>Which FSR really ran at the last start, from the game's own log: the driver decides, not the name of the card.</summary>
    public static string FsrUsed()
    {
        try
        {
            var log = Directory.Exists(Selected.LogFolder) ? new DirectoryInfo(Selected.LogFolder).EnumerateFiles("game.log", SearchOption.AllDirectories).MaxBy(f => f.LastWriteTimeUtc) : null;
            if (log == null) return "";
            using var r = new StreamReader(new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            for (var n = 0; n < 2000 && r.ReadLine() is { } l; n++)
                if (Regex.Match(l, @"upscaling on: .* provider ([\d.]+)") is { Success: true } m) return T($" Last start: FSR {m.Groups[1].Value}.", $" Beim letzten Start: FSR {m.Groups[1].Value}.");
        }
        catch (IOException) { }
        return "";
    }
    static (string, string, string?)[] Upscaler()
    {
        var k = Devices.Card;
        var rtx = k?.Name.Contains("RTX") == true;
        return [.. A(("nearest", T("Off (hard pixels)", "Aus (harte Pixel)")), ("linear", T("Bilinear (soft)", "Bilinear (weich)")), ("bicubic", T("Bicubic (sharper)", "Bikubisch (schärfer)")), ("fsr", "AMD FSR 1")),
            ("fsr3", Fsr4Card ? T("AMD FSR 4 (best quality)", "AMD FSR 4 (beste Qualität)") : T("AMD FSR 3.1 (best quality)", "AMD FSR 3.1 (beste Qualität)"), FsrFolder != "" ? null : T("AMD files missing (deps\\fidelityfx-2.4.0)", "AMD-Dateien fehlen (deps\\fidelityfx-2.4.0)")),
            .. Fsr4Card ? [("fsr31", T("AMD FSR 3.1 (lighter on the card)", "AMD FSR 3.1 (schont die Karte)"), FsrFolder != "" ? null : T("AMD files missing", "AMD-Dateien fehlen"))] : Array.Empty<(string, string, string?)>(),
            ("dlss", "NVIDIA DLSS", rtx ? T("in progress, your card fits", "in Arbeit, deine Karte passt") : T("needs a GeForce RTX", "braucht eine GeForce RTX"))];
    }

    public static readonly Dictionary<string, string> EnvironmentNames = new()
    {
        ["display"] = "PS3_FULLSCREEN", ["window"] = "PS3_WINDOW_SIZE", ["vsync"] = "PS3_VSYNC", ["scaling"] = "PS3_SCALE_FILTER", ["aniso"] = "PS3_ANISO",
        ["sharpness"] = "LD_SHARPEN", ["vibrance"] = "LD_VIBRANCE", ["fps"] = "LD_PERF_OVERLAY", ["fps_content"] = "LD_PERF_OVERLAY_SHOW", ["fps_corner"] = "LD_PERF_OVERLAY_POS",
        ["fps_interval"] = "LD_PERF_OVERLAY_MS", ["fps_limit"] = "PS3_FPS_LIMIT", ["shader"] = "LD_PSO_PRECOMPILE", ["priority"] = "PS3_PROCESS_PRIORITY", ["language"] = "PS3_SYS_LANG",
        ["confirm"] = "PS3_ENTER_BUTTON", ["volume"] = "PS3_VOLUME", ["vibration"] = "PS3_PAD_RUMBLE", ["deadzone"] = "PS3_PAD_DEADZONE", ["hold_mash"] = "GOW_HOLD_MASH",
    };

    public static List<Option> Options = [];
    /// <summary>Builds the list again; needed after the language changed.</summary>
    public static void BuildOptions()
    {
        string g;
        Options =
        [
            new() { Id = "display", Page = "Graphics", Group = g = T("Window", "Fenster"), Title = T("Display mode", "Anzeige"), Hint = T("F11 or Alt+Enter also switches in the game.", "F11 oder Alt+Enter wechselt auch im Spiel."), Default = "1",
                Choices = _ => A(("1", T("Full screen (borderless)", "Vollbild (randlos)")), ("0", T("Window", "Fenster"))) },
            new() { Id = "monitor", Page = "Graphics", Group = g, Title = "Monitor", Hint = T("The game opens on this monitor.", "Auf diesem Monitor öffnet sich das Spiel."), Default = "",
                Choices = _ => [("", T("Primary", "Hauptmonitor"), null), .. Devices.Monitors.Select((m, i) => (m.Name, $"Monitor {i + 1}: {m.B} × {m.H}, {m.Hz} Hz", (string?)null))] },
            new() { Id = "window", Page = "Graphics", Group = g, Title = T("Window size", "Fenstergröße"), Hint = T("Only used in window mode.", "Gilt nur für die Anzeige im Fenster."), Default = "1920x1080",
                Choices = _ => A(new[] { "1280x720", "1600x900", "1920x1080", "2560x1440", "3200x1800", "3840x2160" }.Select(x => (x, x.Replace("x", " × "))).ToArray()) },
            new() { Id = "vsync", Page = "Graphics", Group = g, Title = "VSync", Hint = T("On prevents tearing. Off reacts a little faster.", "An verhindert zerrissene Bilder. Aus reagiert etwas schneller."), Default = "1", Original = "1" },

            new() { Id = "scaling", Page = "Graphics", Group = g = T("Upscaling", "Hochskalierung"), Title = "Upscaler", Hint = T("How the smaller picture is enlarged. FSR 4 and 3.1 use several frames and smooth edges as well. FSR 4 needs a Radeon RX 6000 or newer and a current driver; everywhere else FSR 3.1 runs by itself.", "Wie das kleinere Bild auf den Monitor vergrößert wird. FSR 4 und 3.1 nutzen mehrere Bilder und glätten dabei auch die Kanten. FSR 4 braucht eine Radeon RX 6000 oder neuer und einen aktuellen Treiber, sonst läuft von selbst FSR 3.1."), Default = "fsr", OriginalText = T("none, the picture went to the TV as it was", "keins, das Bild ging so an den Fernseher"), Choices = _ => Upscaler() },
            new() { Id = "resolution", Page = "Graphics", Group = g, Title = T("Step (internal resolution)", "Stufe (interne Auflösung)"), OnlyFor = s => !s.IsVolume2, Default = "100", Choices = Steps, Hint = "" },
            new() { Id = "resolution2", Page = "Graphics", Group = g, Title = T("Step (internal resolution)", "Stufe (interne Auflösung)"), OnlyFor = s => s.IsVolume2, Default = "100", Choices = Steps, Hint = "" },
            new() { Id = "sharpness", Page = "Graphics", Group = g, Title = T("Sharpness", "Schärfe"), Hint = T("AMD's sharpening (RCAS).", "AMDs Nachschärfung (RCAS)."), Default = "60", Original = "0", Max = 100 },
            new() { Id = "smoothing", Page = "Graphics", Group = g, Title = T("Anti-aliasing", "Kantenglättung"), Hint = T("SMAA removes jagged edges.", "SMAA entfernt Treppchen an Kanten."), Default = "high", OriginalText = T("none added. God of War 1 and 2 have 2x MSAA of their own, which always stays on", "nichts zusätzlich. God of War 1 und 2 haben eigenes 2x MSAA, das immer an bleibt"),
                Choices = _ => A(("0", T("Off", "Aus")), ("low", "SMAA " + T("low", "niedrig")), ("medium", "SMAA " + T("medium", "mittel")), ("high", "SMAA " + T("high", "hoch")), ("ultra", "SMAA ultra")) },

            new() { Id = "vibrance", Page = "Graphics", Group = g = T("Image", "Bild"), Title = T("Vibrance", "Farbkraft"), Hint = T("More gives stronger colours and contrast.", "Mehr gibt kräftigere Farben und Kontrast."), Default = "0", Original = "0", Max = 100 },
            new() { Id = "brightness", Page = "Graphics", Group = g, Title = T("Brightness", "Helligkeit"), Hint = "", Default = "50", Original = "50", Max = 100 },
            new() { Id = "contrast", Page = "Graphics", Group = g, Title = T("Contrast", "Kontrast"), Hint = "", Default = "50", Original = "50", Max = 100 },
            new() { Id = "gamma", Page = "Graphics", Group = g, Title = "Gamma", Hint = T("Lifts dark areas without washing out bright ones.", "Hellt dunkle Stellen auf, ohne Helles zu überstrahlen."), Default = "50", Original = "50", Max = 100 },
            new() { Id = "fov", Page = "Graphics", Group = g, Title = T("Field of view (FOV)", "Sichtfeld (FOV)"), Hint = T("Shows more of the surroundings, Kratos gets smaller. Also in cutscenes drawn by the game itself.", "Zeigt mehr von der Umgebung, Kratos wird dadurch kleiner. Gilt auch in Zwischenszenen, die das Spiel selbst zeichnet."), Default = "100", OriginalText = "100 %",
                Choices = s => [.. A(("100", "Original"), ("110", "+10 %"), ("120", "+20 %"), ("130", "+30 %"))] },
            new() { Id = "border", Page = "Graphics", Group = g, Title = T("Black border", "Schwarzer Rand"), OnlyFor = s => !s.IsVolume2, Default = "0", Original = "1",
                Hint = T("God of War 1 and 2 had a black border on the PS3. Off fills the whole screen.", "God of War 1 und 2 zeigten auf der PS3 ringsum einen schwarzen Rand. Aus füllt das ganze Bild.") },
            new() { Id = "aniso", Page = "Graphics", Group = g, Title = T("Anisotropic filtering", "Anisotrope Filterung"), Hint = T("Keeps floors and walls sharp in the distance.", "Hält Böden und Wände auch in der Ferne scharf."), Default = "16", OriginalText = T("whatever the game sets itself", "was das Spiel selbst einstellt"),
                Choices = _ => A(("0", T("Original", "Wie im Original")), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x")) },

            new() { Id = "fps", Page = "Graphics", Group = g = T("FPS overlay", "FPS-Anzeige"), Title = T("Show in the game", "Im Spiel anzeigen"), Hint = T("A small overlay in a corner.", "Kleine Anzeige in einer Ecke."), Default = "0", Original = "0" },
            new() { Id = "fps_content", Page = "Graphics", Group = g, Title = T("Content", "Inhalt"), Hint = "", Default = "fps", Choices = _ => A(("fps", T("FPS only", "Nur FPS")), ("basic", T("FPS, frame time, CPU, GPU", "FPS, Bildzeit, CPU, GPU")), ("full", T("Everything (debugging)", "Alles (zur Fehlersuche)"))) },
            new() { Id = "fps_size", Page = "Graphics", Group = g, Title = T("Size", "Größe"), Hint = "", Default = "2", Choices = _ => A(("1", T("Small", "Klein")), ("2", T("Medium", "Mittel")), ("3", T("Large", "Groß")), ("4", T("Very large", "Sehr groß"))) },
            new() { Id = "fps_corner", Page = "Graphics", Group = g, Title = T("Corner", "Ecke"), Hint = "", Default = "tr", Choices = _ => A(("tl", T("Top left", "Oben links")), ("tr", T("Top right", "Oben rechts")), ("bl", T("Bottom left", "Unten links")), ("br", T("Bottom right", "Unten rechts"))) },
            new() { Id = "fps_interval", Page = "Graphics", Group = g, Title = T("Refresh", "Aktualisieren"), Hint = "", Default = "500", Choices = _ => A(("250", T("4 times a second", "4-mal pro Sekunde")), ("500", T("Twice a second", "2-mal pro Sekunde")), ("1000", T("Once a second", "1-mal pro Sekunde"))) },

            new() { Id = "cheat_health", Page = "Cheats", Group = g = T("For all games", "Für alle Spiele"), Title = T("Invincible", "Unverwundbar"), Hint = T("Health refills at once after every hit. Pits stay deadly.", "Das Leben ist nach jedem Treffer sofort wieder voll. Abgründe bleiben tödlich."), Default = "0" },
            new() { Id = "cheat_magic", Page = "Cheats", Group = g, Title = T("Infinite magic", "Unendlich Magie"), Hint = T("Works once Kratos has magic.", "Wirkt, sobald Kratos Magie besitzt."), Default = "0" },
            new() { Id = "cheat_rage", Page = "Cheats", Group = g, Title = T("Rage always full", "Zorn immer voll"), Hint = T("Rage of the Gods and Rage of the Titans, once Kratos has them.", "Zorn der Götter und Zorn der Titanen, sobald Kratos sie besitzt."), OnlyFor = s => !s.IsVolume2, Default = "0" },
            new() { Id = "cheat_orbs", Page = "Cheats", Group = g, Title = T("Many red orbs", "Viele rote Kugeln"), Hint = T("Always at least 30,000, enough for any upgrade. They stay in your save even after you turn the cheat off.", "Immer mindestens 30.000, genug für jede Verbesserung. Sie bleiben im Spielstand, auch wenn du den Cheat wieder ausschaltest."), Default = "0" },
            new() { Id = "fps_limit", Page = "Performance", Group = g = T("Frame rate", "Bildrate"), Title = T("Frames per second", "Bilder pro Sekunde"), Hint = T("More makes motion smoother, the game speed stays the same. With VSync the monitor's rate is the most. 60 is what the PS3 showed and the safest choice. If a spot gets stuck above 60 (climbing, pushing), set 60 for it.", "Mehr macht Bewegungen flüssiger, das Spieltempo bleibt gleich. Mit VSync zählt höchstens, was der Monitor schafft. 60 ist wie auf der PS3 und am sichersten. Klemmt über 60 eine Stelle (Klettern, Schieben), dort kurz auf 60 stellen."), Default = "0", OriginalText = T("60. Both collections already ran at 60 on the PS3", "60. Beide Collections liefen schon auf der PS3 mit 60"),
                Choices = _ => A(("30", "30"), ("0", "60 (Original)"), ("90", "90"), ("120", "120"), ("144", "144"), ("165", "165"), ("240", "240")) },
            new() { Id = "priority", Page = "Performance", Group = g, Title = T("Priority over other programs", "Vorrang vor anderen Programmen"), Hint = T("Recommended: Slightly higher. High can slow down Windows, Discord or a recording.", "Empfohlen: Etwas höher. Hoch kann Windows, Discord oder eine Aufnahme ausbremsen."), Default = "1",
                Choices = _ => A(("0", "Normal"), ("1", T("Slightly higher", "Etwas höher")), ("2", T("High", "Hoch"))) },
            new() { Id = "card", Page = "Performance", Group = g = T("Graphics card", "Grafikkarte"), Title = T("Card", "Karte"), Hint = T("Automatic picks the fastest.", "Automatisch nimmt die stärkste."), Default = "",
                Choices = _ => [("", T("Automatic", "Automatisch"), null), .. Devices.Cards.Select(k => (k.Name, $"{k.Name} ({k.MemoryMB / 1024.0:0.#} GB)", (string?)null))] },
            new() { Id = "texture_cache", Page = "Performance", Group = g, Title = T("Texture memory", "Texturspeicher"), Hint = T("How much video memory textures may use. Recommended: Automatic. Only set a value if the game stutters because the card's memory is full.", "So viel Grafikspeicher dürfen Texturen belegen. Empfohlen: Automatisch. Nur einstellen, wenn das Spiel ruckelt, weil der Speicher der Karte voll ist."), Default = "0",
                Choices = _ => A(("0", T("Automatic", "Automatisch")), ("1024", "1 GB"), ("2048", "2 GB"), ("4096", "4 GB"), ("8192", "8 GB")) },
            new() { Id = "shader", Page = "Performance", Group = "Shader", Title = T("Prepare shaders before the start", "Shader vor dem Start vorbereiten"), Hint = T("Prevents stutter while playing. The start takes a little longer.", "Verhindert Ruckler beim Spielen. Der Start dauert dann etwas länger."), Default = "1" },

            new() { Id = "language", Page = "Game", Group = g = T("Language and sound", "Sprache und Ton"), Title = T("Game language", "Sprache im Spiel"), Hint = T("Text and voices, where the game has them.", "Text und Stimmen, soweit das Spiel sie enthält."), Default = "1",
                Choices = s => [.. A(("1", "English"), ("4", "Deutsch"), ("2", "Français"), ("3", "Español"), ("5", "Italiano"), ("8", "Русский")), .. s.IsVolume2 ? A(("16", "Polski")) : []] },
            new() { Id = "volume", Page = "Game", Group = g, Title = T("Volume", "Lautstärke"), Hint = "", Default = "100", Original = "100", Max = 100 },
            new() { Id = "speakers", Page = "Game", Group = g, Title = T("Speakers", "Lautsprecher"), Hint = T("Automatic follows Windows.", "Automatisch richtet sich nach Windows."), Default = "auto",
                Choices = _ => A(("auto", T("Automatic", "Automatisch")), ("2", "Stereo"), ("6", "5.1 Surround")) },
            new() { Id = "background_audio", Page = "Game", Group = g, Title = T("Sound in the background", "Ton auch im Hintergrund"), Hint = T("Off mutes the game while another window is in front.", "Aus macht das Spiel stumm, solange ein anderes Fenster vorne ist."), Default = "1" },
            new() { Id = "enemy_health", Page = "Game", Group = g = T("Display", "Anzeigen"), Title = T("Enemy health bar", "Lebensbalken der Gegner"), Hint = T("Shows the health of the enemy hit last, top centre.", "Zeigt oben in der Mitte das Leben des zuletzt getroffenen Gegners."), Default = "0", Original = "0" },
            new() { Id = "movies", Page = "Game", Group = g = T("Flow", "Ablauf"), Title = T("Skip films", "Filme überspringen"), Hint = T("Works in all four games.", "Gilt für alle vier Spiele."), Default = "2", Original = "2",
                Choices = _ => A(("0", T("Never", "Nie")), ("2", T("With START", "Mit START")), ("1", T("Always", "Immer"))) },
            new() { Id = "hold_mash", Page = "Game", Group = g, Title = T("Hold instead of mash", "Halten statt hämmern"), Hint = T("When the game wants a button pressed quickly, holding it is enough. For chests, doors and finishing moves.", "Will das Spiel schnelles Drücken, reicht Gedrückthalten. Für Truhen, Türen und Todesstöße."), Default = "0", Original = "0" },
            new() { Id = "confirm", Page = "Game", Group = g, Title = T("Confirm with", "Bestätigen mit"), Hint = T("In the console's own windows, such as saving.", "In den Fenstern der Konsole, zum Beispiel beim Speichern."), Default = "cross", Original = "cross", Choices = _ => A(("cross", T("Cross ✕", "Kreuz ✕")), ("circle", T("Circle ○", "Kreis ○"))) },
            new() { Id = "backup", Page = "Game", Group = T("Saves", "Spielstände"), Title = T("Back up before every start", "Vor jedem Start sichern"), Hint = T("Keeps the last 20 backups. Only when something changed.", "Behält die letzten 20 Sicherungen. Nur wenn sich etwas geändert hat."), Default = "1" },

            new() { Id = "deadzone", Page = "Controls", Group = "Controller", Title = T("Stick dead zone", "Totzone der Sticks"), Hint = T("Raise it when Kratos walks by himself.", "Höher, wenn Kratos von allein läuft."), Default = "10", Max = 50 },
            new() { Id = "vibration", Page = "Controls", Group = "Controller", Title = "Vibration", Hint = "", Default = "1", Original = "1" },

            new() { Id = "texture_dump", Page = "ModTools", Group = "", Title = T("Save the game's textures while playing", "Texturen beim Spielen speichern"), Hint = T("Every texture the game shows is saved once as a PNG. Slows the game down, so turn it off again afterwards.", "Jede Textur, die das Spiel zeigt, wird einmal als PNG gespeichert. Bremst das Spiel, danach also wieder ausschalten."), Default = "0" },

            new() { Id = "interface", Page = "Launcher", Group = g = T("Look", "Aussehen"), Title = T("Launcher language", "Sprache des Launchers"), Hint = T("Translated with AI. Does something sound wrong? Please tell us on the Support page.", "Mit KI übersetzt. Klingt etwas falsch? Sag es uns gern auf der Hilfe-Seite."), Default = "en", Choices = _ => A([.. Languages.All.Select(l => (l.Id, l.Name))]) },
            new() { Id = "size", Page = "Launcher", Group = g, Title = T("Interface size", "Größe der Oberfläche"), Hint = "", Default = "100", Choices = _ => A(new[] { 80, 90, 100, 110, 125, 150, 175, 200 }.Select(x => ($"{x}", $"{x} %")).ToArray()) },
            new() { Id = "effects", Page = "Launcher", Group = g, Title = T("Embers in the background", "Glut im Hintergrund"), Hint = "", Default = "1" },
            new() { Id = "on_start", Page = "Launcher", Group = g = T("Behaviour", "Verhalten"), Title = T("When a game starts", "Wenn ein Spiel startet"), Hint = T("The launcher comes back after the game.", "Nach dem Spiel kommt der Launcher von selbst zurück."), Default = "minimize",
                Choices = _ => A(("minimize", T("Minimise the launcher", "Launcher verkleinern")), ("stay", T("Keep the launcher open", "Launcher offen lassen")), ("close", T("Close the launcher", "Launcher schließen"))) },
            new() { Id = "updates", Page = "Launcher", Group = g, Title = T("Look for updates at the start", "Beim Start nach Updates suchen"), Hint = T("Asks GitHub for the latest version. Nothing about you or your PC is sent.", "Fragt GitHub nach der neuesten Version. Über dich oder deinen PC wird nichts gesendet."), Default = "1" },
        ];
    }

    public static (string Name, string Text, Dictionary<string, string> Values)[] Presets()
    {
        Dictionary<string, string> Fsr(double share, string smoothing, string aniso, string sharpness) => new()
            { ["resolution"] = Nearest(false, share), ["resolution2"] = Nearest(true, share), ["scaling"] = "fsr3", ["smoothing"] = smoothing, ["aniso"] = aniso, ["sharpness"] = sharpness };
        return
        [
            ("Original", T("As on the PS3, only enlarged.", "Wie auf der PS3, nur vergrößert."), new() { ["resolution"] = "100", ["resolution2"] = "100", ["scaling"] = "linear", ["smoothing"] = "0", ["aniso"] = "0", ["sharpness"] = "0", ["vibrance"] = "0" }),
            (T("Fast", "Schnell"), T("The lowest step. For laptops and older cards.", "Die niedrigste Stufe. Für Laptops und ältere Karten."), Fsr(0, "low", "8", "60")),
            (T("Balanced", "Ausgewogen"), T("A middle step, sharp and still light.", "Eine mittlere Stufe, scharf und trotzdem sparsam."), Fsr(.74, "high", "16", "60")),
            (T("Best picture", "Bestes Bild"), T("Draws as large as your monitor, FSR only smooths.", "Zeichnet so groß wie dein Monitor, FSR glättet nur noch."), Fsr(1, "ultra", "16", "40")),
        ];
    }
    /// <summary>Which preset fits this PC (a place in Presets): by video memory and by how many pixels have to be filled.</summary>
    public static int Recommended()
    {
        var gb = (Devices.Card?.MemoryMB ?? 0) / 1024.0; var (b, h) = Output();
        return gb >= (b * h > 5_000_000 ? 11 : 7) ? 3 : gb >= (b * h > 5_000_000 ? 7 : 3.5) ? 2 : 1;
    }

    // ---- Settings of a single game -------------------------------------------------------------------------------
    public static readonly string[] OwnPages = ["Graphics", "Performance", "Game", "Cheats"];
    static Game? starting;   // the game whose settings are asked for, when it is not the one on the screen
    /// <summary>The place a setting is stored in: "gow1.sharpness" while this game has settings of its own, otherwise "sharpness".</summary>
    public static string Place(string id)
    {
        var s = starting ?? Selected;
        return Values.GetValueOrDefault("own." + s.Id) == "1" && Options.Any(o => o.Id == id && OwnPages.Contains(o.Page)) ? $"{s.Id}.{id}" : id;
    }

    // (name for the runtime, keys, controller button, English text, German text)
    public static readonly (string Id, string Keys, string Pad, string En, string De)[] Keys =
    [
        ("ls_up", "W", "", "Move: forward", "Laufen: vor"), ("ls_left", "A", "", "Move: left", "Laufen: links"), ("ls_down", "S", "", "Move: back", "Laufen: zurück"), ("ls_right", "D", "", "Move: right", "Laufen: rechts"),
        ("cross", "Space", "a", "Cross: jump", "Kreuz: springen"), ("square", "J,Mouse1", "x", "Square: light attack", "Quadrat: leichter Angriff"), ("triangle", "K,Mouse2", "y", "Triangle: heavy attack", "Dreieck: schwerer Angriff"),
        ("circle", "L", "b", "Circle: grab", "Kreis: greifen"), ("l1", "LShift", "lb", "L1: block", "L1: blocken"), ("r1", "E", "rb", "R1: use", "R1: benutzen"), ("l2", "Q", "lt", "L2: magic", "L2: Magie"), ("r2", "R", "rt", "R2", "R2"),
        ("l3", "F", "ls", "L3", "L3"), ("r3", "G", "rs", "R3", "R3"),
        ("rs_up", "I", "", "Dodge: forward", "Ausweichen: vor"), ("rs_left", "U", "", "Dodge: left", "Ausweichen: links"), ("rs_down", "M", "", "Dodge: back", "Ausweichen: zurück"), ("rs_right", "O", "", "Dodge: right", "Ausweichen: rechts"),
        ("up", "Up", "up", "D-pad: up", "Steuerkreuz: hoch"), ("down", "Down", "down", "D-pad: down", "Steuerkreuz: runter"), ("left", "Left", "left", "D-pad: left", "Steuerkreuz: links"), ("right", "Right", "right", "D-pad: right", "Steuerkreuz: rechts"),
        ("start", "Enter", "start", "START: pause", "START: Pause"), ("select", "Tab", "back", "SELECT", "SELECT"),
    ];
    public static readonly string[] PadButtons = ["a", "b", "x", "y", "lb", "rb", "lt", "rt", "ls", "rs", "back", "start", "guide", "up", "down", "left", "right", "none"];

    public static string W(string id) => Values.TryGetValue(Place(id), out var w) || Values.TryGetValue(id, out w) ? w : Options.First(o => o.Id == id).Default;
    /// <summary>A setting that is not an option: folders, mods, play time.</summary>
    public static void Set(string id, string value) { Values[id] = value; SaveSettings(); }

    /// <summary>Puts a key on one of an action's two places. If it was assigned elsewhere, it is removed there.</summary>
    public static void AssignKey(string id, int slot, string? key)
    {
        if (key != null) foreach (var t in Keys) Values["key." + t.Id] = string.Join(',', Values["key." + t.Id].Split(',').Where(x => x != key));
        var b = Values["key." + id].Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (slot < b.Count) b.RemoveAt(slot);
        if (key != null) b.Insert(Math.Min(slot, b.Count), key);
        Set("key." + id, string.Join(',', b));
    }

    public static void LoadSettings()
    {
        var old = new Dictionary<string, string>();
        try
        {
            foreach (var p in JsonDocument.Parse(File.ReadAllText(SettingsFile)).RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String) old[p.Name] = p.Value.GetString()!;
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or UnauthorizedAccessException) { }   // no file yet, or a damaged one: defaults
        if (old.GetValueOrDefault("smoothing") == "1") old["smoothing"] = "high";   // from version 0.1
        Values = old.TryGetValue("interface", out var ob) ? new() { ["interface"] = ob } : [];
        BuildOptions();
        foreach (var o in Options) Values[o.Id] = old.TryGetValue(o.Id, out var w) && o.Valid(w) ? w : o.Default;
        Values["game"] = Games.Any(s => s.Id == old.GetValueOrDefault("game")) ? old["game"] : Games[0].Id;
        foreach (var t in Keys)
        {
            Values["key." + t.Id] = old.GetValueOrDefault("key." + t.Id, t.Keys);
            if (t.Pad != "") Values["pad." + t.Id] = old.TryGetValue("pad." + t.Id, out var p) && PadButtons.Contains(p) ? p : t.Pad;
        }
        foreach (var k in new[] { "setup.1", "setup.2" }) Values[k] = old.GetValueOrDefault(k, "");
        foreach (var s in Games)
        {
            Values["mods." + s.Id] = old.GetValueOrDefault("mods." + s.Id, "");
            Values["own." + s.Id] = old.GetValueOrDefault("own." + s.Id) == "1" ? "1" : "0";
            foreach (var o in Options.Where(o => OwnPages.Contains(o.Page))) if (old.TryGetValue($"{s.Id}.{o.Id}", out var own) && o.Valid(own)) Values[$"{s.Id}.{o.Id}"] = own;
            Values["time." + s.Id] = long.TryParse(old.GetValueOrDefault("time." + s.Id), out var z) && z >= 0 ? $"{z}" : "0";
        }
        // What this version does not know comes from a newer one. It stays in the file, for the way back there.
        foreach (var (k, v) in old) if (!Values.ContainsKey(k) && !Options.Any(o => o.Id == k[(k.IndexOf('.') + 1)..])) Values[k] = v;
    }

    public static void SaveSettings()
    {
        var fresh = SettingsFile + ".new";
        File.WriteAllText(fresh, JsonSerializer.Serialize(Values, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.Move(fresh, SettingsFile, true);
    }

    // ---- Games ---------------------------------------------------------------------------------------------------
    /// <summary>Empty if the game can be started, otherwise the reason.</summary>
    public static string Obstacle(Game s) =>
        !File.Exists(s.Program) ? T("Not set up yet", "Noch nicht eingerichtet") :
        !File.Exists(Path.Combine(Root, "work", "elf", s.Elf)) ? T("Program file missing", "Programmdatei fehlt") :
        !Directory.Exists(Path.Combine(Root, "work", "disc", s.Disc, "PS3_GAME")) ? T("Game data missing", "Spieldaten fehlen") : "";

    /// <summary>True if the game was built from older files than the ones here, as after an update.</summary>
    public static bool Outdated(Game s)
    {
        var built = Path.Combine(Root, "build", s.Id, "built");
        return File.Exists(s.Program) && File.Exists(built) && new[] { "games/common", "patches", "cmake" }.Select(x => Path.Combine(Root, x)).Where(Directory.Exists).SelectMany(Directory.GetFiles)
            .Concat(new[] { "games/CMakeLists.txt", "games/patch_code.py", "translate-game.py" }.Select(x => Path.Combine(Root, x))).Any(f => File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(built));
    }

    /// <summary>Runs setup.py, which reports line by line. Null if there is no Python (a release brings its own).</summary>
    public static Process? Setup(Action<string> line, params string[] what)
    {
        var python = new[] { Path.Combine(Root, "deps", "python", "python.exe") }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(d => new[] { "python.exe", "py.exe" }.Select(n => Path.Combine(d.Trim('"'), n)))).FirstOrDefault(f => File.Exists(f) && NewEnough(f));
        static bool NewEnough(string f)   // asks, because Windows has a python.exe that only points to the Store
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(f, "-c \"import sys; sys.exit(0 if sys.version_info >= (3, 12) else 1)\"") { CreateNoWindow = true, UseShellExecute = false })!;
                return p.WaitForExit(10000) && p.ExitCode == 0;
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
        if (python == null) return null;
        var i = new ProcessStartInfo(python) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Root };
        foreach (var a in new[] { "-u", Path.Combine(Root, "setup.py") }) i.ArgumentList.Add(a);
        if (German) i.ArgumentList.Add("--german");
        foreach (var a in what.Length > 0 ? what : new[] { "setup.1", "setup.2" }.Select(k => Values[k]).Where(w => w != "")) i.ArgumentList.Add(a);
        var p = new Process { StartInfo = i, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) line(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) line(e.Data); };
        p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
        return p;
    }

    /// <summary>Which disc a folder or ISO is, or what is wrong with it. Both empty if there is no Python to ask.</summary>
    public static async Task<(string Disc, string Problem, string Note)> Identify(string path)
    {
        var lines = new List<string>();
        using var p = await Task.Run(() => Setup(l => { lock (lines) lines.Add(l); }, "--identify", path));
        if (p == null) return ("", "", "");
        await p.WaitForExitAsync();
        var last = lines.LastOrDefault(l => l.Trim() != "") ?? "";
        return p.ExitCode == 0 ? (last.Trim(), "", string.Join("\n", lines.Where(l => l.Trim() != "").SkipLast(1))) : ("", Regex.Replace(last, @"^\w+: ", ""), "");
    }

    /// <summary>Loads the missing covers of the original games from the public libretro collection: none is part of this project. True if there is a new one.</summary>
    public static async Task<bool> LoadCovers()
    {
        var any = false;
        foreach (var s in Games)
        {
            var file = Path.Combine(Root, "work", "launcher", s.Id + "_cover.jpg");
            try
            {
                var c = Data.GetProperty("games").GetProperty(s.Id).GetProperty("cover"); var sha = c.GetProperty("sha256").GetString()!; var from = file + ".txt";   // which picture it was made of: an update may choose another
                if (File.Exists(file) && (File.Exists(from) ? File.ReadAllText(from) == sha : s.Id != "coo")) continue;   // up to 0.4.3 without that note; only this one has changed since
                var data = await Update.Http.GetByteArrayAsync(c.GetProperty("url").GetString());
                if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).Equals(sha, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                MainWindow.SaveCover(data, c.GetProperty("top").GetInt32(), file + ".new"); File.Move(file + ".new", file, true); File.WriteAllText(from, sha); any = true;
            }
            catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or NotSupportedException) { }   // only a picture; the next start tries again
        }
        return any;
    }

    /// <summary>Frames per second the game aims for. With VSync never more than the monitor shows.</summary>
    public static int Framerate()
    {
        var target = W("fps_limit") == "0" ? 60 : int.Parse(W("fps_limit"));
        var m = Devices.Monitors.FirstOrDefault(x => x.Name == W("monitor")) ?? Devices.Monitors.FirstOrDefault(x => x.Primary);
        return W("vsync") == "1" && m != null && target > 60 ? Math.Min(target, Math.Max(60, (int)Math.Round((double)m.Hz))) : target;
    }

    public static Dictionary<string, string> GameEnvironment(Game s)
    {
        starting = s;
        try { return EnvironmentOf(s); } finally { starting = null; }
    }
    static Dictionary<string, string> EnvironmentOf(Game s)
    {
        var e = Data.GetProperty("environment").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        foreach (var (id, name) in EnvironmentNames) e[name] = W(id);
        if (!Options.First(o => o.Id == "language").Choices!(s).Any(a => a.Value == W("language"))) e["PS3_SYS_LANG"] = "1";   // Polish exists in the second collection only
        var factor = Math.Max(1, (int)Math.Round(Output().H / 1080.0));   // twice as large on 4K, so that it stays readable
        e["PS3_RENDER_SCALE"] = $"{Scale(s)}";
        if (Temporal)
        {
            e["PS3_SCALE_FILTER"] = "fsr";   // menus and movies, or when FSR 4 / 3.1 cannot start
            if (FsrFolder != "" && Share(s, Scale(s)) <= 1)   // a small window can be smaller than the PS3 picture
            {
                e["FSR3_SCALE"] = "1";
                e["FSR3_DIR"] = FsrFolder;
                if (W("scaling") == "fsr31") e["FSR3_VERSION"] = "3";   // never FSR 4
                e["FSR3_CAM_REG"] = s.IsVolume2 ? "0" : "256";   // where the camera is in the vertex programs
            }
        }
        e["GOW_PICTURE"] = $"{W("brightness")},{W("contrast")},{W("gamma")}";
        e["GOW_BORDER"] = W("border");
        e["GOW_FOV"] = W("fov");
        e["AUDIO_MUTE_UNFOCUSED"] = W("background_audio") == "1" ? "0" : "1";
        e["GOW_ENEMY_HEALTH"] = W("enemy_health") != "1" ? "0" : s.IsVolume2 ? "1" : "2";   // 2: next to the long blade of games 1 and 2
        e["GOW_CHEATS"] = string.Concat(new[] { ("h", "cheat_health"), ("m", "cheat_magic"), ("r", "cheat_rage"), ("o", "cheat_orbs") }.Where(c => W(c.Item2) == "1").Select(c => c.Item1));
        e["RSX_W"] = $"{s.Width}"; e["RSX_H"] = $"{s.Height}";
        e["LD_SMAA"] = W("smoothing") == "0" ? "0" : "1";
        if (W("smoothing") != "0") e["LD_SMAA_PRESET"] = W("smoothing");
        e["LD_PERF_OVERLAY_SIZE"] = $"{Math.Min(8, int.Parse(W("fps_size")) * factor)}";
        var fps = Framerate();
        e["PS3_FPS_LIMIT"] = fps < 60 ? $"{fps}" : "0";
        if (fps > 60) e["PS3_VBLANK_HZ"] = $"{fps}";   // the screen's rate; the games compute correctly with it (games/common/framerate.c)
        e["LD_PERF_OVERLAY_FPS"] = $"{fps}";
        if (W("monitor") != "") e["PS3_MONITOR"] = W("monitor");
        if (W("card") != "") e["LD_GPU_NAME"] = W("card");
        if (W("texture_cache") != "0") e["LD_TEX_CACHE_MB"] = W("texture_cache");
        if (W("speakers") != "auto") e["AUDIO_SURROUND"] = W("speakers") == "6" ? "1" : "0";
        e["PS3_SKIP_MOVIES"] = W("movies");
        e["PS3_KEYMAP"] = string.Join(';', Keys.Where(t => W2("key." + t.Id) != "").Select(t => $"{t.Id}={W2("key." + t.Id)}"));
        e["PS3_PADMAP"] = string.Join(';', Keys.Where(t => t.Pad != "").Select(t => $"{t.Id}={W2("pad." + t.Id)}"));
        var mods = ActiveMods(s).Select(m => Path.Combine(s.ModFolder, m)).ToList();
        if (mods.Count > 0) e["PS3_MODS"] = string.Join(';', mods);
        var tex = mods.Select(m => Path.Combine(m, "textures")).Where(Directory.Exists).Take(4).ToList();
        if (tex.Count > 0) e["LD_TEX_PACK"] = string.Join('|', tex);
        if (W("texture_dump") == "1") e["LD_TEX_DUMP"] = s.TextureFolder;
        e["PS3_VFS_ROOT"] = Path.Combine(Root, "work", "disc", s.Disc);
        e["PS3_HDD0_ROOT"] = Path.Combine(s.Folder, "hdd0");
        e["PS3_HDD1_ROOT"] = Path.Combine(s.Folder, "hdd1");
        e["PS3_TITLE"] = s.Name;
        e["PS3_WINDOW_ICON"] = Path.Combine(Root, "launcher", "icon.ico");
        e["PS3_SHOT_DIR"] = ScreenshotsFolder;
        e["LD_CAPTURE_KEY"] = "0";
        e["LD_INGAME_MENU"] = "0";   // the in-game menu is still Ascension's
        foreach (var (k, w) in Extra) e[k] = w;
        return e;
    }
    /// <summary>Extra switches from the command line (--start).</summary>
    public static readonly Dictionary<string, string> Extra = [];
    static string W2(string k) => Values.GetValueOrDefault(k, "");

    public static string Timestamp() => DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");

    public static Process StartGame(Game s)
    {
        foreach (var o in new[] { "hdd0", "hdd1" }) Directory.CreateDirectory(Path.Combine(s.Folder, o));
        Directory.CreateDirectory(ScreenshotsFolder);
        if (W("texture_dump") == "1") Directory.CreateDirectory(s.TextureFolder);
        var done = Path.Combine(Root, "work", "run", s.Id, "scratch", "rsx_shader_cache_v2");   // on the first start take over the shaders of the test runs
        if (!Directory.Exists(s.ShaderFolder) && Directory.Exists(done)) CopyFolder(done, s.ShaderFolder);
        if (W("backup") == "1") BackUp(s);
        var log = Path.Combine(s.LogFolder, Timestamp());
        Directory.CreateDirectory(log);
        foreach (var old in Directory.GetDirectories(s.LogFolder).Order().SkipLast(20)) Directory.Delete(old, true);
        var environment = GameEnvironment(s);
        File.WriteAllText(Path.Combine(log, "info.log"), $"{s.Name}, {s.Disc}, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}\r\n{SystemText()}\r\nBuilt: {File.GetLastWriteTime(s.Program):yyyy-MM-dd HH:mm}{(Outdated(s) ? ", older than the sources" : "")}\r\nMods: {string.Join(", ", ActiveMods(s))}\r\n\r\n{string.Join("\r\n", environment.OrderBy(e => e.Key).Select(e => $"{e.Key}={e.Value}"))}\r\n\r\n");
        return Devices.StartGame(s.Program, Path.Combine(Root, "work", "elf", s.Elf), s.Folder, environment, Path.Combine(log, "game.log"));
    }

    public static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var o in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, o)));
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)), true);
    }

    // ---- Saves ---------------------------------------------------------------------------------------------------
    public static int Saves(Game s) => Directory.Exists(s.SaveFolder) ? Directory.GetDirectories(s.SaveFolder).Length : 0;
    static string Fingerprint(Game s) => string.Join('\n', Directory.GetFiles(s.SaveFolder, "*", SearchOption.AllDirectories).Order().Select(f => { var i = new FileInfo(f); return $"{Path.GetRelativePath(s.SaveFolder, f)}|{i.Length}|{i.LastWriteTimeUtc.Ticks}"; }));
    public static string[] Backups(Game s) => Directory.Exists(s.BackupFolder) ? Directory.GetFiles(s.BackupFolder, "*.zip").OrderDescending().ToArray() : [];

    /// <summary>Makes a backup. Null if there is nothing to back up or nothing has changed.</summary>
    public static string? BackUp(Game s, bool always = false)
    {
        if (Saves(s) == 0) return null;
        Directory.CreateDirectory(s.BackupFolder);
        var flag = Path.Combine(s.BackupFolder, "last_state.txt");
        var now = Fingerprint(s);
        if (!always && File.Exists(flag) && File.ReadAllText(flag) == now && Backups(s).Length > 0) return null;
        var target = Path.Combine(s.BackupFolder, Timestamp() + ".zip");
        if (File.Exists(target)) return target;
        ZipFile.CreateFromDirectory(s.SaveFolder, target + ".new");
        File.Move(target + ".new", target);
        File.WriteAllText(flag, now);
        foreach (var old in Backups(s).Skip(20)) File.Delete(old);
        return target;
    }

    /// <summary>Restores a backup. The current state is backed up first.</summary>
    public static void RestoreBackup(Game s, string zip)
    {
        var fresh = s.SaveFolder + ".new";
        if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
        ZipFile.ExtractToDirectory(zip, fresh);   // unpack first: a broken file leaves the old state untouched
        Replace(s, fresh);
    }
    static void Replace(Game s, string fresh)
    {
        BackUp(s, true);
        if (Directory.Exists(s.SaveFolder)) Directory.Delete(s.SaveFolder, true);
        Directory.Move(fresh, s.SaveFolder);
    }

    public static void ExportSaves(Game s, string zip)
    {
        File.Delete(zip + ".new"); ZipFile.CreateFromDirectory(s.SaveFolder, zip + ".new"); File.Move(zip + ".new", zip, true);
    }
    /// <summary>Takes over saves from a ZIP or a folder (an export, a backup or RPCS3's savedata). Saves of the same name are replaced, others stay. Returns how many.</summary>
    public static int ImportSaves(Game s, string from)
    {
        var fresh = s.SaveFolder + ".new"; var unpacked = s.SaveFolder + ".zip";
        foreach (var o in new[] { fresh, unpacked }) if (Directory.Exists(o)) Directory.Delete(o, true);
        try
        {
            if (File.Exists(from)) { ZipFile.ExtractToDirectory(from, unpacked); from = unpacked; }
            var found = Directory.GetFiles(from, "PARAM.SFO", SearchOption.AllDirectories).Select(f => Path.GetDirectoryName(f)!)
                .Where(o => Path.GetFileName(o) is var n && n.StartsWith(s.Disc) && n.Contains(s.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0) throw new InvalidDataException(T($"There is no save of {s.Name} ({s.Disc}) in it.", $"Darin ist kein Spielstand von {s.Name} ({s.Disc})."));
            if (found.Any(o => Path.Combine(o, "PARAM.PFD") is var p && File.Exists(p) && File.ReadAllBytes(p).AsSpan().IndexOf("PFDB"u8) is >= 0 and < 8))
                throw new InvalidDataException(T("This save comes from a real PS3 and is encrypted. It has to be decrypted first.", "Dieser Spielstand kommt von einer echten PS3 und ist verschlüsselt. Er muss erst entschlüsselt werden."));
            if (Directory.Exists(s.SaveFolder)) CopyFolder(s.SaveFolder, fresh);
            foreach (var o in found)
            {
                var target = Path.Combine(fresh, Path.GetFileName(o));
                if (Directory.Exists(target)) Directory.Delete(target, true);
                CopyFolder(o, target);
            }
            Replace(s, fresh);
            return found.Count;
        }
        finally { foreach (var o in new[] { fresh, unpacked }) if (Directory.Exists(o)) Directory.Delete(o, true); }
    }

    // ---- Logs ----------------------------------------------------------------------------------------------------
    public static string? LatestLog(Game s) => Directory.Exists(s.LogFolder) ? Directory.GetDirectories(s.LogFolder).Order().LastOrDefault() : null;

    /// <summary>Removes the Windows user name from texts that are passed on.</summary>
    /// <summary>How a game ended, in words: also written to its log.</summary>
    public static string Ending(Game s, int code, long seconds)
    {
        var text = code is 0 or -1 ? "ended normally" : unchecked((uint)code) switch
        {
            0xC0000005 => "crashed (access violation)", 0xC0000409 => "crashed (stack or assertion)", 0xC00000FD => "crashed (stack overflow)", 0xC0000017 => "out of memory",
            0xC0000135 => "a DLL is missing", 0xC000001D => "the processor lacks an instruction", 0x887A0005 => "the graphics card was reset", _ => "ended unexpectedly"
        };
        if (LatestLog(s) is { } log) File.AppendAllText(Path.Combine(log, "info.log"), $"After {seconds / 60} min {seconds % 60} s: {text}, code 0x{code:X8}\r\n");
        return text;
    }

    public static string Anonymise(string t) => Regex.Replace(Regex.Replace(t, @"(?i)([\\/]Users[\\/])[^\\/\r\n""';|]+", "$1***"),
        $@"(?i)\b({Regex.Escape(Environment.UserName)}|{Regex.Escape(Environment.MachineName)})\b", "***");

    public static string SystemText() => string.Join("\r\n",
        $"God of War Collection {Version}", $"Windows {Environment.OSVersion.Version}, {Environment.ProcessorCount} Threads, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 30} GB RAM",
        "Processor: " + (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "?") as string)?.Trim(),
        string.Join("\r\n", Devices.Cards.Select(k => $"Graphics card: {k.Name}, {k.MemoryMB} MB, driver {k.Driver}")),
        string.Join("\r\n", Devices.Monitors.Select(m => $"Monitor: {m.B}x{m.H}, {m.Hz} Hz{(m.Primary ? ", primary" : "")}")));

    public static void ExportLogs(string target)
    {
        if (File.Exists(target)) File.Delete(target);
        using var z = ZipFile.Open(target, ZipArchiveMode.Create);
        void Add(string name, string text) { using var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false)); w.Write(Anonymise(text)); }
        Add("system.txt", SystemText());
        Add("settings.json", JsonSerializer.Serialize(Values.Where(v => !v.Key.StartsWith("setup.")).ToDictionary(), new JsonSerializerOptions { WriteIndented = true }));
        foreach (var s in Games)
            if (Directory.Exists(s.LogFolder))
                foreach (var d in Directory.GetDirectories(s.LogFolder).OrderDescending().Take(3))
                    foreach (var f in Directory.GetFiles(d, "*.log")) Add($"{s.Id}/{Path.GetFileName(d)}/{Path.GetFileName(f)}", Short(Read(f)));
        foreach (var f in new[] { Path.Combine(Root, "work", "setup.log"), Path.Combine(SavesFolder, "launcher-error.log") }) if (File.Exists(f)) Add(Path.GetFileName(f), Short(Read(f)));
        static string Short(string x) => x.Length < 6_000_000 ? x : x[..1_000_000] + "\n\n[...]\n\n" + x[^4_000_000..];   // start and end matter most; GitHub takes 25 MB
    }
    public static string Read(string f)
    {
        using var r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
        return r.ReadToEnd();
    }

    // ---- Mods ----------------------------------------------------------------------------------------------------
    // mods/<game>/<name>/ : files as in the game's USRDIR, plus "textures" with replaced textures (<16 hex digits>.png or .dds).
    public static string[] AllMods(Game s) => Directory.Exists(s.ModFolder) ? Directory.GetDirectories(s.ModFolder).Select(x => Path.GetFileName(x)!).Where(x => !x.StartsWith('.')).Order().ToArray() : [];
    public static List<string> ActiveMods(Game s) => W2("mods." + s.Id).Split('|', StringSplitOptions.RemoveEmptyEntries).Intersect(AllMods(s)).ToList();
    public static void SetMods(Game s, IEnumerable<string> m) => Set("mods." + s.Id, string.Join('|', m));

    /// <summary>Unpacks a mod. Returns its name.</summary>
    public static string InstallMod(Game s, string zip)
    {
        var name = Regex.Replace(Path.GetFileNameWithoutExtension(zip), @"[^\w\- .()\[\]]", "_").Trim(' ', '.');
        if (name == "") name = "Mod";
        var target = Path.Combine(s.ModFolder, name);
        if (Directory.Exists(target)) throw new IOException(T($"The mod “{name}” already exists.", $"Die Mod „{name}“ gibt es schon."));
        var tmp = Path.Combine(s.ModFolder, ".new");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        try
        {
            ZipFile.ExtractToDirectory(zip, tmp);   // checks by itself that no file ends up outside
            var root = Directory.GetDirectories(tmp, "USRDIR", SearchOption.AllDirectories).FirstOrDefault() ?? tmp;
            // A single wrapping folder ("MyMod/…") is dropped, unless it is a folder of the game itself.
            while (Directory.GetFiles(root).Length == 0 && Directory.GetDirectories(root) is [var single] && Path.GetFileName(single).ToLowerInvariant() is not "textures"
                   && !Directory.Exists(Path.Combine(Root, "work", "disc", s.Disc, "PS3_GAME", "USRDIR", Path.GetFileName(single)))) root = single;
            if (!Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Any()) throw new IOException(T("The file contains no mod.", "Die Datei enthält keine Mod."));
            Directory.Move(root, target);
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        SetMods(s, ActiveMods(s).Append(name));
        return name;
    }

    // ---- Trophies ------------------------------------------------------------------------------------------------
    public record Trophy(int Id, char Kind, bool Secret, string Name, string Text, byte[]? Picture, DateTime? When);
    public static List<Trophy> Trophies(Game s)
    {
        var trp = Path.Combine(Root, "work", "disc", s.Disc, "PS3_GAME", "TROPDIR", s.Trophies, "TROPHY.TRP");
        if (!File.Exists(trp)) return [];
        var b = File.ReadAllBytes(trp);
        if (b.Length < 64 || BinaryPrimitives.ReadUInt32BigEndian(b) != 0xDCA24D00) return [];
        var parts = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);
        var n = BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(16));
        for (var i = 0; i < n && 64 + (i + 1) * 64 <= b.Length; i++)
        {
            var e = b.AsSpan(64 + i * 64, 64);
            var ab = BinaryPrimitives.ReadInt64BigEndian(e[32..]); var len = BinaryPrimitives.ReadInt64BigEndian(e[40..]);
            if (ab >= 0 && len >= 0 && ab + len <= b.Length) parts[Encoding.ASCII.GetString(e[..32]).TrimEnd('\0')] = ((int)ab, (int)len);
        }
        byte[]? Part(string name) => parts.TryGetValue(name, out var t) ? b.AsSpan(t.Item1, t.Item2).ToArray() : null;
        var sfm = Part(Languages.Now.Id == "en" ? "TROP.SFM" : $"TROP_{Languages.Now.Trophies}.SFM") ?? Part("TROP.SFM");
        if (sfm == null) return [];
        var reached = new Dictionary<int, DateTime>();
        var json = Path.Combine(s.Folder, "gamedata", "trophies", s.Trophies + ".json");
        if (File.Exists(json))
            foreach (Match m in Regex.Matches(Read(json), @"""id""\s*:\s*(\d+)[^}]*?""timestamp""\s*:\s*(\d+)"))
                reached[int.Parse(m.Groups[1].Value)] = DateTimeOffset.FromUnixTimeSeconds(Math.Min(long.Parse(m.Groups[2].Value), 253402300799)).LocalDateTime;
        return XDocument.Parse(Encoding.UTF8.GetString(sfm).TrimEnd('\0')).Descendants("trophy").Select(t =>
        {
            var id = (int)t.Attribute("id")!;
            return new Trophy(id, ((string?)t.Attribute("ttype") ?? "B")[0], (string?)t.Attribute("hidden") == "yes", (string?)t.Element("name") ?? "", (string?)t.Element("detail") ?? "", Part($"TROP{id:000}.PNG"), reached.TryGetValue(id, out var w) ? w : null);
        }).ToList();
    }
}
