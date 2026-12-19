// WHAT: The CAM tools of the agent server (platform-agent-mcp.md, "CAM tools, libraries and post"):
// create_mop, tabs, generate_toolpaths, post, manage_library and undo_agent_step. The agent never sees
// or writes gcode: post returns the output path, the line count, the warnings and gcode metrics only;
// generate_toolpaths returns the statistics line and the toolpath metrics of each MOP.
// HOW: create_mop, tabs, manage_library and undo_agent_step are AgentTool.Sync (one undo step). Generation
// runs per MOP on a worker thread and is abandoned when the user edits (ToolContext.Cancel); results are
// stored in one Apply, which is not an undo step. post asks the host for a Save dialog (a callback, the
// dialog is GUI-only) when the document has no file; the output path is the stored Out File or the
// suggested name next to the document, never chosen by the agent. Library edits are not undoable in the
// application, so their results return the previous content.
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;
using CutSense.Core.Cam;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Post;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class CamTools
{
    // WHAT: The op names of tabs and manage_library (schema enum and dispatch guard share them, so a
    // listed op can never be reported as unknown) and the creatable MOP types (all MopType values but
    // NcFile, from the same enum create_mop parses).
    internal static readonly string[] TabsOps = { "add", "remove", "clear", "autocalc" };
    internal static readonly string[] ManageOps = { "create_library", "add_item", "duplicate", "delete" };
    internal static readonly string[] CreatableMopTypes = Enum.GetValues<MopType>().Where(t => t != MopType.NcFile).Select(t => t.ToString()).ToArray();

    /// <summary>`chooseSavePath` opens the Save dialog and returns the chosen file or null when cancelled; null in tests.</summary>
    public static void Register(AgentSession session, Func<Task<string?>>? chooseSavePath = null)
    {
        session.Register(AgentTool.Sync("create_mop",
            "Adds a machining operation from source entities in one undo step, applying the preset and properties. Returns the new MOP's ref and name.",
            ReadTools.Schema(
                ReadTools.P("type", "string", "MOP type; NcFile cannot be created.", CreatableMopTypes, required: true),
                ReadTools.P("part", "string", "Target part reference part:N; default the active part."),
                ReadTools.P("sources", "array", "Source entity IDs, entity:N references or entity:A..B ranges.", items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") }, required: true),
                ReadTools.P("preset", "string", "Preset name to apply to the MOP."),
                ReadTools.P("properties", "object", "MOP properties as in set_properties, e.g. {\"TargetDepth\":-3,\"Tool Number\":2}; preset also sets the Preset property.")), CreateMop, "Create machining operation", false, false, false));
        session.Register(AgentTool.Sync("tabs",
            "Edits the holding tabs of a Profile MOP in one undo step. Returns the tab count and tab_points.",
            ReadTools.Schema(
                ReadTools.P("op", "string", "Tab operation: add or remove at point (see point), clear all, or autocalc automatic tabs.", TabsOps, required: true),
                ReadTools.P("mop", "string", "Profile MOP reference mop:N.", required: true),
                ReadTools.P("point", "array", "Point [x,y] or [x,y,z]; required for add and for remove (removes the nearest tab).", items: ReadTools.ItemSchema("number"))), Tabs, "Edit tabs", false, true, false));
        session.Register(new AgentTool("generate_toolpaths",
            "Generates toolpaths in the background without an undo step; a user edit cancels it. Returns per MOP its statistics line, its toolpath metrics (cut_length, rapid_length, time, bbox, min_z, max_z, move_count, follow_up when present) and the warnings of this run.",
            ReadTools.Schema(
                ReadTools.P("ref", "string", "MOP or part reference mop:N or part:N; omit to generate all enabled MOPs of all enabled parts.")), Generate, "Generate toolpaths", false, false, true));
        session.Register(new AgentTool("post",
            "Produces the gcode of the drawing or of a Part and writes it to the output file; returns the path, the line count, the warnings and metrics (bbox, min_z, max_z, cut_length, rapid_length, tools_used) computed from the gcode, never the gcode. " +
            "An unsaved document first opens the Save dialog for the user; if cancelled the result kind is not_saved. The agent does not choose the path.",
            ReadTools.Schema(
                ReadTools.P("part", "string", "Part reference part:N; omit for the whole drawing.")), (ctx, args) => Post(ctx, args, chooseSavePath), "Post gcode", false, true, false));
        session.Register(AgentTool.Sync("manage_library",
            "Creates, duplicates and deletes tool and preset libraries and their items (not undoable; the agent does not save libraries). Returns the affected ref; delete also returns the previous content.",
            ReadTools.Schema(
                ReadTools.P("op", "string", "Library operation (see params for its fields).", ManageOps, required: true),
                ReadTools.P("params", "object", "Fields per op: create_library{kind: tool|preset, name}; add_item{kind: tool|preset, library, name (required for a preset item)}; duplicate{ref}; delete{ref}. ref: tool_library:Name, preset_library:Name, tool:Lib/Index or preset:Lib/Name. Edit item values with set_properties.")), ManageLibrary, "Manage library", false, true, false));
        session.Register(new AgentTool("undo_agent_step",
            "Undoes the last undo step if it is an agent step (named \"Agent: <tool>\"); a user step is never undone. Returns the undone step's name.",
            ReadTools.Schema(), (ctx, _) =>
            {
                var ws = ctx.Workspace;
                var name = ws.Undo.NextUndoName;
                if (name is null || !name.StartsWith("Agent: ", StringComparison.Ordinal)) throw new ArgumentException("The last undo step is not an agent step.");
                ctx.Apply(ws.UndoLast);
                return Task.FromResult(new JsonObject { ["undone"] = name });
            }, "Undo agent step", false, true, false));
    }

    // ------------------------------------------------------------------ create_mop, tabs

    private static JsonObject CreateMop(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var typeName = args["type"]?.GetValue<string>() ?? throw new ArgumentException("type is required.");
        if (!Enum.TryParse<MopType>(typeName, true, out var type)) throw new ArgumentException($"Unknown MOP type '{typeName}'.");
        if (type == MopType.NcFile) throw new BlockedException("NC File MOPs cannot be created through the agent server.");
        var sources = CadTools.Entities(ws, args, "sources");
        var props = args["properties"]?.DeepClone() as JsonObject ?? new JsonObject();
        if (args["preset"] is { } preset) props["Preset"] = preset.DeepClone();
        // Blocked properties are rejected before anything changes.
        foreach (var key in props.Select(p => p.Key))
            if (AgentPolicy.IsBlocked(key)) throw new BlockedException($"Property {key} holds gcode or script text and cannot be written by the agent.");
        if (args["part"]?.GetValue<string>() is { } part) TreeCommands.SetActivePart(ws, (Part)CadTools.Node(ws, part));
        var mop = ws.AddMop(type, sources);
        if (props.Count > 0) CadTools.SetProperties(ctx, new JsonObject { ["ref"] = $"mop:{mop.Id}", ["properties"] = props });
        return new JsonObject { ["ref"] = $"mop:{mop.Id}", ["name"] = mop.Name };
    }

    private static JsonObject Tabs(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
        if (!TabsOps.Contains(op)) throw new ArgumentException($"Unknown op '{op}'.");
        var mop = CadTools.Node(ws, args["mop"]?.GetValue<string>() ?? throw new ArgumentException("mop is required.")) as Mop
            ?? throw new ArgumentException("mop must be a MOP reference.");
        Point3 At() => args["point"] is JsonArray a && a.Count >= 2
            ? new Point3(a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a.Count > 2 ? a[2]!.GetValue<double>() : 0)
            : throw new ArgumentException("point is [x, y] or [x, y, z].");
        switch (op)
        {
            case "add": TabCommands.Add(ws, mop, At()); break;
            case "remove":
                if (!TabCommands.Remove(ws, mop, At(), double.MaxValue)) throw new ArgumentException("The MOP has no tabs.");
                break;
            case "clear": TabCommands.Clear(ws, mop); break;
            case "autocalc": TabCommands.Autocalc(ws, mop); break;
            default: throw new ArgumentException($"Unknown op '{op}'.");
        }
        return new JsonObject
        {
            ["tabs"] = mop.TabPoints.Count,
            ["tab_points"] = new JsonArray(mop.TabPoints.Select(pt => (JsonNode)new JsonArray(pt.X, pt.Y, pt.Z)).ToArray()),
        };
    }

    // ------------------------------------------------------------------ generate_toolpaths

    private static async Task<JsonObject> Generate(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var target = args["ref"]?.GetValue<string>() is { } r ? CadTools.Node(ws, r) : null;
        var jobs = ws.Drawing.Machining.Parts
            .SelectMany(p => p.Mops.Select(m => (Part: p, Mop: m)))
            .Where(j => target switch { Mop m => j.Mop == m, Part p => j.Part == p, null => j.Part.Enabled && j.Mop.Enabled, _ => throw new ArgumentException("ref must be a mop or part.") })
            .ToList();
        var results = new JsonArray();
        foreach (var (part, mop) in jobs)
        {
            var context = ws.ContextFor(part, mop);
            var tools = ws.ToolsFor(context);
            var drawing = ws.Drawing;
            var work = Task.Run(() => MopToolpaths.Generate(drawing, context, tools));
            await Task.WhenAny(work, Task.Delay(Timeout.Infinite, ctx.Cancel)).ConfigureAwait(true);
            ctx.Cancel.ThrowIfCancellationRequested();
            var path = await work;
            string statistics = "";
            ctx.Apply(() => statistics = ws.StoreToolpath(mop, context, path));
            var entry = new JsonObject
            {
                ["ref"] = $"mop:{mop.Id}", ["name"] = mop.Name, ["statistics"] = statistics,
                ["warnings"] = new JsonArray(path.Warnings.Select(w => (JsonNode)w).ToArray()),
            };
            if (path.Moves.Count > 0) entry["metrics"] = ws.MetricsFor(context, path).ToJson();
            results.Add(entry);
        }
        return new JsonObject { ["mops"] = results };
    }

    // ------------------------------------------------------------------ post

    private static async Task<JsonObject> Post(ToolContext ctx, JsonObject args, Func<Task<string?>>? chooseSavePath)
    {
        var ws = ctx.Workspace;
        var part = args["part"]?.GetValue<string>() is { } r ? CadTools.Node(ws, r) as Part ?? throw new ArgumentException("part must be a Part reference.") : null;
        if (ws.FilePath is null)
        {
            var chosen = chooseSavePath is null ? null : await chooseSavePath();
            if (chosen is null) return new JsonObject { ["kind"] = "not_saved", ["message"] = "The document is unsaved and the Save dialog was cancelled." };
            ctx.Cancel.ThrowIfCancellationRequested();
            ctx.Apply(() => ws.Save(chosen));
        }
        var result = ws.ProduceGcode(part);
        var target = GcodeDestination.Resolve(ws, ws.Options, part, null, null);
        var path = target.Path ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ws.FilePath!))!, target.SuggestedName);
        GcodeProducer.Write(path, result.Text, ws.Options.FileBackups);
        var parsed = NcInterpreter.Parse(result.Text, NcDistanceMode.Absolute, NcArcCenterMode.Relative, expandCycles: true);
        return new JsonObject
        {
            ["path"] = path, ["lines"] = result.Text.Count(c => c == '\n'),
            ["warnings"] = new JsonArray(result.Warnings.Select(w => (JsonNode)w).ToArray()),
            ["metrics"] = ToolpathMetrics.Compute(parsed).ToJson(),
        };
    }

    // ------------------------------------------------------------------ manage_library

    private static JsonObject ManageLibrary(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
        if (!ManageOps.Contains(op)) throw new ArgumentException($"Unknown op '{op}'.");
        var p = args["params"] as JsonObject ?? new JsonObject();
        string Str(string key) => p[key]?.GetValue<string>() ?? throw new ArgumentException($"{key} is required.");
        var result = new JsonObject();
        switch (op)
        {
            case "create_library":
                result["ref"] = Str("kind") switch
                {
                    "tool" => $"tool_library:{ws.AddToolLibrary(Str("name")).Name}",
                    "preset" => $"preset_library:{ws.AddPresetLibrary(Str("name")).Name}",
                    _ => throw new ArgumentException("kind must be tool or preset."),
                };
                break;
            case "add_item":
                var library = Str("library");
                if (Str("kind") == "tool")
                {
                    var lib = (ToolLibrary)CadTools.Node(ws, $"tool_library:{library}");
                    result["ref"] = $"tool:{library}/{LibraryRows.AddTool(ws, lib).Index}";
                }
                else
                {
                    var lib = (PresetLibrary)CadTools.Node(ws, $"preset_library:{library}");
                    result["ref"] = $"preset:{library}/{LibraryRows.AddPreset(ws, lib, Str("name")).Name}";
                }
                break;
            case "duplicate": result["ref"] = Duplicate(ws, CadTools.Node(ws, Str("ref"))); break;
            case "delete":
                var node = CadTools.Node(ws, Str("ref"));
                result["previous"] = Content(ws, node);
                Delete(ws, node);
                break;
            default: throw new ArgumentException($"Unknown op '{op}'.");
        }
        return result;
    }

    /// <summary>The library or item as the library file stores it.</summary>
    private static JsonNode Content(Workspace ws, object node)
    {
        switch (node)
        {
            case ToolLibrary t: return JsonNode.Parse(LibraryFiles.ToJson(t))!;
            case PresetLibrary s: return JsonNode.Parse(LibraryFiles.ToJson(s))!;
            case Tool tool:
                var tl = LibraryRows.OwnerOf(ws, tool)!;
                return ((JsonArray)JsonNode.Parse(LibraryFiles.ToJson(tl))!["tools"]!).First(i => i!["index"]!.GetValue<int>() == tool.Index)!.DeepClone();
            case Preset preset:
                var sl = LibraryRows.OwnerOf(ws, preset)!;
                return ((JsonArray)JsonNode.Parse(LibraryFiles.ToJson(sl))!["presets"]!).First(i => i!["name"]!.ToString() == preset.Name)!.DeepClone();
            default: throw new ArgumentException("ref must be a tool or preset library, tool or preset.");
        }
    }

    private static void Delete(Workspace ws, object node)
    {
        switch (node)
        {
            case ToolLibrary or PresetLibrary: ws.RemoveLibrary(node); break;
            case Tool tool: LibraryRows.RemoveTool(ws, LibraryRows.OwnerOf(ws, tool)!, tool); break;
            case Preset preset: LibraryRows.RemovePreset(ws, LibraryRows.OwnerOf(ws, preset)!, preset); break;
        }
    }

    /// <summary>Copies a library or an item through the library file format; returns the reference of the copy.</summary>
    private static string Duplicate(Workspace ws, object node)
    {
        switch (node)
        {
            case ToolLibrary t:
            {
                var name = Unique(t.Name, n => ws.Libraries.Tools.Any(l => l.Name == n));
                var copy = LibraryFiles.ToolsFromJson(name, LibraryFiles.ToJson(t));
                var lib = ws.AddToolLibrary(name);
                lib.NameFormat = copy.NameFormat;
                lib.Tools.AddRange(copy.Tools);
                return $"tool_library:{name}";
            }
            case PresetLibrary s:
            {
                var name = Unique(s.Name, n => ws.Libraries.Presets.Any(l => l.Name == n));
                var copy = LibraryFiles.PresetsFromJson(name, LibraryFiles.ToJson(s));
                var lib = ws.AddPresetLibrary(name);
                lib.Presets.AddRange(copy.Presets);
                return $"preset_library:{name}";
            }
            case Tool tool:
            {
                var lib = LibraryRows.OwnerOf(ws, tool)!;
                var copy = LibraryFiles.ToolsFromJson(lib.Name, LibraryFiles.ToJson(lib)).Find(tool.Index)!;
                copy.Index = lib.Tools.Max(x => x.Index) + 1;
                lib.Add(copy);
                ws.MarkLibraryModified(lib);
                return $"tool:{lib.Name}/{copy.Index}";
            }
            case Preset preset:
            {
                var lib = LibraryRows.OwnerOf(ws, preset)!;
                var copy = LibraryFiles.PresetsFromJson(lib.Name, LibraryFiles.ToJson(lib)).Find(preset.Name)!;
                copy.Name = Unique(preset.Name, n => lib.Find(n) is not null);
                lib.Presets.Add(copy);
                ws.MarkLibraryModified(lib);
                return $"preset:{lib.Name}/{copy.Name}";
            }
            default: throw new ArgumentException("ref must be a tool or preset library, tool or preset.");
        }
    }

    private static string Unique(string name, Func<string, bool> taken)
    {
        var candidate = name + " copy";
        for (var i = 2; taken(candidate); i++) candidate = $"{name} copy {i}";
        return candidate;
    }
}
