// Self-test without a window: "God of War Collection.exe" --test <result file>
using System.IO;
using System.IO.Compression;
using System.Text;
namespace Gow;

static class SelfTest
{
    /// <summary>Changes the installation in a folder to another package and compares: every file of the package, and nothing else of the program.</summary>
    public static string Change(string zip, string root, out bool good)
    {
        var tmp = Path.Combine(root, "update"); Directory.CreateDirectory(tmp); var copy = Path.Combine(tmp, "package.zip"); File.Copy(zip, copy);
        Directory.CreateDirectory(Path.Combine(root, "saves", "gow1")); File.WriteAllText(Path.Combine(root, "saves", "gow1", "mine"), "mine");
        var listed = File.Exists(Path.Combine(root, Update.Contents));   // up to 0.4.3 a package has no list: what it had more than this one stays, unused
        try { Update.Put(copy, root, Update.Number(System.Text.RegularExpressions.Regex.Match(Path.GetFileName(zip), @"\d+\.\d+\.\d+").Value) < Update.Number(Core.Version)); } finally { Directory.Delete(tmp, true); }
        Update.CleanUp(root);
        using var z = ZipFile.OpenRead(zip); var wrong = new List<string>(); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in z.Entries.Where(e => e.Name != ""))
        {
            var name = e.FullName[(e.FullName.IndexOf('/') + 1)..]; names.Add(name);
            using var s = e.Open(); var b = new MemoryStream(); s.CopyTo(b); var f = Path.Combine(root, name);
            if (!File.Exists(f) || !File.ReadAllBytes(f).AsSpan().SequenceEqual(b.ToArray())) wrong.Add("differs: " + name);
        }
        wrong.AddRange(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Where(f => listed || f.EndsWith(".old")).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).Where(n => !names.Contains(n) && !Update.Yours(n)).Select(n => "left over: " + n));
        good = wrong.Count == 0 && File.ReadAllText(Path.Combine(root, "saves", "gow1", "mine")) == "mine";
        return $"{Path.GetFileName(zip)}: {names.Count} files, {(good ? "ok" : "ERROR")}\r\n{string.Join("\r\n", wrong)}";
    }

    public static string All(out bool good)
    {
        var b = new StringBuilder(); var ok = true;
        void P(string what, bool r, string info = "") { ok &= r; b.AppendLine($"{(r ? "ok    " : "ERROR ")} {what}{(info == "" ? "" : ": " + info)}"); }
        void If(bool there, string what, Func<(bool, string)> check, string missing) { if (there) { var (r, i) = check(); P(what, r, i); } else b.AppendLine($"skip   {what}: {missing}"); }   // a fresh download has no games and tools yet
        void Run(string what, Action f) { try { f(); } catch (Exception e) { P(what, false, e.ToString()); } }
        var tmp = Path.Combine(Path.GetTempPath(), "gowtest" + Environment.ProcessId); Directory.CreateDirectory(tmp);
        var real = Core.SettingsFile; Core.SettingsFile = Path.Combine(tmp, "e.json");
        var s = new Game("_test", "Test", "x.elf", "BCES00791", 1280, 720, "");
        var fsr = Core.FsrFolder != ""; const string noFsr = "AMD files not downloaded";
        try
        {
            Run("Settings", () =>
            {
                Core.LoadSettings();
                P("Defaults are valid", Core.Options.All(o => o.Valid(o.Default)), string.Join(",", Core.Options.Where(o => !o.Valid(o.Default)).Select(o => o.Id)));
                If(fsr, "Presets are valid", () => (Core.Presets().All(v => v.Values.All(w => Core.Options.First(o => o.Id == w.Key).Valid(w.Value))), ""), noFsr);
                Core.Set("aniso", "4"); Core.Set("game", "gos"); Core.LoadSettings();
                P("Saving and loading", Core.W("aniso") == "4" && Core.Selected.Id == "gos");
                File.WriteAllText(Core.SettingsFile, """{"aniso":"99","sharpness":"abc","scaling":"dlss","smoothing":"1","game":"gow9","pad.cross":"zz","vsync":0}"""); Core.LoadSettings();
                P("Broken values are replaced", Core.W("aniso") == "16" && Core.W("sharpness") == "60" && Core.W("scaling") == "fsr" && Core.W("smoothing") == "high" && Core.Selected.Id == "gow1" && Core.Values["pad.cross"] == "a");
                File.WriteAllText(Core.SettingsFile, "{broken"); Core.LoadSettings(); P("Broken file", Core.W("aniso") == "16");
                File.WriteAllText(Core.SettingsFile, """{"aniso":"4","from_a_newer_version":"7","gow1.from_a_newer_version":"8","gow1.aniso":"99"}"""); Core.LoadSettings(); Core.Set("aniso", "8"); Core.LoadSettings();
                P("Settings of a newer version stay in the file", Core.Values.GetValueOrDefault("from_a_newer_version") == "7" && Core.Values.GetValueOrDefault("gow1.from_a_newer_version") == "8" && !Core.Values.ContainsKey("gow1.aniso") && Core.W("aniso") == "8");
                var x = 5; Core.Values["interface"] = "de"; P("German", Core.T($"{x} of {x + 1:00}", $"{x} von {x + 1:00}") == "5 von 06");
                Core.Values["interface"] = "xx"; P("An unknown language is English", Core.T($"{x} of {x + 1:00}", $"{x} von {x + 1:00}") == "5 of 06");
                P("Values change their place in a translation", ((Words)$"{x} of {"{0}"}").In("{1}: {0}") == "{0}: 5");
                foreach (var l in Languages.All.Skip(2)) { Core.Values["interface"] = l.Id; P($"Language {l.Name}", Core.T("Graphics", "Grafik") != "Graphics" && Core.T("No such text", "x") == "No such text"); }
                File.Delete(Core.SettingsFile); Core.Values = []; Core.LoadSettings();
                Core.AssignKey("cross", 1, "J");
                Core.Set("display", "0"); Core.Set("window", "1920x1080"); Core.Set("scaling", "fsr3"); Core.Set("resolution", "100"); Core.Set("resolution2", "200");
                If(fsr, "FSR 4 / 3.1: camera per collection, never above the output size", () => (Core.GameEnvironment(Core.Games[0]).GetValueOrDefault("FSR3_CAM_REG") == "256" && Core.GameEnvironment(Core.Games[2])["PS3_RENDER_SCALE"] == "100" && Core.GameEnvironment(Core.Games[0])["PS3_SCALE_FILTER"] == "fsr", Core.FsrFolder), noFsr);
                Core.Set("resolution2", "100"); If(fsr, "FSR 4 / 3.1: Volume II", () => (Core.GameEnvironment(Core.Games[2]).GetValueOrDefault("FSR3_CAM_REG") == "0", ""), noFsr);
                Core.Set("scaling", "fsr"); P("FSR 1 without FSR 4", !Core.GameEnvironment(Core.Games[0]).ContainsKey("FSR3_SCALE"));
                foreach (var (size, steps, steps2, best, best2) in new[] { ("3840x2160", "100,200,300", "100,200", "300", "200"), ("2560x1440", "100,200", "100", "200", "100"), ("1280x720", "100", "100", "100", "100") })
                {
                    Core.Set("window", size); Core.Set("scaling", "fsr3"); string All(string id, int g) => string.Join(",", Core.Options.First(o => o.Id == id).Choices!(Core.Games[g]).Select(a => a.Value)); var p = Core.Presets();
                    P($"Steps and presets at {size}", All("resolution", 0) == steps && All("resolution2", 2) == steps2 && p[3].Values["resolution"] == best && p[3].Values["resolution2"] == best2 && p.Select(x => string.Join(",", x.Values.Values)).Distinct().Count() == p.Length, string.Join(" | ", p.Select(x => $"{x.Name} {x.Values["resolution"]}/{x.Values["resolution2"]}")));
                }
                Core.Set("window", "2560x1440"); Core.Set("resolution", "400"); P("A step above the monitor falls back with FSR 4 / 3.1", Core.GameEnvironment(Core.Games[0])["PS3_RENDER_SCALE"] == "200");
                Core.Set("scaling", "linear"); P("Without them it stays", Core.GameEnvironment(Core.Games[0])["PS3_RENDER_SCALE"] == "400");
                Core.Set("game", "gow1"); Core.Set("sharpness", "20"); Core.Set("own.gos", "1"); Core.Set("game", "gos"); Core.Set(Core.Place("sharpness"), "80"); Core.Set(Core.Place("size"), "110"); Core.LoadSettings();
                P("Settings of a single game", Core.W("sharpness") == "80" && Core.GameEnvironment(Core.Games[0])["LD_SHARPEN"] == "20" && Core.GameEnvironment(Core.Games[3])["LD_SHARPEN"] == "80" && Core.W("sharpness") == "80" && Core.Values["size"] == "110");
                Core.Set("vibrance", "35"); P("What it does not change stays shared", Core.W("vibrance") == "35"); Core.Set("own.gos", "0"); P("Switched off: shared again", Core.W("sharpness") == "20");
                P("Assigning a key removes it elsewhere", Core.Values["key.cross"] == "Space,J" && Core.Values["key.square"] == "Mouse1");
                Core.AssignKey("cross", 0, null); P("Clearing a key", Core.Values["key.cross"] == "J");
            });
            Run("Environment", () =>
            {
                Core.Values = []; File.Delete(Core.SettingsFile); Core.LoadSettings();
                foreach (var (k, w) in new[] { ("texture_cache", "2048"), ("speakers", "6"), ("movies", "1"), ("monitor", @"\\.\DISPLAY1"), ("card", "X"), ("language", "16") }) Core.Values[k] = w;
                var source = new StringBuilder();
                foreach (var o in new[] { "external/GoW-Ascension-Recomp/ps3kit/libs", "external/GoW-Ascension-Recomp/ps3kit/runtime", "games/common", "external/GoW-Ascension-Recomp/ps3kit/include" }.Select(x => Path.Combine(Core.Root, x)).Where(Directory.Exists))
                    foreach (var f in Directory.EnumerateFiles(o, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".c") || f.EndsWith(".cpp") || f.EndsWith(".h"))) source.Append(File.ReadAllText(f));
                var q = source.ToString();
                foreach (var x in Core.Games)
                {
                    var e = Core.GameEnvironment(x); var missing = e.Keys.Where(k => !q.Contains($"\"{k}\"")).ToList();
                    If(Directory.Exists(Path.Combine(Core.Root, "external/GoW-Ascension-Recomp/ps3kit/libs")), $"{x.Id}: switches known ({e.Count})", () => (missing.Count == 0, string.Join(",", missing)), "runtime not downloaded");
                    P($"{x.Id}: picture size {e["RSX_W"]}x{e["RSX_H"]}", e["RSX_H"] == (x.IsVolume2 ? "1080" : "720") && e["PS3_SKIP_MOVIES"] == "1" && e["PS3_SYS_LANG"] == (x.IsVolume2 ? "16" : "1"));
                    var built = File.Exists(Path.Combine(Path.GetDirectoryName(x.Program)!, "built"));
                    If(built, $"{x.Id}: can be started", () => (Core.Obstacle(x) == "", Core.Obstacle(x)), "not built"); if (!built) P($"{x.Id}: says that it is not set up", Core.Obstacle(x) != "", Core.Obstacle(x));
                    If(built, $"{x.Id}: trophies", () => { var t = Core.Trophies(x); return (t.Count > 20 && t.All(y => y.Name != "" && y.Picture != null), $"{t.Count}, e.g. {t.FirstOrDefault()?.Name}"); }, "not built");
                }
                var hz = (int)Math.Round((double)(Devices.Monitors.FirstOrDefault(m => m.Name == Core.W("monitor")) ?? Devices.Monitors.First(m => m.Primary)).Hz);
                foreach (var (target, vsync, goal) in new[] { ("30", "1", 30), ("0", "1", 60), ("120", "0", 120), ("240", "0", 240), ("240", "1", Math.Min(240, Math.Max(60, hz))) })
                {
                    Core.Values["fps_limit"] = target; Core.Values["vsync"] = vsync; var e = Core.GameEnvironment(Core.Games[0]);
                    P($"Frames per second {target}, VSync {vsync}", e["LD_PERF_OVERLAY_FPS"] == $"{goal}" && e["PS3_FPS_LIMIT"] == (goal < 60 ? $"{goal}" : "0") && e.GetValueOrDefault("PS3_VBLANK_HZ", "60") == $"{Math.Max(60, goal)}", $"{goal}");
                }
                P("Graphics cards", Devices.Cards.Count > 0, string.Join("; ", Devices.Cards)); P("Monitors", Devices.Monitors.Any(m => m.Primary), string.Join("; ", Devices.Monitors));
                P("Key names", Devices.KeyName('W') == "W" && Devices.KeyName(0x7A) == null && Devices.KeyName(0xA0) == "LShift" && Devices.KeyText("Semicolon") != "", Devices.KeyText("Semicolon") + " " + Devices.KeyText("Grave"));
            });
            Run("Backup", () =>
            {
                P("Nothing to back up", Core.BackUp(s) == null);
                var f = Path.Combine(s.SaveFolder, "GOW", "a.dat"); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, "old");
                var z = Core.BackUp(s)!; P("Backup made", File.Exists(z)); P("Unchanged: no second one", Core.BackUp(s) == null);
                File.WriteAllText(f, "newer"); Thread.Sleep(1100); Core.RestoreBackup(s, z);
                P("Restored", File.ReadAllText(f) == "old" && Core.Backups(s).Length == 2);
                string Save(string root, string name, string text) { var o = Path.Combine(tmp, root, "deep", name); Directory.CreateDirectory(o); File.WriteAllText(Path.Combine(o, "PARAM.SFO"), "x"); File.WriteAllText(Path.Combine(o, "DATA"), text); return Path.Combine(tmp, root); }
                string Data(string name) => File.ReadAllText(Path.Combine(s.SaveFolder, name, "DATA"));
                Save("in", "BCES00791_TEST_1", "new"); Save("in", "BCES00791_TEST_2", "new"); P("Saves taken over from a folder", Core.ImportSaves(s, Save("in", "BCES00791_GOW2", "other game")) == 2 && Data("BCES00791_TEST_1") == "new" && Directory.GetDirectories(s.SaveFolder).Length == 3 && File.Exists(f));
                var packed = Path.Combine(tmp, "saves.zip"); Core.ExportSaves(s, packed); File.WriteAllText(Path.Combine(s.SaveFolder, "BCES00791_TEST_1", "DATA"), "later"); P("Export and import", Core.ImportSaves(s, packed) == 2 && Data("BCES00791_TEST_1") == "new");
                var ps3 = Save("ps3", "BCES00791_TEST_1", "encrypted"); File.WriteAllText(Path.Combine(ps3, "deep", "BCES00791_TEST_1", "PARAM.PFD"), "\0\0\0\0PFDB");
                foreach (var (what, from) in new[] { ("An encrypted PS3 save is refused", ps3), ("Saves of another game are refused", Save("foreign", "BCES01277-COO", "x")) }) try { Core.ImportSaves(s, from); P(what, false); } catch (InvalidDataException e) { P(what, Data("BCES00791_TEST_1") == "new" && !Directory.Exists(s.SaveFolder + ".new"), e.Message); }
                var k = Path.Combine(tmp, "k.zip"); File.WriteAllText(k, "not a zip");
                try { Core.RestoreBackup(s, k); P("Broken backup refused", false); } catch (InvalidDataException) { P("Broken backup leaves the save alone", File.ReadAllText(f) == "old"); }
            });
            Run("Mods", () =>
            {
                string Zip(string n, params string[] parts) { var p = Path.Combine(tmp, n + ".zip"); using var z = ZipFile.Open(p, ZipArchiveMode.Create); foreach (var t in parts) { using var w = new StreamWriter(z.CreateEntry(t).Open()); w.Write("x"); } return p; }
                Core.InstallMod(s, Zip("One", "Wrapper/textures/0123.png", "Wrapper/file.bin"));
                P("Mod without its wrapping folder", File.Exists(Path.Combine(s.ModFolder, "One", "textures", "0123.png")) && File.Exists(Path.Combine(s.ModFolder, "One", "file.bin")));
                P("Mod switched on", Core.ActiveMods(s) is ["One"] && Core.GameEnvironment(s)["LD_TEX_PACK"].EndsWith("textures"));
                try { Core.InstallMod(s, Zip("Evil", "../../out.txt")); P("Escaping the folder refused", false); } catch (IOException) { P("Escaping the folder refused", Core.AllMods(s).Length == 1 && !File.Exists(Path.Combine(Core.Root, "out.txt"))); }
            });
            Run("Update", () =>
            {
                var b = new MemoryStream();
                using (var z = new ZipArchive(b, ZipArchiveMode.Create, true))
                    foreach (var (n, t) in new[] { ("launcher/games.json", "new"), ("games/same.txt", "same"), ("launcher/settings.json", "theirs"), ("saves/gow1/a.dat", "theirs") }) { using var w = new StreamWriter(z.CreateEntry("GoW/" + n).Open()); w.Write(t); }
                var zip = b.ToArray(); var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(zip)).ToLower();
                var port = new Random().Next(20000, 60000); var at = $"http://localhost:{port}/";
                string R(string tag, bool pre, string hash) => $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":{{(pre ? "true" : "false")}},"name":"{{tag}}","body":"- note","html_url":"x","assets":[{"name":"a.zip","browser_download_url":"{{at}}a.zip","size":{{zip.Length}},"digest":"sha256:{{hash}}"}]}""";
                var old = "0.2.0";
                P("Newest finished release wins, whatever its tag looks like", Update.Pick(Update.List($"[{R("v0.2.0", false, sha)},{R("launcher-0.10.1", false, sha)},{R("v0.9", false, sha)},{R("v9.0.0", true, sha)}]"), old)?.Version == new Version(0, 10, 1));
                P("No update for the same version", Update.Pick(Update.List($"[{R("v0.2.0", false, sha)}]"), old) == null && Update.Pick([], old) == null);
                var all = Update.List($"[{R("v0.4.3", false, sha)},{R("v0.5.0-preview2", true, sha)},{R("v0.5.0", false, sha)},{R("nightly", true, sha)}]");
                P("List with previews, newest first", string.Join(' ', all.Select(x => x.Name)) == "0.5.0 0.5.0-preview2 0.4.3" && all[1].Preview && !all[0].Preview, string.Join(' ', all.Select(x => x.Name)));
                P("A preview is followed by its finished version", Update.Pick(all, "0.5.0-preview2")?.Name == "0.5.0" && Update.Pick(all, "0.5.0") == null && Update.Older(all[2] with { Version = new(0, 1, 0) }));
                using var web = new System.Net.HttpListener(); web.Prefixes.Add(at); web.Start(); var list = $"[{R("v99.0.0", false, sha)}]";
                _ = Task.Run(async () => { while (web.IsListening) { var c = await web.GetContextAsync(); var a = c.Request.Url!.AbsolutePath.EndsWith("a.zip") ? zip : Encoding.UTF8.GetBytes(list); c.Response.ContentLength64 = a.Length; await c.Response.OutputStream.WriteAsync(a); c.Response.Close(); } });
                var api = Update.Api; Update.Api = at + "repo";
                Task.Run(Update.Check).Wait(); var found = Update.Newer; P("Update found over the network", found?.Version.Major == 99, Update.State);
                var root = Path.Combine(tmp, "install"); void Put(string n, string t) { var f = Path.Combine(root, n); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, t); }
                string Get(string n) => File.ReadAllText(Path.Combine(root, n));
                Put("launcher/games.json", "old"); Put("games/same.txt", "same"); Put("launcher/settings.json", "mine"); Put("saves/gow1/a.dat", "mine"); File.SetLastWriteTimeUtc(Path.Combine(root, "games", "same.txt"), new DateTime(2020, 1, 1));
                P("Updates are installed, but not over a Git checkout", Update.CanInstall(found!, root) && !Update.CanInstall(found!, Core.Root) == Directory.Exists(Path.Combine(Core.Root, ".git")));
                try { Task.Run(() => Update.Install(found! with { Package = (at + "a.zip", new string('0', 64), zip.Length) }, root, _ => { })).GetAwaiter().GetResult(); P("Wrong checksum refused", false); } catch (IOException) { P("Wrong checksum refused, nothing changed", Get("launcher/games.json") == "old" && !Directory.Exists(Path.Combine(root, "update"))); }
                var percent = 0; Task.Run(() => Update.Install(found!, root, n => percent = n)).GetAwaiter().GetResult();
                P("Update installed", Get("launcher/games.json") == "new" && percent == 100); P("Settings and saves kept", Get("launcher/settings.json") == "mine" && Get("saves/gow1/a.dat") == "mine");
                P("Unchanged files keep their date", File.GetLastWriteTimeUtc(Path.Combine(root, "games", "same.txt")).Year == 2020 && Directory.GetFiles(root, "*.old", SearchOption.AllDirectories).Length == 0);
                Put("launcher/files.txt", "games/gone.c\nsaves/gow1/a.dat\n../outside.txt\n"); Put("games/gone.c", "x"); Put("../outside.txt", "x"); Put("launcher/games.json", "old"); Put("games/gow1/src/ppu_recomp_000.cpp", "changed"); Put("games/gow1/src/ppu_recomp_000.orig", "original");
                using (File.Open(Path.Combine(root, "launcher", "games.json"), FileMode.Open, FileAccess.Read, FileShare.Read))   // in use: it can be read, but not replaced
                    try { Task.Run(() => Update.Install(found!, root, _ => { })).GetAwaiter().GetResult(); P("A file in use stops the update", false); } catch (IOException) { P("A stopped update changes nothing", Get("launcher/games.json") == "old" && Get("games/gone.c") == "x"); }
                Task.Run(() => Update.Install(found! with { Version = new(0, 1, 0) }, root, _ => { })).GetAwaiter().GetResult();
                P("Files the other version does not have are removed, nothing else", !File.Exists(Path.Combine(root, "games", "gone.c")) && Get("saves/gow1/a.dat") == "mine" && File.Exists(Path.Combine(tmp, "outside.txt")));
                P("Going back takes our changes out of the translated game", Get("games/gow1/src/ppu_recomp_000.cpp") == "original" && !File.Exists(Path.Combine(root, "games", "gow1", "src", "ppu_recomp_000.orig")));
                web.Stop(); Task.Run(Update.Check).Wait(); P("A failed check says so", Update.State.Contains("failed"), Update.State);
                Environment.SetEnvironmentVariable("RECOMPLAUNCHER", "1"); Update.Newer = null; Task.Run(Update.Check).Wait(); P("No own updates under RecompLauncher", Update.State.StartsWith("RecompLauncher"), Update.State); Environment.SetEnvironmentVariable("RECOMPLAUNCHER", null);
                Update.Api = api; Update.Newer = null; Update.All = []; Update.State = "";
            });
            Run("Report", () =>
            {
                var n = Environment.UserName;
                P("Name removed", !Core.Anonymise($@"C:\Users\{n}\x {n} C:/Users/{n}/y").Contains(n, StringComparison.OrdinalIgnoreCase));
                var both = Path.Combine(tmp, "both.log");
                using (var e = Devices.StartGame(Environment.ProcessPath!, "--echo", tmp, [], both)) e.WaitForExit(20000);
                P("Both outputs reach the log", Core.Read(both) is var x && x.Contains("to stdout") && x.Contains("to stderr"));
                var start = Path.Combine(s.LogFolder, "2099-01-01_00-00-00"); Directory.CreateDirectory(start);
                P("A crash is named in the log", Core.Ending(s, unchecked((int)0xC0000005), 125) == "crashed (access violation)" && File.ReadAllText(Path.Combine(start, "info.log")).Contains("After 2 min 5 s: crashed (access violation), code 0xC0000005"));
                var z = Path.Combine(tmp, "report.zip"); Core.ExportLogs(z);
                using var a = ZipFile.OpenRead(z); P("Report", a.GetEntry("system.txt") != null && a.GetEntry("settings.json") != null, $"{a.Entries.Count} files");
            });
        }
        finally
        {
            Core.SettingsFile = real;
            foreach (var o in new[] { tmp, s.Folder, s.ModFolder }) if (Directory.Exists(o)) Directory.Delete(o, true);
        }
        good = ok; return b.ToString();
    }
}
