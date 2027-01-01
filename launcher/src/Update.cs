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

    /// <summary>A release on GitHub. Package: the ZIP to install, null if it has none with a checksum.</summary>
    public record Release(Version Version, string Title, string Notes, string Link, (string Url, string Sha256, long Size)? Package);

    /// <summary>The last check in words, problems included: a check that fails silently looks like "no update".</summary>
    public static string State = "";
    public static Release? Newer;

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
            using var r = await Http.GetAsync(Api + "/releases?per_page=30", limit.Token);
            if (r.StatusCode == System.Net.HttpStatusCode.NotFound) { State = Core.T($"{at}: the project is not online yet.", $"{at}: Das Projekt ist noch nicht online."); return; }
            r.EnsureSuccessStatusCode();
            Newer = Pick(await r.Content.ReadAsStringAsync(limit.Token), Version.Parse(Core.Version));
            State = Newer is { } n ? Core.T($"{at}: version {n.Version} is available.", $"{at}: Version {n.Version} ist verfügbar.") : Core.T($"{at}: you have the latest version.", $"{at}: Du hast die neueste Version.");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            State = Core.T($"{at}: the check failed ({e.Message})", $"{at}: Die Suche hat nicht geklappt ({e.Message})");
        }
    }

    /// <summary>The newest finished release above the installed version. Any tag with a version number in it counts.</summary>
    public static Release? Pick(string json, Version installed) => JsonDocument.Parse(json).RootElement.EnumerateArray()
        .Where(r => !r.GetProperty("draft").GetBoolean() && !r.GetProperty("prerelease").GetBoolean())
        .Select(r => (R: r, M: Regex.Match(r.GetProperty("tag_name").GetString()!, @"\d+(\.\d+){1,2}")))
        .Where(x => x.M.Success).Select(x => (x.R, V: Three(Version.Parse(x.M.Value)))).Where(x => x.V > installed).OrderByDescending(x => x.V)
        .Select(x => new Release(x.V, x.R.GetProperty("name").GetString() is { Length: > 0 } n ? n : $"Version {x.V}", x.R.GetProperty("body").GetString() ?? "", x.R.GetProperty("html_url").GetString()!,
            x.R.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString()!.EndsWith(".zip") && a.TryGetProperty("digest", out var d) && d.GetString()?.StartsWith("sha256:") == true)
                .Select(a => ((string, string, long)?)(a.GetProperty("browser_download_url").GetString()!, a.GetProperty("digest").GetString()![7..], a.GetProperty("size").GetInt64())).FirstOrDefault()))
        .FirstOrDefault();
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
            var files = Path.Combine(tmp, "files");
            ZipFile.ExtractToDirectory(zip, files);   // checks by itself that no file ends up outside
            if (Directory.GetFiles(files).Length == 0 && Directory.GetDirectories(files) is [var single]) files = single;
            if (!File.Exists(Path.Combine(files, "launcher", "games.json"))) throw new IOException(Core.T("The package is not complete. Nothing was changed.", "Das Paket ist nicht vollständig. Es wurde nichts verändert."));
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(files, f).Replace('\\', '/');
                if (Yours(name)) continue;
                var target = Path.Combine(root, name);
                if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(f))) continue;   // unchanged files keep their date: what was built from them stays valid
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target)) File.Move(target, target + ".old", true);   // works for the running program too
                File.Move(f, target);
                File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            }
        }
        finally { Directory.Delete(tmp, true); }
        CleanUp(root);
    }
    static bool Yours(string name) => name.Split('/')[0].ToLowerInvariant() is "saves" or "mods" or "screenshots" or "work" or "build" || name.ToLowerInvariant() is "launcher/settings.json";

    /// <summary>Removes what an update replaced; the running program only goes with the next start.</summary>
    public static void CleanUp(string root)
    {
        foreach (var o in new[] { root }.Concat(new[] { "launcher", "games", "patches", "cmake", "tests", "licenses", "deps/python" }.Select(x => Path.Combine(root, x)).Where(Directory.Exists)))
            foreach (var f in Directory.EnumerateFiles(o, "*.old", o == root ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories))
                try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
