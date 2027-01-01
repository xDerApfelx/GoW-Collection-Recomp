// Updates from GitHub: look for a newer release, show its notes, install it over this one.
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Gow;

static class Update
{
    public const string Repo = "xDerApfelx/GoW-Collection-Recomp";
    public static string Api = "https://api.github.com/repos/" + Repo;   // the tests use a server of their own
    public static string Page => $"https://github.com/{Repo}/releases";

    /// <summary>A release on GitHub. Name: 0.5.0, or 0.5.0-preview1 for a preview. Package: the ZIP to install, null if it has none with a checksum.</summary>
    public record Release(Version Version, string Title, string Notes, string Link, (string Url, string Sha256, long Size)? Package, string Name, bool Preview, DateTime Date);

    /// <summary>The last check in words, problems included: a check that fails silently looks like "no update".</summary>
    public static string State = "";
    public static Release? Newer;
    /// <summary>Everything that can be installed, newest first, previews included.</summary>
    public static Release[] All = [];

    /// <summary>RecompLauncher installs the updates of everything it starts. Its rules forbid looking for them here.</summary>
    public static bool Managed => Environment.GetEnvironmentVariable("RECOMPLAUNCHER") == "1";

    public static readonly HttpClient Http = New();
    static HttpClient New() { var h = new HttpClient { Timeout = TimeSpan.FromMinutes(30) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("GoW-Collection-Launcher"); return h; }

    public static async Task Check()
    {
        if (Managed) { State = Core.T("RecompLauncher keeps this up to date.", "RecompLauncher hält das hier aktuell."); return; }
        var at = DateTime.Now.ToString("t");
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var r = await Http.GetAsync(Api + "/releases?per_page=100", limit.Token);
            if (r.StatusCode == System.Net.HttpStatusCode.NotFound) { State = Core.T($"{at}: the project is not online yet.", $"{at}: Das Projekt ist noch nicht online."); return; }
            r.EnsureSuccessStatusCode();
            All = List(await r.Content.ReadAsStringAsync(limit.Token)); Newer = Pick(All, Core.Version);
            State = Newer is { } n ? Core.T($"{at}: version {n.Version} is available.", $"{at}: Version {n.Version} ist verfügbar.") : Core.T($"{at}: you have the latest version.", $"{at}: Du hast die neueste Version.");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            State = Core.T($"{at}: the check failed ({e.Message})", $"{at}: Die Suche hat nicht geklappt ({e.Message})");
        }
    }

    /// <summary>The newest finished release above the installed version, which for a preview is also the finished one of the same number.</summary>
    public static Release? Pick(Release[] all, string installed) => all.Where(r => !r.Preview && (r.Version > Number(installed) || r.Version == Number(installed) && installed.Contains('-'))).MaxBy(r => r.Version);

    /// <summary>The releases in GitHub's answer. Any tag with a version number in it counts.</summary>
    public static Release[] List(string json) => JsonDocument.Parse(json).RootElement.EnumerateArray()
        .Where(r => !r.GetProperty("draft").GetBoolean())
        .Select(r => (R: r, M: Regex.Match(r.GetProperty("tag_name").GetString()!, @"\d+(\.\d+){1,2}(-[\w.]+)?")))
        .Where(x => x.M.Success).Select(x => (x.R, x.M.Value, V: Number(x.M.Value)))
        .Select(x => new Release(x.V, x.R.GetProperty("name").GetString() is { Length: > 0 } n ? n : $"Version {x.V}", x.R.GetProperty("body").GetString() ?? "", x.R.GetProperty("html_url").GetString()!,
            x.R.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString()!.EndsWith(".zip") && a.TryGetProperty("digest", out var d) && d.GetString()?.StartsWith("sha256:") == true)
                .Select(a => ((string, string, long)?)(a.GetProperty("browser_download_url").GetString()!, a.GetProperty("digest").GetString()![7..], a.GetProperty("size").GetInt64())).FirstOrDefault(),
            x.Value, x.R.GetProperty("prerelease").GetBoolean(), x.R.TryGetProperty("published_at", out var p) && p.TryGetDateTime(out var at) ? at : default))
        .OrderByDescending(r => r.Version).ThenBy(r => r.Preview).ThenByDescending(r => r.Date).ToArray();
    public static Version Number(string name) => Three(Version.Parse(name.Split('-')[0]));
    /// <summary>Going back: the release is older than what is installed.</summary>
    public static bool Older(Release r) => r.Version < Number(Core.Version) || r.Version == Number(Core.Version) && r.Preview && !Core.Version.Contains('-');

    /// <summary>False in a Git checkout: an update would overwrite work in progress there.</summary>
    public static bool CanInstall(Release r, string root) => r.Package != null && !Directory.Exists(Path.Combine(root, ".git"));
    static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <summary>Downloads and checks the package, then puts it over the folder of the program. Settings, saves, mods and built games stay.</summary>
    public static async Task Install(Release r, string root, Action<int> progress)
    {
        var (url, sha, size) = r.Package ?? throw new IOException("This release has no package.");
        var tmp = Path.Combine(root, "update");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        try
        {
            var zip = Path.Combine(tmp, "package.zip");
            using (var a = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                a.EnsureSuccessStatusCode();
                await using var from = await a.Content.ReadAsStreamAsync(); await using var to = File.Create(zip);
                var b = new byte[1 << 20]; long done = 0;
                for (int n; (n = await from.ReadAsync(b)) > 0;) { await to.WriteAsync(b.AsMemory(0, n)); done += n; progress((int)(done * 100 / Math.Max(1, size))); }
            }
            await using (var f = File.OpenRead(zip))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(f)).Equals(sha, StringComparison.OrdinalIgnoreCase)) throw new IOException(Core.T("The download is damaged. Nothing was changed.", "Der Download ist beschädigt. Es wurde nichts verändert."));
            Put(zip, root, r.Version < Number(Core.Version));
        }
        finally { Directory.Delete(tmp, true); }
        CleanUp(root);
    }

    /// <summary>Puts a package over the program's folder: all of it, or nothing at all.</summary>
    public static void Put(string zip, string root, bool older)
    {
        var undo = new Stack<Action>();
        try
        {
            var files = Path.Combine(Path.GetDirectoryName(zip)!, "files");
            ZipFile.ExtractToDirectory(zip, files);   // checks by itself that no file ends up outside
            if (Directory.GetFiles(files).Length == 0 && Directory.GetDirectories(files) is [var single]) files = single;
            if (!File.Exists(Path.Combine(files, "launcher", "games.json"))) throw new IOException(Core.T("The package is not complete. Nothing was changed.", "Das Paket ist nicht vollständig. Es wurde nichts verändert."));
            string Name(string f) => Path.GetRelativePath(files, f).Replace('\\', '/');
            var fresh = Directory.GetFiles(files, "*", SearchOption.AllDirectories).Where(f => !Yours(Name(f))).ToArray();
            var inside = Path.GetFullPath(root) + Path.DirectorySeparatorChar; var known = fresh.Select(Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var name in Lines(Path.Combine(root, Contents)).Where(n => !Yours(n) && !known.Contains(n)))   // the other version does not have these
            {
                var gone = Path.GetFullPath(Path.Combine(root, name));
                if (gone.StartsWith(inside, StringComparison.OrdinalIgnoreCase) && File.Exists(gone)) { File.Move(gone, gone + ".old", true); undo.Push(() => File.Move(gone + ".old", gone, true)); }
            }
            foreach (var f in fresh)
            {
                var target = Path.Combine(root, Name(f));
                if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(f))) continue;   // unchanged files keep their date: what was built from them stays valid
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target)) { File.Move(target, target + ".old", true); undo.Push(() => File.Move(target + ".old", target, true)); }   // works for the running program too
                else undo.Push(() => File.Delete(target));
                File.Move(f, target);
                File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            }
            if (older) Original(root);
        }
        catch
        {
            while (undo.TryPop(out var back)) try { back(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // half a version would not start
            throw;
        }
    }
    /// <summary>The list of files in a package, written by make-release.ps1.</summary>
    public const string Contents = "launcher/files.txt";
    static string[] Lines(string file) => File.Exists(file) ? File.ReadAllLines(file).Where(z => z.Trim() != "").ToArray() : [];

    /// <summary>The translated games without our changes (see games/patch_code.py): an older version makes its own.</summary>
    static void Original(string root)
    {
        var games = Path.Combine(root, "games");
        foreach (var f in Directory.Exists(games) ? Directory.GetFiles(games, "ppu_recomp_*.orig", SearchOption.AllDirectories) : [])
            try { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); File.Move(f, Path.ChangeExtension(f, ".cpp"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // the setup then says what does not fit
    }
    /// <summary>What belongs to the player. No version ever touches it.</summary>
    public static bool Yours(string name) => name.Split('/')[0].ToLowerInvariant() is "saves" or "mods" or "screenshots" or "textures" or "work" or "build" || name.ToLowerInvariant() is "launcher/settings.json";

    /// <summary>Removes what an update replaced; the running program only goes with the next start.</summary>
    public static void CleanUp(string root)
    {
        foreach (var o in new[] { root }.Concat(new[] { "launcher", "games", "patches", "cmake", "tests", "licenses", "hooks", "deps/python" }.Select(x => Path.Combine(root, x)).Where(Directory.Exists)))
            foreach (var f in Directory.EnumerateFiles(o, "*.old", o == root ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories))
                try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
