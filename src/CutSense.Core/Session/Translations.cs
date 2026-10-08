// WHAT: UI localisation (ui-workspace.md, Localisation): `T(english)` returns the text of the loaded
// translation, or the English text itself when there is none.
// HOW: The English text is the key. A language is a JSON object {english: translated} in
// `translations/<Language>.json` in the system folder; it is loaded once at start (a restart applies a
// changed Language option). A missing or unreadable file, or an unknown key, falls back to English.
using System.Text.Json;

namespace CutSense.Core.Session;

public static class Translations
{
    public const string FolderName = "translations";

    private static Dictionary<string, string> _texts = new();

    /// <summary>Loads `language`; "" or "English" selects the built-in English. Returns a problem text or null.</summary>
    public static string? Load(string systemFolder, string language)
    {
        _texts = new();
        if (language is "" or "English") return null;
        var path = Path.Combine(systemFolder, FolderName, language + ".json");
        if (!File.Exists(path)) return $"Translation '{language}' not found: {path}";
        try
        {
            _texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new();
            return null;
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return $"Translation '{language}': {e.Message}";
        }
    }

    public static string T(string english) => _texts.TryGetValue(english, out var text) && text != "" ? text : english;
}
