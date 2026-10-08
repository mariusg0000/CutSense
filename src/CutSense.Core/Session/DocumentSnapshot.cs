// WHAT: Snapshot of a document and the style and tool libraries, and the diff between two snapshots
// (platform-agent-mcp.md, "Change detection and diff"): which objects were added, removed or modified,
// with changed properties only (old and new value).
// HOW: Built from the native JSON forms (DrawingFile, LibraryFiles) so it covers exactly the persisted
// state. Every object is flattened to one entry keyed by its stable reference (`entity:N`, `layer:N`,
// `part:N`, `mop:N`, `group:N`, `machining`, `document`, `tool:Lib/Index`, `style:Lib/Name`, ...); nested
// objects become dotted property names. Derived data (the cached resolved values), the ID counters and
// selection are left out; the order of objects is not compared.
using System.Text.Json.Nodes;
using CutSense.Core.Io;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public sealed record PropertyChange(string Name, JsonNode? Old, JsonNode? New);

/// <summary>`Kind` is "added", "removed" or "modified"; `Properties` is filled for "modified" only.</summary>
public sealed record ObjectChange(string Ref, string Kind, IReadOnlyList<PropertyChange> Properties);

public sealed class DocumentSnapshot
{
    private readonly Dictionary<string, Dictionary<string, JsonNode?>> _objects = new();

    public static DocumentSnapshot Take(Workspace ws) => Take(ws.Drawing, ws.Libraries.Presets, ws.Libraries.Tools);

    public static DocumentSnapshot Take(Drawing d, IEnumerable<PresetLibrary> presets, IEnumerable<ToolLibrary> tools)
    {
        var s = new DocumentSnapshot();
        var root = JsonNode.Parse(DrawingFile.ToJson(d))!.AsObject();
        var layers = (JsonArray)root["layers"]!;
        root["activeLayer"] = d.ActiveLayer.Id;
        for (var i = 0; i < layers.Count; i++)
        {
            var layer = (JsonObject)layers[i]!;
            foreach (var e in (JsonArray)layer["entities"]!)
            {
                var o = (JsonObject)e!;
                o["layer"] = d.Layers[i].Id;
                s.Add($"entity:{o["id"]}", o);
            }
            layer.Remove("entities");
            s.Add($"layer:{layer["id"]}", layer);
        }
        foreach (var g in (JsonArray)root["groups"]!) s.Add($"group:{g!["id"]}", (JsonObject)g!);

        var machining = (JsonObject)root["machining"]!;
        machining["activePart"] = d.Machining.ActivePart?.Id ?? 0;
        foreach (var p in (JsonArray)machining["parts"]!)
        {
            var part = (JsonObject)p!;
            foreach (var m in (JsonArray)part["mops"]!)
            {
                var mop = (JsonObject)m!;
                mop["part"] = part["id"]!.GetValue<int>();
                s.Add($"mop:{mop["id"]}", mop);
            }
            part.Remove("mops");
            s.Add($"part:{part["id"]}", part);
        }
        machining.Remove("parts");
        s.Add("machining", machining);
        root.Remove("layers");
        root.Remove("groups");
        root.Remove("machining");
        s.Add("document", root);

        foreach (var lib in tools)
        {
            var o = JsonNode.Parse(LibraryFiles.ToJson(lib))!.AsObject();
            foreach (var t in (JsonArray)o["tools"]!) s.Add($"tool:{lib.Name}/{t!["index"]}", (JsonObject)t!);
            o.Remove("tools");
            s.Add($"tool_library:{lib.Name}", o);
        }
        foreach (var lib in presets)
        {
            var o = JsonNode.Parse(LibraryFiles.ToJson(lib))!.AsObject();
            foreach (var st in (JsonArray)o["presets"]!) s.Add($"preset:{lib.Name}/{st!["name"]}", (JsonObject)st!);
            o.Remove("presets");
            s.Add($"preset_library:{lib.Name}", o);
        }
        return s;
    }

    /// <summary>Changes that turn this snapshot into `current`.</summary>
    public IReadOnlyList<ObjectChange> Diff(DocumentSnapshot current)
    {
        var changes = new List<ObjectChange>();
        foreach (var (key, _) in _objects.Where(p => !current._objects.ContainsKey(p.Key)))
            changes.Add(new ObjectChange(key, "removed", Array.Empty<PropertyChange>()));
        foreach (var (key, now) in current._objects)
        {
            if (!_objects.TryGetValue(key, out var before))
            {
                changes.Add(new ObjectChange(key, "added", Array.Empty<PropertyChange>()));
                continue;
            }
            var props = new List<PropertyChange>();
            foreach (var name in before.Keys.Union(now.Keys).Order(StringComparer.Ordinal))
            {
                before.TryGetValue(name, out var old);
                now.TryGetValue(name, out var cur);
                if (!JsonNode.DeepEquals(old, cur)) props.Add(new PropertyChange(name, old, cur));
            }
            if (props.Count > 0) changes.Add(new ObjectChange(key, "modified", props));
        }
        return changes;
    }

    private void Add(string key, JsonObject o)
    {
        var flat = new Dictionary<string, JsonNode?>();
        Flatten("", o, flat);
        _objects[key] = flat;
    }

    private static void Flatten(string prefix, JsonObject o, Dictionary<string, JsonNode?> into)
    {
        // An Inherit slot with no explicit value is the same as a missing slot: only its cache would differ.
        if (o["state"]?.GetValue<string>() == nameof(PropState.Inherit) && !o.ContainsKey("value")) return;
        foreach (var (name, value) in o)
        {
            if (name == "cached" || (prefix == "" && name.StartsWith("last", StringComparison.Ordinal) && name.EndsWith("Id", StringComparison.Ordinal))) continue;
            if (value is JsonObject child) Flatten(prefix + name + ".", child, into);
            else into[prefix + name] = value?.DeepClone();
        }
    }
}
