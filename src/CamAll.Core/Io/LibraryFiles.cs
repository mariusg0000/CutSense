// WHAT: Reads and writes style libraries and tool libraries as JSON files in the system folder
// (cam-styles-libraries.md, "Library storage and sharing") and the JSON form of a PropertySet,
// which MOPs, Parts and Machining reuse inside the drawing file.
// HOW: The library name is the file name without extension; the file holds the content only.
// Output is deterministic like the drawing file; saving keeps numbered backups. Unknown
// properties of libraries and tools are not preserved yet (libraries are written by this program only).
using System.Text.Json.Nodes;
using CamAll.Core.Model;
using static CamAll.Core.Io.JsonUtil;

namespace CamAll.Core.Io;

public static class PropertySetJson
{
    public static JsonObject ToJson(PropertySet set)
    {
        var o = new JsonObject();
        foreach (var (name, slot) in set.Slots)
        {
            var s = new JsonObject { ["state"] = slot.State.ToString() };
            if (slot.Value is not null) s["value"] = Node(slot.Value);
            if (slot.Cached is not null) s["cached"] = Node(slot.Cached);
            o[name] = s;
        }
        return o;
    }

    public static PropertySet FromJson(JsonObject o)
    {
        var set = new PropertySet();
        foreach (var (name, node) in o)
        {
            var s = node as JsonObject ?? throw new FileFormatException($"Invalid property '{name}'.");
            set.Put(name, new PropSlot(Enum.Parse<PropState>(Str(s, "state", nameof(PropState.Default))), Plain(s["value"]), Plain(s["cached"])));
        }
        return set;
    }

    private static JsonNode Node(object v) => v switch
    {
        double d => d,
        bool b => b,
        _ => (string)v,
    };

    private static object? Plain(JsonNode? n) => n switch
    {
        null => null,
        JsonValue v when v.TryGetValue<bool>(out var b) => b,
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonValue v => v.GetValue<double>(),
        _ => throw new FileFormatException("Unsupported property value."),
    };
}

public static class LibraryFiles
{
    public const int MajorVersion = 1;
    public const string StyleExtension = ".camstyles";
    public const string ToolExtension = ".camtools";

    // --------------------------------------------------------------- styles

    public static string ToJson(StyleLibrary lib) => Sorted(new JsonObject
    {
        ["formatVersion"] = $"{MajorVersion}.0",
        ["styles"] = new JsonArray(lib.Styles.Select(s => (JsonNode)new JsonObject
        {
            ["name"] = s.Name,
            ["parent"] = s.ParentName,
            ["properties"] = PropertySetJson.ToJson(s.Properties),
        }).ToArray()),
    })!.ToJsonString(Options) + "\n";

    public static StyleLibrary StylesFromJson(string name, string json)
    {
        var root = ParseFile(json, MajorVersion);
        var lib = new StyleLibrary(name);
        foreach (var node in Take(root, "styles") as JsonArray ?? new JsonArray())
        {
            var o = node as JsonObject ?? throw new FileFormatException("Invalid style.");
            var styleName = Str(o, "name", "");
            var style = styleName == "" ? lib.DefaultStyle : lib.Add(styleName);
            style.ParentName = Str(o, "parent", "");
            style.Properties = PropertySetJson.FromJson(Take(o, "properties") as JsonObject ?? new JsonObject());
        }
        return lib;
    }

    public static void Save(StyleLibrary lib, string folder, int backups = 2) =>
        Write(Path.Combine(folder, lib.Name + StyleExtension), ToJson(lib), backups);

    public static List<StyleLibrary> LoadStyleLibraries(string folder) => LoadAll(folder, StyleExtension, StylesFromJson);

    // ---------------------------------------------------------------- tools

    public static string ToJson(ToolLibrary lib) => Sorted(new JsonObject
    {
        ["formatVersion"] = $"{MajorVersion}.0",
        ["nameFormat"] = lib.NameFormat,
        ["tools"] = new JsonArray(lib.Tools.Select(ToolToJson).ToArray()),
    })!.ToJsonString(Options) + "\n";

    private static JsonNode ToolToJson(Tool t) => new JsonObject
    {
        ["index"] = t.Index, ["name"] = t.Name, ["diameter"] = t.Diameter, ["profile"] = t.Profile.ToString(),
        ["toolChange"] = t.ToolChange, ["comment"] = t.Comment, ["axialDepthOfCut"] = t.AxialDepthOfCut,
        ["radialDepthOfCut"] = t.RadialDepthOfCut, ["coating"] = t.Coating, ["fluteLength"] = t.FluteLength,
        ["flutes"] = t.Flutes, ["helixAngle"] = t.HelixAngle, ["length"] = t.Length, ["material"] = t.Material,
        ["maxRampAngle"] = t.MaxRampAngle, ["notes"] = t.Notes, ["partCode"] = t.PartCode,
        ["shankDiameter"] = t.ShankDiameter, ["toothLoad"] = t.ToothLoad, ["veeAngle"] = t.VeeAngle,
    };

    public static ToolLibrary ToolsFromJson(string name, string json)
    {
        var root = ParseFile(json, MajorVersion);
        var lib = new ToolLibrary(name) { NameFormat = Str(root, "nameFormat", new ToolLibrary("").NameFormat) };
        foreach (var node in Take(root, "tools") as JsonArray ?? new JsonArray())
        {
            var o = node as JsonObject ?? throw new FileFormatException("Invalid tool.");
            lib.Add(new Tool
            {
                Index = Int(o, "index", 0), Name = Str(o, "name", ""), Diameter = Num(o, "diameter", 0),
                Profile = Enum.Parse<ToolProfile>(Str(o, "profile", nameof(ToolProfile.EndMill))),
                ToolChange = Str(o, "toolChange", ""), Comment = Str(o, "comment", ""), AxialDepthOfCut = Num(o, "axialDepthOfCut", 0),
                RadialDepthOfCut = Num(o, "radialDepthOfCut", 0), Coating = Str(o, "coating", ""), FluteLength = Num(o, "fluteLength", 0),
                Flutes = Int(o, "flutes", 0), HelixAngle = Num(o, "helixAngle", 0), Length = Num(o, "length", 0),
                Material = Str(o, "material", ""), MaxRampAngle = Num(o, "maxRampAngle", 0), Notes = Str(o, "notes", ""),
                PartCode = Str(o, "partCode", ""), ShankDiameter = Num(o, "shankDiameter", 0), ToothLoad = Num(o, "toothLoad", 0),
                VeeAngle = Num(o, "veeAngle", 0),
            });
        }
        return lib;
    }

    public static void Save(ToolLibrary lib, string folder, int backups = 2) =>
        Write(Path.Combine(folder, lib.Name + ToolExtension), ToJson(lib), backups);

    public static List<ToolLibrary> LoadToolLibraries(string folder) => LoadAll(folder, ToolExtension, ToolsFromJson);

    // --------------------------------------------------------------- shared

    private static void Write(string path, string json, int backups)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));
        Backups.Rotate(path, backups);
        File.Move(temp, path, overwrite: true);
    }

    private static List<T> LoadAll<T>(string folder, string extension, Func<string, string, T> read) =>
        !Directory.Exists(folder)
            ? new List<T>()
            : Directory.GetFiles(folder, "*" + extension).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => read(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f))).ToList();
}
