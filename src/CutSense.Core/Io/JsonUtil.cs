// WHAT: Shared JSON helpers of the native files (drawing, style library, tool library): the
// deterministic writer options, key sorting, and "take" readers that leave unknown properties behind.
// HOW: Take removes a known property from the object, so what remains in it afterwards is exactly
// the set of unknown properties, which the owner keeps in an Extra object and writes back.
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CutSense.Core.Io;

internal static class JsonUtil
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Copy with the keys of every object in ordinal order, so output does not depend on insertion order.</summary>
    public static JsonNode? Sorted(JsonNode? n) => n switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, Sorted(p.Value)))),
        JsonArray a => new JsonArray(a.Select(Sorted).ToArray()),
        _ => n?.DeepClone(),
    };

    /// <summary>Known properties on top of a copy of the unknown ones kept in `extra`; known wins on equal keys.</summary>
    public static JsonObject Merge(JsonObject extra, JsonObject known)
    {
        var o = new JsonObject();
        foreach (var (k, v) in extra) o[k] = v?.DeepClone();
        foreach (var (k, v) in known.ToArray())
        {
            known.Remove(k);
            o[k] = v;
        }
        return o;
    }

    public static JsonNode? Take(JsonObject o, string key)
    {
        if (!o.TryGetPropertyValue(key, out var node)) return null;
        o.Remove(key);
        return node;
    }

    public static string Str(JsonObject o, string key, string fallback) => Take(o, key)?.GetValue<string>() ?? fallback;
    public static bool Bool(JsonObject o, string key, bool fallback) => Take(o, key)?.GetValue<bool>() ?? fallback;
    public static double Num(JsonObject o, string key, double fallback) => Take(o, key)?.GetValue<double>() ?? fallback;
    public static int Int(JsonObject o, string key, int fallback) => Take(o, key)?.GetValue<int>() ?? fallback;

    /// <summary>Parses a top-level object and rejects a newer major format version.</summary>
    public static JsonObject ParseFile(string json, int supportedMajor)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new FileFormatException("The file is not a CutSense file.");
        }
        catch (JsonException ex)
        {
            throw new FileFormatException($"The file is not valid JSON: {ex.Message}");
        }
        var version = Str(root, "formatVersion", "");
        var major = int.TryParse(version.Split('.')[0], out var m) ? m : throw new FileFormatException("Missing or invalid format version.");
        if (major > supportedMajor)
            throw new FileFormatException($"The file has format version {version}; this program reads up to {supportedMajor}.x. Please update CutSense.");
        return root;
    }
}
