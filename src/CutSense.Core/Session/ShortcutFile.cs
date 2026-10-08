// WHAT: The user's shortcut overrides (ui-workspace.md, Keyboard shortcuts): `shortcuts.json` in the
// system folder maps a command id to a key gesture such as "Ctrl+Shift+X"; an empty text removes the
// shortcut of that command.
// HOW: A missing or unreadable file means no overrides. Applying the gestures (parse, uniqueness) is
// done by the command table of the application, which reports the entries it cannot use.
using System.Text.Json;

namespace CutSense.Core.Session;

public static class ShortcutFile
{
    public const string FileName = "shortcuts.json";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Dictionary<string, string> Load(string folder, out string? problem)
    {
        problem = null;
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new(); }
        catch (Exception e) when (e is JsonException or IOException)
        {
            problem = $"{FileName}: {e.Message}";
            return new();
        }
    }

    /// <summary>Writes every command id with its current gesture ("" for none), sorted by id.</summary>
    public static string Save(string folder, IEnumerable<KeyValuePair<string, string>> current)
    {
        var path = Path.Combine(folder, FileName);
        var sorted = new SortedDictionary<string, string>(current.ToDictionary(kv => kv.Key, kv => kv.Value), StringComparer.Ordinal);
        File.WriteAllText(path, JsonSerializer.Serialize(sorted, Options));
        return path;
    }
}
