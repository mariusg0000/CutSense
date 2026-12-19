// WHAT: The read tools of the agent server (platform-agent-mcp.md, "Read tools with scope, filters and
// detail levels"): get_document, list_entities, get_object and list_library. They never change the document.
// HOW: Objects are rendered from the same JSON forms as the native file (DrawingFile, MachiningJson,
// LibraryFiles), so the agent sees the names it can later write. Detail levels: summary (identity and
// extents), medium (all properties, long arrays replaced by their item count), full (everything; in lists
// an array longer than MaxItems is cut and named under "truncated" with its total; get_object never cuts).
// MOP full detail adds every applicable property resolved, with its origin (Own, Preset, Auto, Schema).
using System.Text.Json.Nodes;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class ReadTools
{
    public const int PageSize = 50;
    public const int MaxPageSize = 200;
    /// <summary>Longest array kept at full detail in a list; also the cut-off for "medium" arrays is MediumItems.</summary>
    public const int MaxItems = 200;
    public const int MediumItems = 8;

    private static readonly string[] KeyProps = { "center", "radius", "diameter", "lowerLeft", "width", "height", "location", "position", "closed", "text" };

    public static void Register(AgentSession session)
    {
        session.Register(Read("get_document", "Overview of the open document: units, layers, groups, parts with their MOPs, active layer and part, selection, open documents.",
            Schema(), GetDocument, "Get document overview"));
        session.Register(Read("list_entities", "Lists entities, paged. scope: document (default), layer:N, group:N, part:N, mop:N or entity:N. " +
            "filters: {type, layer, group, visible, bbox [minX,minY,maxX,maxY], ids}. detail: summary, medium or full (long geometry is truncated; get_object returns it whole).",
            Schema(("scope", "string"), ("filters", "object"), ("detail", "string"), ("page", "integer"), ("page_size", "integer")), ListEntities, "List entities"));
        session.Register(Read("get_object", "One object by reference (entity:N, group:N, layer:N, part:N, mop:N, machining, document, tool_library:Name, tool:Lib/Index, preset_library:Name, preset:Lib/Name) at detail summary, medium or full.",
            Schema(("ref", "string"), ("detail", "string")), GetObject, "Get object"));
        session.Register(Read("list_library", "Tool and preset libraries. kind: tool or preset. Without library: the libraries with item counts; with library: its items at detail summary or full.",
            Schema(("kind", "string"), ("library", "string"), ("detail", "string")), ListLibrary, "List library"));
    }

    // WHAT: A read-only tool (readOnlyHint true, destructiveHint false, idempotentHint true); `title` is its MCP title.
    public static AgentTool Read(string name, string description, JsonObject schema, Func<Workspace, JsonObject, JsonObject> run, string title = "") =>
        new(name, description, schema, (ctx, args) => Task.FromResult(run(ctx.Workspace, args)), title, true, false, true);

    public static JsonObject Schema(params (string Name, string Type)[] props)
    {
        var p = new JsonObject();
        foreach (var (n, t) in props) p[n] = new JsonObject { ["type"] = t };
        return new JsonObject { ["type"] = "object", ["properties"] = p };
    }

    // ------------------------------------------------------------------ get_document

    private static JsonObject GetDocument(Workspace ws, JsonObject args)
    {
        var d = ws.Drawing;
        var layers = new JsonArray(d.Layers.Select(l => (JsonNode)new JsonObject
        {
            ["ref"] = $"layer:{l.Id}", ["name"] = l.Name, ["visible"] = l.Visible, ["locked"] = l.Locked, ["entities"] = l.EntityCount,
        }).ToArray());
        var groups = new JsonArray(d.Groups.Where(g => d.GroupMembers(g).Any()).Select(g => (JsonNode)new JsonObject
        {
            ["ref"] = $"group:{g.Id}", ["name"] = g.Name, ["entities"] = d.GroupMembers(g).Count(),
        }).ToArray());
        var parts = new JsonArray(d.Machining.Parts.Select(p => (JsonNode)new JsonObject
        {
            ["ref"] = $"part:{p.Id}", ["name"] = p.Name, ["enabled"] = p.Enabled,
            ["mops"] = new JsonArray(p.Mops.Select(MopLine).ToArray()),
        }).ToArray());
        return new JsonObject
        {
            ["name"] = d.Name,
            ["units"] = d.Units.ToString(),
            ["entity_count"] = d.AllEntities.Count(),
            ["layers"] = layers,
            ["groups"] = groups,
            ["machining"] = new JsonObject
            {
                ["ref"] = "machining", ["post_processor"] = d.Machining.PostProcessor, ["parts"] = parts,
                ["active_part"] = d.Machining.ActivePart is { } ap ? $"part:{ap.Id}" : null,
            },
            ["active_layer"] = $"layer:{d.ActiveLayer.Id}",
            ["selection"] = new JsonArray(ws.Selection.Select(e => (JsonNode)$"entity:{e.Id}").ToArray()),
            ["documents"] = new JsonArray(new JsonObject { ["name"] = d.Name, ["active"] = true }),
        };
    }

    private static JsonNode MopLine(Mop m) => new JsonObject { ["ref"] = $"mop:{m.Id}", ["type"] = m.Type.ToString(), ["name"] = m.Name, ["enabled"] = m.Enabled };

    // ---------------------------------------------------------------- list_entities

    private static JsonObject ListEntities(Workspace ws, JsonObject args)
    {
        var detail = Detail(args);
        var entities = Scope(ws, args["scope"]?.GetValue<string>() ?? "document");
        if (args["filters"] is JsonObject filters) entities = Filter(ws, entities, filters);
        var all = entities.ToList();
        var size = Math.Clamp(args["page_size"]?.GetValue<int>() ?? PageSize, 1, MaxPageSize);
        var pages = Math.Max(1, (all.Count + size - 1) / size);
        var page = Math.Clamp(args["page"]?.GetValue<int>() ?? 1, 1, pages);
        var items = new JsonArray(all.Skip((page - 1) * size).Take(size).Select(e => (JsonNode)EntityJson(ws, e, detail, true)).ToArray());
        return new JsonObject { ["total"] = all.Count, ["page"] = page, ["page_size"] = size, ["page_count"] = pages, ["entities"] = items };
    }

    private static IEnumerable<Entity> Scope(Workspace ws, string scope)
    {
        var d = ws.Drawing;
        var (kind, id) = Split(scope);
        switch (kind)
        {
            case "document": return d.AllEntities;
            case "layer": return d.Layers.FirstOrDefault(l => l.Id == id)?.Entities ?? throw Missing(scope);
            case "group": return d.FindGroup(id) is { } g ? d.GroupMembers(g) : throw Missing(scope);
            case "entity": return d.FindEntity(id) is { } e ? new[] { e } : throw Missing(scope);
            case "mop": return Sources(d, FindMop(d, id) ?? throw Missing(scope));
            case "part":
                var part = d.Machining.Parts.FirstOrDefault(p => p.Id == id) ?? throw Missing(scope);
                var ids = part.Mops.SelectMany(m => m.SourceIds(d)).ToHashSet();
                return d.AllEntities.Where(e => ids.Contains(e.Id));
            default: throw new ArgumentException($"Unknown scope '{scope}'.");
        }
    }

    private static IEnumerable<Entity> Sources(Drawing d, Mop mop) =>
        mop.SourceIds(d).Select(d.FindEntity).OfType<Entity>();

    private static IEnumerable<Entity> Filter(Workspace ws, IEnumerable<Entity> entities, JsonObject f)
    {
        if (f["type"] is { } t)
        {
            var types = (t is JsonArray a ? a.Select(x => x!.GetValue<string>()) : new[] { t.GetValue<string>() }).ToHashSet(StringComparer.OrdinalIgnoreCase);
            entities = entities.Where(e => types.Contains(e.TypeName));
        }
        if (f["layer"] is { } layer)
        {
            var id = RefId(layer, "layer");
            entities = entities.Where(e => LayerOf(ws, e).Id == id);
        }
        if (f["group"] is { } group)
        {
            var id = RefId(group, "group");
            entities = entities.Where(e => e.GroupId == id);
        }
        if (f["visible"] is { } v)
        {
            var visible = v.GetValue<bool>();
            entities = entities.Where(e => e.Visible == visible);
        }
        if (f["ids"] is JsonArray ids)
        {
            var set = ids.Select(x => RefId(x!, "entity")).ToHashSet();
            entities = entities.Where(e => set.Contains(e.Id));
        }
        if (f["bbox"] is JsonArray b && b.Count == 4)
        {
            var (x1, y1, x2, y2) = (b[0]!.GetValue<double>(), b[1]!.GetValue<double>(), b[2]!.GetValue<double>(), b[3]!.GetValue<double>());
            entities = entities.Where(e =>
            {
                var box = e.Extents();
                return !box.IsEmpty && box.Max.X >= x1 && box.Min.X <= x2 && box.Max.Y >= y1 && box.Min.Y <= y2;
            });
        }
        return entities;
    }

    /// <summary>An ID given as a number or as a reference string such as "layer:2".</summary>
    internal static int RefId(JsonNode n, string kind) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? (Split(s) is var (k, id) && k == kind ? id : throw new ArgumentException($"Expected a {kind} reference, got '{s}'.")) : n.GetValue<int>();

    // ------------------------------------------------------------------ get_object

    private static JsonObject GetObject(Workspace ws, JsonObject args)
    {
        var reference = args["ref"]?.GetValue<string>() ?? throw new ArgumentException("ref is required.");
        var detail = Detail(args);
        var d = ws.Drawing;
        var (kind, id, name) = SplitName(reference);
        switch (kind)
        {
            case "entity": return EntityJson(ws, d.FindEntity(id) ?? throw Missing(reference), detail, false);
            case "mop":
                var mop = FindMop(d, id) ?? throw Missing(reference);
                return MopJson(ws, d.Machining.PartOf(mop)!, mop, detail);
        }
        var root = JsonNode.Parse(DrawingFile.ToJson(d))!.AsObject();
        switch (kind)
        {
            case "layer":
                var layer = d.Layers.FirstOrDefault(l => l.Id == id) ?? throw Missing(reference);
                var lj = (JsonObject)((JsonArray)root["layers"]!).First(l => l!["id"]!.GetValue<int>() == id)!;
                lj.Remove("entities");
                lj["entities"] = layer.EntityCount;
                return Shape(reference, lj, detail, "name", "visible", "locked", "entities");
            case "group":
                var g = d.FindGroup(id) is { } found && d.GroupMembers(found).Any() ? found : throw Missing(reference);
                var gj = new JsonObject { ["id"] = g.Id, ["name"] = g.Name };
                gj["members"] = new JsonArray(d.GroupMembers(g).Select(e => (JsonNode)$"entity:{e.Id}").ToArray());
                return Shape(reference, gj, detail, "name");
            case "part":
                var part = d.Machining.Parts.FirstOrDefault(p => p.Id == id) ?? throw Missing(reference);
                var pj = (JsonObject)((JsonObject)root["machining"]!)["parts"]!.AsArray().First(p => p!["id"]!.GetValue<int>() == id)!;
                pj["mops"] = new JsonArray(part.Mops.Select(MopLine).ToArray());
                return Shape(reference, pj, detail, "name", "enabled", "mops");
            case "machining":
                var mj = (JsonObject)root["machining"]!;
                mj["parts"] = new JsonArray(d.Machining.Parts.Select(p => (JsonNode)new JsonObject { ["ref"] = $"part:{p.Id}", ["name"] = p.Name }).ToArray());
                return Shape(reference, mj, detail, "parts", "outFile", "postProcessor");
            case "document":
                foreach (var key in new[] { "layers", "groups", "machining" }) root.Remove(key);
                return Shape(reference, root, detail, "name", "units");
            case "tool_library":
                var tl = ws.Libraries.Tools.FirstOrDefault(l => l.Name == name) ?? throw Missing(reference);
                var tj = JsonNode.Parse(LibraryFiles.ToJson(tl))!.AsObject();
                tj["tools"] = new JsonArray(tl.Tools.Select(t => (JsonNode)$"tool:{tl.Name}/{t.Index}").ToArray());
                return Shape(reference, tj, detail, "tools");
            case "preset_library":
                var sl = ws.Libraries.Presets.FirstOrDefault(l => l.Name == name) ?? throw Missing(reference);
                var sj = JsonNode.Parse(LibraryFiles.ToJson(sl))!.AsObject();
                sj["presets"] = new JsonArray(sl.Presets.Select(s => (JsonNode)$"preset:{sl.Name}/{s.Name}").ToArray());
                return Shape(reference, sj, detail, "presets");
            case "tool":
                var (tlib, tool) = FindItem(ws.Libraries.Tools, reference, name, l => l.Name, (l, n) => l.Tools.FirstOrDefault(t => t.Index.ToString() == n));
                return Shape(reference, ItemJson(LibraryFiles.ToJson(tlib), "tools", "index", tool.Index.ToString()), detail, "index", "name", "diameter", "profile");
            case "preset":
                var (slib, preset) = FindItem(ws.Libraries.Presets, reference, name, l => l.Name, (l, n) => l.Presets.FirstOrDefault(s => s.Name == n));
                return Shape(reference, ItemJson(LibraryFiles.ToJson(slib), "presets", "name", preset.Name), detail, "name");
            default: throw new ArgumentException($"Unknown reference '{reference}'.");
        }
    }

    private static (TLib, TItem) FindItem<TLib, TItem>(IEnumerable<TLib> libs, string reference, string name,
        Func<TLib, string> libName, Func<TLib, string, TItem?> item) where TItem : class
    {
        var slash = name.LastIndexOf('/');
        if (slash < 0) throw Missing(reference);
        var lib = libs.FirstOrDefault(l => libName(l) == name[..slash]);
        var found = lib is null ? null : item(lib, name[(slash + 1)..]);
        return found is null ? throw Missing(reference) : (lib!, found);
    }

    private static JsonObject ItemJson(string libraryJson, string array, string key, string value) =>
        (JsonObject)((JsonArray)JsonNode.Parse(libraryJson)![array]!).First(i => i![key]!.ToString() == value)!;

    /// <summary>summary keeps `id`/`ref` and the named keys; medium and full are the whole object.</summary>
    private static JsonObject Shape(string reference, JsonObject full, string detail, params string[] summaryKeys)
    {
        if (detail != "summary") { full["ref"] = reference; return full; }
        var o = new JsonObject { ["ref"] = reference };
        foreach (var k in summaryKeys)
            if (full[k] is { } v) o[k] = v.DeepClone();
        return o;
    }

    // ------------------------------------------------------------------- entities

    private static Layer LayerOf(Workspace ws, Entity e) => ws.Drawing.Layers.First(l => l.Entities.Contains(e));

    private static JsonObject EntityJson(Workspace ws, Entity e, string detail, bool cut)
    {
        var full = (JsonObject)DrawingFile.EntityToJson(e);
        full["layer"] = LayerOf(ws, e).Id;
        full["ref"] = $"entity:{e.Id}";
        var box = e.Extents();
        if (!box.IsEmpty)
        {
            full["bbox"] = new JsonArray(box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z);
            full["size"] = new JsonArray(box.Width, box.Height, box.Depth);
        }
        if (detail == "summary")
        {
            var o = new JsonObject();
            foreach (var k in new[] { "ref", "type", "layer", "group", "visible", "bbox", "size" }.Concat(KeyProps))
                if (full[k] is { } v) o[k] = v.DeepClone();
            return o;
        }
        var truncated = new JsonObject();
        foreach (var (name, value) in full.ToList())
        {
            if (value is not JsonArray a) continue;
            if (detail == "medium" && a.Count > MediumItems)
            {
                full.Remove(name);
                full[name + "Count"] = a.Count;
            }
            else if (detail == "full" && cut && a.Count > MaxItems)
            {
                truncated[name] = a.Count;
                full[name] = new JsonArray(a.Take(MaxItems).Select(x => x?.DeepClone()).ToArray());
            }
        }
        if (truncated.Count > 0) full["truncated"] = truncated;
        return full;
    }

    private static JsonObject MopJson(Workspace ws, Part part, Mop mop, string detail)
    {
        var o = new JsonObject
        {
            ["ref"] = $"mop:{mop.Id}", ["type"] = mop.Type.ToString(), ["name"] = mop.Name, ["enabled"] = mop.Enabled, ["part"] = $"part:{part.Id}",
        };
        if (detail == "summary") return o;
        var d = ws.Drawing;
        var ctx = ws.ContextFor(part, mop);
        o["preset"] = mop.Preset;
        o["sources"] = new JsonArray(mop.PrimitiveIds.Select(i => (JsonNode)$"entity:{i}").ToArray());
        if (mop.GroupIds.Count > 0) o["source_groups"] = new JsonArray(mop.GroupIds.Select(i => (JsonNode)$"group:{i}").ToArray());
        var library = ctx.ToolLibraryName(d.Units);
        o["tool"] = $"tool:{library}/{ctx.ToolNumber}";
        o["has_toolpath"] = ws.Toolpaths.ContainsKey(mop);
        if (detail == "medium") return o;

        o["tag"] = mop.Tag;
        if (mop.StartPoint is { } sp) o["start_point"] = new JsonArray(sp.X, sp.Y, sp.Z);
        if (mop.TabPoints.Count > 0) o["tab_points"] = new JsonArray(mop.TabPoints.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z)).ToArray());
        var missing = mop.MissingSources(d);
        if (missing.Count > 0) o["missing_sources"] = new JsonArray(missing.Select(i => (JsonNode)i).ToArray());
        var resolved = new JsonObject();
        foreach (var def in MopSchema.All.Where(p => MopSchema.Applies(mop.Type, p.Name)))
        {
            var (value, source) = ctx.ResolveWithSource(def.Name);
            resolved[def.Name] = new JsonObject { ["value"] = Value(value), ["origin"] = Origin(source) };
        }
        o["properties"] = resolved;
        return o;
    }

    /// <summary>"Own" / "Auto" / "Schema" stay; a preset source such as "Preset:Name" becomes "preset Name".</summary>
    private static string Origin(string source) => source.StartsWith("Preset:", StringComparison.Ordinal) ? "preset " + source[7..] : source;

    private static JsonNode? Value(object v) => v switch
    {
        double x => x,
        bool b => b,
        string s => s,
        _ => v.ToString(),
    };

    // ----------------------------------------------------------------- list_library

    private static JsonObject ListLibrary(Workspace ws, JsonObject args)
    {
        var kind = args["kind"]?.GetValue<string>() ?? throw new ArgumentException("kind is required (tool or preset).");
        var detail = Detail(args);
        var library = args["library"]?.GetValue<string>();
        var tools = kind switch { "tool" => true, "preset" => false, _ => throw new ArgumentException("kind must be tool or preset.") };
        if (library is null)
        {
            var libs = tools
                ? ws.Libraries.Tools.Select(l => (JsonNode)new JsonObject { ["ref"] = $"tool_library:{l.Name}", ["name"] = l.Name, ["items"] = l.Tools.Count })
                : ws.Libraries.Presets.Select(l => (JsonNode)new JsonObject { ["ref"] = $"preset_library:{l.Name}", ["name"] = l.Name, ["items"] = l.Presets.Count });
            return new JsonObject { ["libraries"] = new JsonArray(libs.ToArray()) };
        }
        string json;
        if (tools) json = LibraryFiles.ToJson(ws.Libraries.Tools.FirstOrDefault(l => l.Name == library) ?? throw Missing($"tool_library:{library}"));
        else json = LibraryFiles.ToJson(ws.Libraries.Presets.FirstOrDefault(l => l.Name == library) ?? throw Missing($"preset_library:{library}"));
        var items = (JsonArray)JsonNode.Parse(json)![tools ? "tools" : "presets"]!;
        var list = new JsonArray();
        foreach (var item in items)
        {
            var o = (JsonObject)item!;
            o["ref"] = tools ? $"tool:{library}/{o["index"]}" : $"preset:{library}/{o["name"]}";
            if (detail == "summary")
            {
                var s = new JsonObject { ["ref"] = o["ref"]!.ToString() };
                foreach (var k in tools ? new[] { "index", "name", "diameter", "profile" } : new[] { "name", "parent" })
                    s[k] = o[k]!.DeepClone();
                list.Add(s);
            }
            else list.Add(o.DeepClone());
        }
        return new JsonObject { ["library"] = library, [tools ? "tools" : "presets"] = list };
    }

    // -------------------------------------------------------------------- helpers

    private static string Detail(JsonObject args)
    {
        var d = args["detail"]?.GetValue<string>() ?? "summary";
        return d is "summary" or "medium" or "full" ? d : throw new ArgumentException("detail must be summary, medium or full.");
    }

    internal static Mop? FindMop(Drawing d, int id) => d.Machining.AllMops.FirstOrDefault(m => m.Id == id);

    internal static ArgumentException Missing(string reference) => new($"No object {reference}.");

    private static (string Kind, int Id) Split(string reference)
    {
        var (kind, id, _) = SplitName(reference);
        return (kind, id);
    }

    /// <summary>"kind:rest" with the numeric id of `rest` (0 when it is a name).</summary>
    internal static (string Kind, int Id, string Name) SplitName(string reference)
    {
        var colon = reference.IndexOf(':');
        if (colon < 0) return (reference, 0, "");
        var rest = reference[(colon + 1)..];
        return (reference[..colon], int.TryParse(rest, out var id) ? id : 0, rest);
    }
}
