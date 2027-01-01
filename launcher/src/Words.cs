// The launcher's languages. English and German are in the source, every other one is a file in launcher/languages.
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
namespace Gow;

/// <summary>A text that keeps its values apart: $"Update to {x}" is looked up as "Update to {0}".</summary>
[InterpolatedStringHandler]
struct Words(int literals, int values)
{
    readonly StringBuilder key = new(literals + 4 * values);
    readonly List<string> parts = new(values);
    public readonly void AppendLiteral(string s) => key.Append(s);
    public readonly void AppendFormatted<T>(T value, string? format = null) => AppendFormatted(value, 0, format);
    public readonly void AppendFormatted<T>(T value, int width, string? format = null)
    {
        key.Append('{').Append(parts.Count).Append('}');
        parts.Add(string.Format($"{{0{(width == 0 ? "" : $",{width}")}{(format == null ? "" : ":" + format)}}}", value));
    }
    public readonly string Key => key.ToString();
    public readonly string In(string pattern)
    {
        for (var i = 0; i < parts.Count; i++) pattern = pattern.Replace($"{{{i}}}", "\u0001" + i + "\u0002");   // first the places, then the values: a value may contain braces
        for (var i = 0; i < parts.Count; i++) pattern = pattern.Replace("\u0001" + i + "\u0002", parts[i]);
        return pattern;
    }
    public override readonly string ToString() => In(Key);
    public static implicit operator Words(string s) { var w = new Words(s.Length, 0); w.AppendLiteral(s); return w; }
}

static class Languages
{
    /// <summary>Trophies: the number the PS3 gives this language's trophy list (TROP_02.SFM).</summary>
    public record Entry(string Id, string Name, string Trophies, Dictionary<string, string> Texts);
    public static readonly string Folder = Path.Combine(Core.Root, "launcher", "languages");
    public static readonly Entry[] All = [new("en", "English", "01", []), new("de", "Deutsch", "04", []), .. Files()];
    public static Entry Now => All.FirstOrDefault(l => l.Id == Core.Values.GetValueOrDefault("interface")) ?? All[0];

    static IEnumerable<Entry> Files()
    {
        foreach (var f in Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.json").Order().ToArray() : [])
        {
            Entry? e = null;
            try
            {
                var r = JsonDocument.Parse(File.ReadAllText(f)).RootElement;
                e = new(Path.GetFileNameWithoutExtension(f), r.GetProperty("name").GetString()!, r.GetProperty("trophies").GetString()!, r.GetProperty("texts").Deserialize<Dictionary<string, string>>()!);
            }
            catch (Exception x) when (x is JsonException or IOException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException) { }   // a broken file costs its language, not the launcher
            if (e != null) yield return e;
        }
    }
}
