// WHAT: The CAD tools of the agent server (platform-agent-mcp.md, "CAD tools"): create_entities,
// set_properties, edit_entities, organize, delete, import_file and show. Each changes the document
// through the same commands and property setters as the GUI, as one undo step "Agent: <tool>".
// HOW: Tools are AgentTool.Sync, so the whole call runs inside one ToolContext.Apply. Property keys are
// matched by the one normalization in AgentPolicy (case-insensitive; spaces, underscores and hyphens
// ignored), so the names get_object returns and every reasonable spelling of a grid name hit the same
// row; AgentPolicy.PropertyNameAliases covers the few get_object keys that still differ. Writes to the
// blocked properties, script entities and gcode files are rejected as `blocked` before anything changes.
// Results list the entity IDs that appeared or disappeared, so the agent need not re-read the document.
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class CadTools
{
    private static readonly string[] BitmapExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

    // WHAT: The op names of the two mega-tools; the schema enum and the dispatch guard use these arrays,
    // so a listed op can never be reported as unknown (the switch below still carries the literals).
    internal static readonly string[] EditOps =
    {
        "move", "rotate", "resize", "mirror", "align", "center", "array", "polar_array", "explode", "join",
        "offset", "open_offset", "union", "subtract", "intersect", "trim", "fillet", "intersection_points",
        "break_at_intersections", "break_at_points", "to_polylines", "to_region", "reverse", "clean", "arc_fit",
        "set_start_point", "remove_overlaps", "apply_transform", "divide", "step_around", "fill", "centers",
    };
    internal static readonly string[] OrganizeOps =
    {
        "create_layer", "set_active_layer", "move_to_layer", "group", "ungroup", "create_part", "set_active_part", "move_mop", "rename",
    };
    private static readonly string[] ImportFormats = { "gerber" };

    /// <summary>`zoom` frames entities in the GUI view (the view is not part of the document); null in tests.</summary>
    public static void Register(AgentSession session, Action<IReadOnlyList<Entity>>? zoom = null)
    {
        session.Register(AgentTool.Sync("create_entities",
            "Adds entities, given inline or in a JSON file, to a layer in one undo step. Returns created and removed entity references; created lists the new entities in input order (created[i] is entities[i]).",
            ReadTools.Schema(
                ReadTools.P("entities", "array", "Entity objects in the file format, e.g. {\"type\":\"Circle\",\"center\":[0,0,0],\"diameter\":10}, {\"type\":\"Rectangle\",\"lowerLeft\":[0,0,0],\"width\":20,\"height\":10}, {\"type\":\"Polyline\",\"closed\":true,\"points\":[[0,0,0,0],[10,0,0,0],[10,5,0,0]]}; Line, Arc, Text, Region, Spline and Point entities likewise. Points are [x,y] or [x,y,z] (z defaults to 0); Polyline and Region points may add a bulge: [x,y,z,bulge] (default 0). Script entities are not allowed. Give exactly one of entities and path.", items: ReadTools.ItemSchema("object")),
                ReadTools.P("path", "string", "UTF-8 JSON file whose root is an array of entity objects in the entities format; use it for many generated entities. Give exactly one of entities and path."),
                ReadTools.P("layer", "string", "Target layer reference layer:N; default the active layer.")), CreateEntities, "Create entities", false, false, false));
        session.Register(AgentTool.Sync("set_properties",
            "Sets named properties on one or more objects with the property grid's setter and validation, in one undo step. Returns the changed properties with their previous values. Gcode text properties and scripts are blocked.",
            ReadTools.Schema(
                ReadTools.P("ref", ReadTools.Types("string", "array"), "Object reference or array of references: entity:N, layer:N, group:N, part:N, mop:N, machining, document, tool:Lib/Index, preset:Lib/Name, tool_library:Name or preset_library:Name.", items: ReadTools.ItemSchema("string"), required: true),
                ReadTools.P("properties", "object", "Properties {name: value}; names as in the grid or as get_object returns them, matched case-insensitively with spaces, underscores and hyphens ignored (\"LineWidth\", \"cut_depth\"). Numbers, booleans and strings as is; points as [x,y,z]. null returns a MOP property to its inherited value (preset, auto or schema). On a MOP, sources/source_groups also accept entity:N/group:N refs or plain ids (entity:A..B ranges for sources), and tool accepts tool:Library/Index or a number.", required: true)), SetProperties, "Set properties", false, true, true));
        session.Register(AgentTool.Sync("edit_entities",
            "Runs one edit command on entities in a single undo step. Returns created and removed entity references.",
            ReadTools.Schema(
                ReadTools.P("op", "string", "Edit operation (see params for its fields).", EditOps, required: true),
                ReadTools.P("ids", "array", "Entity IDs, entity:N references or entity:A..B ranges the operation applies to; required for every op.", items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") }, required: true),
                ReadTools.P("params", "object", "Fields per op (points are [x,y,z]): move{dx,dy,dz}; rotate{center,degrees,axis (X, Y or Z; default Z)}; resize{sx,sy,sz (default 1)} about the lower corner; mirror{a,b} (adds a copy); align{x,y,z: {point: none|min|center|max, target}}; center{of_points}; array{count,offset,scale (default 1)}; polar_array{center,count,angles}; explode; join{tolerance (default the document tolerance)}; offset{distance}; open_offset{distance}; union; subtract (first minus the rest); intersect; trim{cutters: [entity IDs], delete_inside}; fillet{radius}; intersection_points; break_at_intersections; break_at_points; to_polylines; to_region; reverse; clean; arc_fit{tolerance (default the document tolerance)}; set_start_point{point}; remove_overlaps; apply_transform; divide{count}; step_around{distance}; fill{step,offset_rows}; centers.")), EditEntities, "Edit entities", false, true, false));
        session.Register(AgentTool.Sync("organize",
            "Organizes layers, groups and parts in one undo step. Returns the reference of a created layer, group or part where applicable.",
            ReadTools.Schema(
                ReadTools.P("op", "string", "Organization operation (see params for its fields).", OrganizeOps, required: true),
                ReadTools.P("params", "object", "Fields per op (references as in get_object; ids are entity IDs, entity:N references or entity:A..B ranges): create_layer{name}; set_active_layer{layer: layer:N}; move_to_layer{ids, layer: layer:N}; group{ids}; ungroup{ids}; create_part (no fields); set_active_part{part: part:N}; move_mop{mop: mop:N, part: part:N, index}; rename{ref, name}.")), Organize, "Organize document", false, true, false));
        session.Register(AgentTool.Sync("delete",
            "Deletes objects by reference in one undo step. Returns created and removed entity references. The last layer cannot be deleted.",
            ReadTools.Schema(ReadTools.P("refs", "array", "References to delete: entity:N, entity:A..B ranges, layer:N, part:N or mop:N.", items: ReadTools.ItemSchema("string"), required: true)), Delete, "Delete objects", false, true, false));
        session.Register(AgentTool.Sync("import_file",
            "Adds the content of a file to the open document in one undo step. Returns created entity references plus skipped/message (DXF) or warnings (Gerber). Gcode files are not accepted.",
            ReadTools.Schema(
                ReadTools.P("path", ReadTools.Types("string", "array"), "File path; with format \"gerber\" an array of paths. Accepted: .dxf (entities go to the active layer), meshes (.stl .3ds .raw .step .stp) and bitmaps (.png .jpg .jpeg .bmp .gif).", items: ReadTools.ItemSchema("string"), required: true),
                ReadTools.P("format", "string", "Set to \"gerber\" for Gerber/drill files; omit to infer the kind from the file extension.", ImportFormats)), ImportFile, "Import file", false, false, false));
        session.Register(new AgentTool("show", "Selects entities in the GUI and zooms to them. Returns the selected entity references.",
            ReadTools.Schema(ReadTools.P("ids", "array", "Entity IDs, entity:N references or entity:A..B ranges to select and frame; omit to clear the selection.", items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") })), (ctx, args) =>
            {
                var entities = args["ids"] is null ? new List<Entity>() : Entities(ctx.Workspace, args, "ids");
                ctx.Workspace.Select(entities);
                if (entities.Count > 0) zoom?.Invoke(entities);
                return Task.FromResult(new JsonObject { ["selected"] = ReadTools.EntityRefList(entities.Select(e => e.Id)) });
            }, "Show objects", false, false, true));
    }

    // ------------------------------------------------------------------ create_entities

    private static JsonObject CreateEntities(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        // WHAT: Exactly one source: inline entities or a JSON file in path; the file's array then goes
        // through the same per-entity loop below, so parsing, validation and atomicity are identical.
        if ((args["entities"] is not null) == (args["path"] is not null))
            throw new ArgumentException("Give exactly one of entities and path.");
        JsonArray items;
        if (args["path"]?.GetValue<string>() is { } path)
        {
            if (!File.Exists(path)) throw new ArgumentException($"No file {path}.");
            JsonNode? parsed;
            try { parsed = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)); }
            catch (JsonException e) { throw new ArgumentException($"Invalid JSON in {path}: {e.Message}"); }
            items = parsed as JsonArray ?? throw new ArgumentException($"{path} must contain a JSON array of entity objects.");
        }
        else items = args["entities"] as JsonArray ?? throw new ArgumentException("entities must be an array.");
        var cs = new ChangeSet();
        if (args["layer"]?.GetValue<string>() is { } layer) cs.Layer = (Layer)Node(ws, layer);
        // WHAT: Every entity is parsed into the change set before anything is applied, so one bad entity
        // (reported with its index and type) leaves the document untouched. BlockedException (Script)
        // propagates unwrapped; every other parsing failure becomes an ArgumentException naming the entity.
        for (var i = 0; i < items.Count; i++)
        {
            string? type = null;
            try
            {
                var o = items[i] as JsonObject ?? throw new ArgumentException("Each entity must be an object.");
                if (o["type"] is JsonValue tv && tv.TryGetValue<string>(out var ts)) type = ts;
                if (type == "Script") throw new BlockedException("Script entities cannot be created through the agent server.");
                cs.Add(DrawingFile.EntityFromJson(o));
            }
            catch (Exception e) when (e is not BlockedException)
            {
                throw new ArgumentException($"entities[{i}] ({(string.IsNullOrEmpty(type) ? "no type" : type)}): {e.Message}");
            }
        }
        var before = Ids(ws);
        ws.Apply("Create", cs);
        var result = Changes(ws, before);
        AddAffected(result, ws, CreatedSince(ws, before));
        return result;
    }

    // ----------------------------------------------------------------- set_properties

    internal static JsonObject SetProperties(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var props = args["properties"] as JsonObject ?? throw new ArgumentException("properties is required.");
        var refs = args["ref"] switch
        {
            JsonArray a => a.Select(x => x!.GetValue<string>()).ToList(),
            { } v => new List<string> { v.GetValue<string>() },
            _ => throw new ArgumentException("ref is required."),
        };
        // Resolve and validate everything first, so a rejected property changes nothing.
        var plan = new List<(string Ref, string Key, PropertyRow Row, JsonNode? Value)>();
        var written = new List<Entity>();
        foreach (var r in refs)
        {
            var node = Node(ws, r);
            if (node is Entity entity && written.All(x => x.Id != entity.Id)) written.Add(entity);
            var rows = node is PresetLibrary or ToolLibrary or Preset or Tool ? LibraryRows.For(ws, node) : PropertyRows.For(ws, node);
            foreach (var (key, value) in props)
            {
                if (AgentPolicy.IsBlocked(key)) throw new BlockedException($"Property {key} holds gcode or script text and cannot be written by the agent.");
                var row = FindRow(rows, key) ?? throw new ArgumentException(UnknownProperty(r, key, rows));
                if (row.IsReadonly) throw new ArgumentException($"Property {key} of {r} is read-only.");
                if (value is null && row.Reset is null) throw new ArgumentException($"Property {key} of {r} has no default to return to.");
                plan.Add((r, key, row, ConvertMopValue(ws, node, row, value)));
            }
        }
        var changed = new JsonArray();
        foreach (var (r, key, row, value) in plan)
        {
            var previous = row.Get();
            if (value is null) row.Reset!();
            else row.Set!(Text(value));
            changed.Add(new JsonObject { ["ref"] = r, ["property"] = key, ["previous"] = previous, ["value"] = row.Get() });
        }
        var result = new JsonObject { ["changed"] = changed };
        if (written.Count > 0)
            AddAffected(result, ws, written.Select(x => ws.Drawing.FindEntity(x.Id)).OfType<Entity>());
        return result;
    }

    /// <summary>Converts a MOP reference value (entity:N, group:N, tool:Library/Index) to the plain form its grid row takes; other values unchanged.</summary>
    private static JsonNode? ConvertMopValue(Workspace ws, object node, PropertyRow row, JsonNode? value)
    {
        if (value is null || node is not Mop mop) return value;
        if (row.Name is "Primitive IDs" or "Group IDs")
        {
            var kind = row.Name == "Primitive IDs" ? "entity" : "group";
            if (value is JsonArray a)
            {
                if (kind == "entity")
                    return new JsonArray(a.SelectMany(x => ReadTools.ExpandEntityItem(x!)).Select(id => (JsonNode)JsonValue.Create(id.ToString())).ToArray());
                return new JsonArray(a.Select(x => (JsonNode)JsonValue.Create(ReadTools.RefId(x!, kind).ToString())).ToArray());
            }
            if (value is JsonValue v && v.TryGetValue<string>(out var s) && s.Contains(':'))
            {
                // WHAT: A single entity range in a MOP's Primitive IDs becomes the array of its IDs.
                if (kind == "entity" && ReadTools.IsEntityRange(s))
                    return new JsonArray(ReadTools.ExpandEntityItem(value).Select(id => (JsonNode)JsonValue.Create(id.ToString())).ToArray());
                return JsonValue.Create(ReadTools.RefId(value, kind).ToString());
            }
            return value;
        }
        if (row.Name is "Tool" or "Flat Clearing Tool" && value is JsonValue tv && tv.TryGetValue<string>(out var text))
        {
            var (kind, _, name) = ReadTools.SplitName(text);
            if (kind == "tool")
            {
                var slash = name.LastIndexOf('/');
                var library = slash >= 0 ? name[..slash] : name;
                var index = slash >= 0 ? name[(slash + 1)..] : "";
                var part = ws.Drawing.Machining.PartOf(mop)!;
                var expected = ws.ContextFor(part, mop).ToolLibraryName(ws.Drawing.Units);
                if (library != expected) throw new ArgumentException($"Tool library of mop:{mop.Id} is '{expected}', got '{library}'.");
                if (index.Length == 0) throw new ArgumentException($"Tool reference '{text}' has no tool index.");
                return JsonValue.Create(index);
            }
        }
        return value;
    }

    /// <summary>The grid's text form of a JSON value: points as "x, y, z", point lists joined by "; ".</summary>
    private static string Text(JsonNode value) => value switch
    {
        JsonArray a when a.Count > 0 && a[0] is JsonArray => string.Join("; ", a.Select(p => Text(p!))),
        JsonArray a => string.Join(", ", a.Select(x => x!.ToString())),
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonValue v when v.TryGetValue<bool>(out var b) => RowText.Bool(b),
        JsonValue v when v.TryGetValue<double>(out var d) => RowText.Number(d),
        _ => throw new ArgumentException("Unsupported value."),
    };

    /// <summary>The row a property key names: direct normalized match first, then a get_object alias (AgentPolicy).</summary>
    public static PropertyRow? FindRow(IReadOnlyList<PropertyRow> rows, string key)
    {
        var normalized = AgentPolicy.NormalizePropertyName(key);
        var row = rows.FirstOrDefault(x => AgentPolicy.NormalizePropertyName(x.Name) == normalized);
        if (row is null && AgentPolicy.PropertyNameAliases.TryGetValue(normalized, out var target))
            row = rows.FirstOrDefault(x => AgentPolicy.NormalizePropertyName(x.Name) == AgentPolicy.NormalizePropertyName(target));
        return row;
    }

    /// <summary>Unknown-name error naming up to 5 closest writable rows by edit distance on normalized names.</summary>
    private static string UnknownProperty(string reference, string key, IReadOnlyList<PropertyRow> rows)
    {
        var normalized = AgentPolicy.NormalizePropertyName(key);
        var closest = rows.Where(x => !x.IsReadonly)
            .OrderBy(x => EditDistance(normalized, AgentPolicy.NormalizePropertyName(x.Name)))
            .Take(5).Select(x => x.Name).ToList();
        return closest.Count == 0
            ? $"{reference} has no property {key}."
            : $"{reference} has no property {key}. Closest writable properties: {string.Join(", ", closest)}.";
    }

    private static int EditDistance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return previous[b.Length];
    }

    // ----------------------------------------------------------------- edit_entities

    private static JsonObject EditEntities(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
        if (!EditOps.Contains(op)) throw new ArgumentException($"Unknown op '{op}'.");
        var p = args["params"] as JsonObject ?? new JsonObject();
        var e = Entities(ws, args, "ids");
        var before = Ids(ws);
        switch (op)
        {
            case "move": EditCommands.Move(ws, e, Num(p, "dx", 0), Num(p, "dy", 0), Num(p, "dz", 0)); break;
            case "rotate": EditCommands.Rotate(ws, e, Pt(p["center"]), Num(p, "degrees"), (p["axis"]?.GetValue<string>() ?? "Z").ToUpperInvariant()[0]); break;
            case "resize": EditCommands.Resize(ws, e, Num(p, "sx", 1), Num(p, "sy", 1), Num(p, "sz", 1)); break;
            case "mirror": EditCommands.Mirror(ws, e, Pt(p["a"]), Pt(p["b"])); break;
            case "align": EditCommands.Align(ws, e, Axis(p["x"]), Axis(p["y"]), Axis(p["z"])); break;
            case "center": EditCommands.Center(ws, e, p["of_points"]?.GetValue<bool>() ?? false); break;
            case "array": EditCommands.ArrayCopy(ws, e, (int)Num(p, "count"), Pt(p["offset"]), Num(p, "scale", 1)); break;
            case "polar_array": EditCommands.PolarArray(ws, e, Pt(p["center"]), (int)Num(p, "count"), Pt(p["angles"])); break;
            case "explode": EditCommands.Explode(ws, e); break;
            case "join": EditCommands.Join(ws, e, Num(p, "tolerance", ws.Tolerance)); break;
            case "offset": EditCommands.Offset(ws, e, Num(p, "distance")); break;
            case "open_offset": EditCommands.OpenOffset(ws, e, Num(p, "distance")); break;
            case "union": EditCommands.Union(ws, e); break;
            case "subtract": EditCommands.Subtract(ws, e); break;
            case "intersect": EditCommands.Intersect(ws, e); break;
            case "trim": EditCommands.Trim(ws, e, Entities(ws, p, "cutters"), p["delete_inside"]?.GetValue<bool>() ?? false); break;
            case "fillet": EditCommands.Fillet(ws, e, Num(p, "radius")); break;
            case "intersection_points": EditCommands.IntersectionPoints(ws, e); break;
            case "break_at_intersections": EditCommands.BreakAtIntersections(ws, e); break;
            case "break_at_points": EditCommands.BreakAtPoints(ws, e); break;
            case "to_polylines": EditCommands.ToPolylines(ws, e); break;
            case "to_region": EditCommands.ToRegion(ws, e); break;
            case "reverse": EditCommands.Reverse(ws, e); break;
            case "clean": EditCommands.Clean(ws, e); break;
            case "arc_fit": EditCommands.ArcFit(ws, e, Num(p, "tolerance", ws.Tolerance)); break;
            case "set_start_point": EditCommands.SetStartPoint(ws, e, Pt(p["point"])); break;
            case "remove_overlaps": EditCommands.RemoveOverlaps(ws, e); break;
            case "apply_transform": EditCommands.ApplyTransformations(ws, e); break;
            case "divide": PointCommands.Divide(ws, e, (int)Num(p, "count")); break;
            case "step_around": PointCommands.StepAround(ws, e, Num(p, "distance")); break;
            case "fill": PointCommands.Fill(ws, e, Num(p, "step"), p["offset_rows"]?.GetValue<bool>() ?? false); break;
            case "centers": PointCommands.Centers(ws, e); break;
            default: throw new ArgumentException($"Unknown op '{op}'.");
        }
        var result = Changes(ws, before);
        var affected = new List<Entity>();
        foreach (var input in e)
            if (ws.Drawing.FindEntity(input.Id) is { } still) affected.Add(still);
        affected.AddRange(CreatedSince(ws, before).Where(c => affected.All(a => a.Id != c.Id)));
        AddAffected(result, ws, affected);
        return result;
    }

    private static (AlignPoint, double) Axis(JsonNode? n)
    {
        if (n is not JsonObject o) return (AlignPoint.None, 0);
        var point = Enum.TryParse<AlignPoint>(o["point"]?.GetValue<string>() ?? "none", true, out var a) ? a : throw new ArgumentException("align point must be none, min, center or max.");
        return (point, Num(o, "target", 0));
    }

    // ---------------------------------------------------------------------- organize

    private static JsonObject Organize(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
        if (!OrganizeOps.Contains(op)) throw new ArgumentException($"Unknown op '{op}'.");
        var p = args["params"] as JsonObject ?? new JsonObject();
        var result = new JsonObject();
        switch (op)
        {
            case "create_layer": result["ref"] = $"layer:{TreeCommands.AddLayer(ws, Str(p, "name")).Id}"; break;
            case "set_active_layer":
            {
                var layer = Get<Layer>(ws, p, "layer");
                TreeCommands.SetActive(ws, layer);
                result["active_layer"] = $"layer:{layer.Id}";
                break;
            }
            case "move_to_layer":
            {
                var entities = Entities(ws, p, "ids").GroupBy(e => e.Id).Select(g => g.First()).ToList();
                var layer = Get<Layer>(ws, p, "layer");
                var from = entities.ToDictionary(e => e.Id, e => ReadTools.LayerOf(ws, e).Id);
                TreeCommands.MoveToLayer(ws, entities, layer);
                result["layer"] = $"layer:{layer.Id}";
                result["moved"] = ReadTools.EntityRefList(entities.Where(e => from[e.Id] != layer.Id).Select(e => e.Id));
                break;
            }
            case "group":
            {
                var entities = Entities(ws, p, "ids").GroupBy(e => e.Id).Select(g => g.First()).ToList();
                result["ref"] = GroupCommands.Group(ws, entities) is { } g ? $"group:{g.Id}" : throw new ArgumentException("A group needs at least two entities.");
                result["members"] = ReadTools.EntityRefList(entities.Select(e => e.Id));
                break;
            }
            case "ungroup":
            {
                var entities = Entities(ws, p, "ids");
                var groups = entities.Select(e => e.GroupId).Where(id => id != 0).Distinct().ToList();
                GroupCommands.Ungroup(ws, entities);
                result["ungrouped"] = new JsonArray(groups.Select(id => (JsonNode)$"group:{id}").ToArray());
                break;
            }
            case "create_part": result["ref"] = $"part:{TreeCommands.AddPart(ws).Id}"; break;
            case "set_active_part":
            {
                var part = Get<Part>(ws, p, "part");
                TreeCommands.SetActivePart(ws, part);
                result["active_part"] = $"part:{part.Id}";
                break;
            }
            case "move_mop":
            {
                var mop = Get<Mop>(ws, p, "mop");
                var part = Get<Part>(ws, p, "part");
                TreeCommands.MoveMop(ws, mop, part, (int)Num(p, "index"));
                result["mop"] = $"mop:{mop.Id}";
                result["part"] = $"part:{part.Id}";
                result["index"] = part.Mops.IndexOf(mop);
                break;
            }
            case "rename":
            {
                var reference = Str(p, "ref");
                var node = Node(ws, reference);
                TreeCommands.Rename(ws, node, Str(p, "name"));
                result["ref"] = reference;
                result["name"] = TreeCommands.NameOf(node);
                break;
            }
            default: throw new ArgumentException($"Unknown op '{op}'.");
        }
        return result;
    }

    private static T Get<T>(Workspace ws, JsonObject p, string key) where T : class =>
        Node(ws, Str(p, key)) as T ?? throw new ArgumentException($"{key} must be a reference to a {typeof(T).Name.ToLowerInvariant()}.");

    // ------------------------------------------------------------------------ delete

    private static JsonObject Delete(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var refs = args["refs"] as JsonArray ?? throw new ArgumentException("refs is required.");
        var nodes = new List<object>();
        foreach (var r in refs)
        {
            var reference = r!.GetValue<string>();
            // WHAT: An entity range expands to its entity references before Node resolution, so a missing
            // ID inside the range fails with that entity's missing error and nothing is deleted.
            if (ReadTools.IsEntityRange(reference))
                foreach (var id in ReadTools.ExpandEntityItem(r)) nodes.Add(Node(ws, $"entity:{id}"));
            else nodes.Add(Node(ws, reference));
        }
        if (nodes.Any(n => n is not (Entity or Layer or Part or Mop))) throw new ArgumentException("Only entities, layers, parts and MOPs can be deleted.");
        var before = Ids(ws);
        ws.DeleteEntities(nodes.OfType<Entity>());
        ws.DeleteNodes(nodes.Where(n => n is not Entity));
        return Changes(ws, before);
    }

    // ------------------------------------------------------------------- import_file

    private static JsonObject ImportFile(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var paths = args["path"] switch
        {
            JsonArray a => a.Select(x => x!.GetValue<string>()).ToList(),
            { } v => new List<string> { v.GetValue<string>() },
            _ => throw new ArgumentException("path is required."),
        };
        foreach (var path in paths)
            if (!File.Exists(path)) throw new ArgumentException($"No file {path}.");
        var before = Ids(ws);
        var result = new JsonObject();
        if (args["format"]?.GetValue<string>() is { } format && ImportFormats.Contains(format))
        {
            var o = ws.Options;
            var import = GerberFiles.Read(paths, new GerberOptions(o.GerberFlatten, o.GerberSubtractLayers, o.GerberUnionLayers, o.GerberUnionTraces));
            AddCopies(ws, "Import Gerber", import.Drawing);
            result["warnings"] = new JsonArray(import.Warnings.Distinct().Select(w => (JsonNode)w).ToArray());
        }
        else
        {
            var path = paths.Count == 1 ? paths[0] : throw new ArgumentException("Only Gerber import takes several files.");
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".dxf")
            {
                var import = DxfReader.Read(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
                AddCopies(ws, "Import DXF", import.Drawing);
                result["skipped"] = import.Skipped;
                if (import.Message.Length > 0) result["message"] = import.Message;
            }
            else if (MeshFiles.Extensions.Contains(ext)) SurfaceCommands.InsertFromFile(ws, path, ws.Options.StepResolution);
            else if (BitmapExtensions.Contains(ext)) ws.InsertBitmap(path);
            else throw new BlockedException($"Files of type '{ext}' are not accepted (gcode and unknown types cannot be imported).");
        }
        foreach (var (k, v) in Changes(ws, before)) result[k] = v?.DeepClone();
        AddAffected(result, ws, CreatedSince(ws, before));
        return result;
    }

    private static void AddCopies(Workspace ws, string name, Drawing source)
    {
        var cs = new ChangeSet();
        foreach (var e in source.AllEntities.Where(e => e is not ScriptEntity)) cs.Add(EntityTransform.Copy(e));
        ws.Apply(name, cs);
    }

    // --------------------------------------------------------------------- helpers

    private static HashSet<int> Ids(Workspace ws) => ws.Drawing.AllEntities.Select(e => e.Id).ToHashSet();

    private static List<Entity> CreatedSince(Workspace ws, HashSet<int> before) =>
        ws.Drawing.AllEntities.Where(e => !before.Contains(e.Id)).OrderBy(e => e.Id).ToList();

    // WHAT: Adds bbox/affected/affected_count to a mutation result: the union of the extents of `entities`
    // (resolved after the op, in reporting order) and the first 20 of them at summary detail, the same
    // JSON list_entities returns at summary. bbox is null when there are no such entities.
    private static void AddAffected(JsonObject result, Workspace ws, IEnumerable<Entity> entities)
    {
        var list = entities.GroupBy(e => e.Id).Select(g => g.First()).ToList();
        var box = list.Aggregate(Box3.Empty, (b, e) => b.Union(e.Extents()));
        result["bbox"] = box.IsEmpty ? null : ReadTools.BboxArray(box);
        result["affected_count"] = list.Count;
        result["affected"] = new JsonArray(list.Take(20).Select(e => (JsonNode)ReadTools.EntityJson(ws, e, "summary", true)).ToArray());
    }

    private static JsonObject Changes(Workspace ws, HashSet<int> before)
    {
        var now = Ids(ws);
        return new JsonObject
        {
            ["created"] = ReadTools.EntityRefList(now.Except(before).Order()),
            ["removed"] = ReadTools.EntityRefList(before.Except(now).Order()),
        };
    }

    public static List<Entity> Entities(Workspace ws, JsonObject args, string key)
    {
        var ids = args[key] as JsonArray ?? throw new ArgumentException($"{key} is required.");
        var entities = new List<Entity>();
        foreach (var item in ids)
            foreach (var id in ReadTools.ExpandEntityItem(item!))
                entities.Add(ws.Drawing.FindEntity(id) ?? throw ReadTools.Missing($"entity:{id}"));
        return entities;
    }

    private static double Num(JsonObject o, string key, double? fallback = null) =>
        o[key] is { } v ? v.GetValue<double>() : fallback ?? throw new ArgumentException($"{key} is required.");

    private static string Str(JsonObject o, string key) =>
        o[key]?.GetValue<string>() ?? throw new ArgumentException($"{key} is required.");

    private static Point3 Pt(JsonNode? n)
    {
        if (n is not JsonArray a || a.Count < 2) throw new ArgumentException("A point is [x, y] or [x, y, z].");
        return new Point3(a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a.Count > 2 ? a[2]!.GetValue<double>() : 0);
    }

    /// <summary>The object a reference names (see get_object); throws when it does not exist.</summary>
    internal static object Node(Workspace ws, string reference)
    {
        var d = ws.Drawing;
        var (kind, id, name) = ReadTools.SplitName(reference);
        object? found = kind switch
        {
            "entity" => d.FindEntity(id),
            "layer" => d.Layers.FirstOrDefault(l => l.Id == id),
            "group" => d.FindGroup(id),
            "part" => d.Machining.Parts.FirstOrDefault(x => x.Id == id),
            "mop" => ReadTools.FindMop(d, id),
            "machining" => d.Machining,
            "document" => d,
            "tool_library" => ws.Libraries.Tools.FirstOrDefault(l => l.Name == name),
            "preset_library" => ws.Libraries.Presets.FirstOrDefault(l => l.Name == name),
            "tool" => Item(ws.Libraries.Tools, name, l => l.Name, (l, n) => l.Tools.FirstOrDefault(t => t.Index.ToString() == n)),
            "preset" => Item(ws.Libraries.Presets, name, l => l.Name, (l, n) => l.Presets.FirstOrDefault(s => s.Name == n)),
            _ => throw new ArgumentException($"Unknown reference '{reference}'."),
        };
        return found ?? throw ReadTools.Missing(reference);
    }

    private static object? Item<TLib>(IEnumerable<TLib> libs, string name, Func<TLib, string> libName, Func<TLib, string, object?> item)
    {
        var slash = name.LastIndexOf('/');
        if (slash < 0) return null;
        var lib = libs.FirstOrDefault(l => libName(l) == name[..slash]);
        return lib is null ? null : item(lib, name[(slash + 1)..]);
    }
}
