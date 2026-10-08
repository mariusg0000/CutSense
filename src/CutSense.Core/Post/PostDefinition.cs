// WHAT: A post processor definition read from its `.campp` text (gcode-postprocessor.md): named
// text sections (Post File, Header, Footer, MOP, ...) and key=value sections (G Codes, M Codes,
// Moves, Canned Cycles, Options, Line Numbering, Post Processor Macros).
// HOW: The file is a list of `[Section]` headings, each followed by its lines. Text sections keep their
// lines verbatim (trailing blank lines dropped); key sections hold `key=value` lines split at the first
// `=`, blank lines and lines starting with `#` ignored. Section and key names are case-insensitive.
// Evaluation of the macros inside the text is the job of GcodePost.
using System.Globalization;

namespace CutSense.Core.Post;

public sealed class PostDefinition
{
    private static readonly HashSet<string> KeySections = new(StringComparer.OrdinalIgnoreCase)
    {
        "G Codes", "M Codes", "Moves", "Canned Cycles", "Options", "Line Numbering", "Post Processor Macros",
    };

    private readonly Dictionary<string, string> _text = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _keys = new(StringComparer.OrdinalIgnoreCase);

    public PostDefinition(string name) => Name = name;

    public string Name { get; set; }

    /// <summary>The text this definition was read from.</summary>
    public string Source { get; private set; } = "";

    public static PostDefinition Parse(string name, string source)
    {
        var post = new PostDefinition(name) { Source = source };
        string? section = null;
        var lines = new List<string>();
        void Close()
        {
            if (section is null) return;
            if (KeySections.Contains(section))
            {
                // A section that appears twice adds to the first; later keys win.
                if (!post._keys.TryGetValue(section, out var keys)) post._keys[section] = keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (key, value) in ReadKeys(lines)) keys[key] = value;
            }
            else
            {
                while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
                post._text[section] = string.Join("\n", lines);
            }
            lines.Clear();
        }
        foreach (var raw in source.Replace("\r\n", "\n").Split('\n'))
        {
            var trimmed = raw.Trim();
            if (trimmed.Length > 2 && trimmed[0] == '[' && trimmed[^1] == ']')
            {
                Close();
                section = trimmed[1..^1].Trim();
            }
            else if (section is not null) lines.Add(raw);
        }
        Close();
        return post;
    }

    private static Dictionary<string, string> ReadKeys(List<string> lines)
    {
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            keys[line[..eq].Trim().TrimStart('$')] = line[(eq + 1)..].TrimEnd();
        }
        return keys;
    }

    /// <summary>Text of a text section; blank when missing.</summary>
    public string Text(string section) => _text.GetValueOrDefault(section, "");

    public string Value(string section, string key, string fallback = "") =>
        _keys.TryGetValue(section, out var keys) && keys.TryGetValue(key, out var v) ? v : fallback;

    public bool Bool(string section, string key, bool fallback) =>
        Value(section, key, "") is { Length: > 0 } v ? v.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;

    public double Double(string section, string key, double fallback) =>
        double.TryParse(Value(section, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>The entries of a key section, in no particular order.</summary>
    public IReadOnlyDictionary<string, string> Entries(string section) =>
        _keys.GetValueOrDefault(section) ?? new Dictionary<string, string>();
}
