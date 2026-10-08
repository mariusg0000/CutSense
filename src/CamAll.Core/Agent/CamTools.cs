// WHAT: The CAM tools of the agent server (platform-agent-mcp.md, "CAM tools, libraries and post"):
// create_mop, tabs, generate_toolpaths, post, manage_library and undo_agent_step. The agent never sees
// or writes gcode: post returns the output path, the line count and the warnings only.
// HOW: create_mop, tabs, manage_library and undo_agent_step are AgentTool.Sync (one undo step). Generation
// runs per MOP on a worker thread and is abandoned when the user edits (ToolContext.Cancel); results are
// stored in one Apply, which is not an undo step. post asks the host for a Save dialog (a callback, the
// dialog is GUI-only) when the document has no file; the output path is the stored Out File or the
// suggested name next to the document, never chosen by the agent. Library edits are not undoable in the
// application, so their results return the previous content.
using System.Text.Json.Nodes;
using CamAll.Core.Geometry;
using CamAll.Core.Cam;
using CamAll.Core.Io;
using CamAll.Core.Model;
using CamAll.Core.Post;
using CamAll.Core.Session;

namespace CamAll.Core.Agent;

public static class CamTools
{
    /// <summary>`chooseSavePath` opens the Save dialog and returns the chosen file or null when cancelled; null in tests.</summary>
    public static void Register(AgentSession session, Func<Task<string?>>? chooseSavePath = null)
    {
        session.Register(AgentTool.Sync("create_mop",
            "Adds a machining operation to a Part (default: the active Part) from source entities. type: Profile, Pocket, Drill, Engrave, VCarve, Profile3D, Lathe " +
            "(NC File is not allowed). sources: entity IDs. style: CAM style name. properties: as in set_properties (e.g. {\"TargetDepth\":-3,\"Tool Diameter\":6}). Returns the mop reference.",
            ReadTools.Schema(("type", "string"), ("part", "string"), ("sources", "array"), ("style", "string"), ("properties", "object")), CreateMop));
        session.Register(AgentTool.Sync("tabs",
            "Holding tabs of a Profile MOP. op: add{point} (manual tab at a point [x,y,z]), remove{point} (the nearest tab), clear, autocalc (automatic tabs).",
            ReadTools.Schema(("op", "string"), ("mop", "string"), ("point", "array")), Tabs));
        session.Register(new AgentTool("generate_toolpaths",
            "Generates the toolpaths of one MOP or Part (ref: mop:N or part:N) or of all enabled MOPs, in the background; a user edit cancels it. " +
            "Returns per MOP the statistics line and the warnings and errors of this run.",
            ReadTools.Schema(("ref", "string")), Generate));
        session.Register(new AgentTool("post",
            "Produces the gcode of the drawing or of a Part and writes it to the output file; returns the path, the line count and the warnings, never the gcode. " +
            "An unsaved document first opens the Save dialog for the user; if cancelled the result kind is not_saved. The agent does not choose the path.",
            ReadTools.Schema(("part", "string")), (ctx, args) => Post(ctx, args, chooseSavePath)));
        session.Register(AgentTool.Sync("manage_library",
            "Tool and style libraries (not undoable; results return the previous content; the agent does not save libraries). op: create_library{kind:tool|style,name}; " +
            "add_item{kind,library,name?(style),parent?(style)}; duplicate{ref}; delete{ref}. ref: tool_library:Name, style_library:Name, tool:Lib/Index, style:Lib/Name. " +
            "Edit item values with set_properties.",
            ReadTools.Schema(("op", "string"), ("params", "object")), ManageLibrary));
        session.Register(new AgentTool("undo_agent_step",
            "Undoes the last undo step if it is an agent step (named \"Agent: <tool>\"); a user step is never undone.",
            ReadTools.Schema(), (ctx, _) =>
            {
                var ws = ctx.Workspace;
                var name = ws.Undo.NextUndoName;
                if (name is null || !name.StartsWith("Agent: ", StringComparison.Ordinal)) throw new ArgumentException("The last undo step is not an agent step.");
                ctx.Apply(ws.UndoLast);
                return Task.FromResult(new JsonObject { ["undone"] = name });
            }));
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
        if (args["style"] is { } style) props["Style"] = style.DeepClone();
        // Blocked properties are rejected before anything changes.
        foreach (var key in props.Select(p => p.Key))
            if (AgentPolicy.IsBlocked(key.Replace(" ", ""))) throw new BlockedException($"Property {key} holds gcode or script text and cannot be written by the agent.");
        if (args["part"]?.GetValue<string>() is { } part) TreeCommands.SetActivePart(ws, (Part)CadTools.Node(ws, part));
        var mop = ws.AddMop(type, sources);
        if (props.Count > 0) CadTools.SetProperties(ctx, new JsonObject { ["ref"] = $"mop:{mop.Id}", ["properties"] = props });
        return new JsonObject { ["ref"] = $"mop:{mop.Id}", ["name"] = mop.Name };
    }

    private static JsonObject Tabs(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var mop = CadTools.Node(ws, args["mop"]?.GetValue<string>() ?? throw new ArgumentException("mop is required.")) as Mop
            ?? throw new ArgumentException("mop must be a MOP reference.");
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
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
        return new JsonObject { ["tabs"] = mop.TabPoints.Count };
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
            results.Add(new JsonObject
            {
                ["ref"] = $"mop:{mop.Id}", ["name"] = mop.Name, ["statistics"] = statistics,
                ["warnings"] = new JsonArray(path.Warnings.Select(w => (JsonNode)w).ToArray()),
            });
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
        return new JsonObject
        {
            ["path"] = path, ["lines"] = result.Text.Count(c => c == '\n'),
            ["warnings"] = new JsonArray(result.Warnings.Select(w => (JsonNode)w).ToArray()),
        };
    }

    // ------------------------------------------------------------------ manage_library

    private static JsonObject ManageLibrary(ToolContext ctx, JsonObject args)
    {
        var ws = ctx.Workspace;
        var op = args["op"]?.GetValue<string>() ?? throw new ArgumentException("op is required.");
        var p = args["params"] as JsonObject ?? new JsonObject();
        string Str(string key) => p[key]?.GetValue<string>() ?? throw new ArgumentException($"{key} is required.");
        var result = new JsonObject();
        switch (op)
        {
            case "create_library":
                result["ref"] = Str("kind") switch
                {
                    "tool" => $"tool_library:{ws.AddToolLibrary(Str("name")).Name}",
                    "style" => $"style_library:{ws.AddStyleLibrary(Str("name")).Name}",
                    _ => throw new ArgumentException("kind must be tool or style."),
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
                    var lib = (StyleLibrary)CadTools.Node(ws, $"style_library:{library}");
                    var style = p["parent"]?.GetValue<string>() is { } parent
                        ? LibraryRows.AddVariant(ws, lib, lib.Find(parent) ?? throw ReadTools.Missing($"style:{library}/{parent}"), Str("name"))
                        : LibraryRows.AddStyle(ws, lib, Str("name"));
                    result["ref"] = $"style:{library}/{style.Name}";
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
            case StyleLibrary s: return JsonNode.Parse(LibraryFiles.ToJson(s))!;
            case Tool tool:
                var tl = LibraryRows.OwnerOf(ws, tool)!;
                return ((JsonArray)JsonNode.Parse(LibraryFiles.ToJson(tl))!["tools"]!).First(i => i!["index"]!.GetValue<int>() == tool.Index)!.DeepClone();
            case Style style:
                var sl = LibraryRows.OwnerOf(ws, style)!;
                return ((JsonArray)JsonNode.Parse(LibraryFiles.ToJson(sl))!["styles"]!).First(i => i!["name"]!.ToString() == style.Name)!.DeepClone();
            default: throw new ArgumentException("ref must be a tool or style library, tool or style.");
        }
    }

    private static void Delete(Workspace ws, object node)
    {
        switch (node)
        {
            case ToolLibrary or StyleLibrary: ws.RemoveLibrary(node); break;
            case Tool tool: LibraryRows.RemoveTool(ws, LibraryRows.OwnerOf(ws, tool)!, tool); break;
            case Style { Name: "" }: throw new ArgumentException("The default style cannot be deleted.");
            case Style style: LibraryRows.RemoveStyle(ws, LibraryRows.OwnerOf(ws, style)!, style); break;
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
            case StyleLibrary s:
            {
                var name = Unique(s.Name, n => ws.Libraries.Styles.Any(l => l.Name == n));
                var copy = LibraryFiles.StylesFromJson(name, LibraryFiles.ToJson(s));
                var lib = ws.AddStyleLibrary(name);
                lib.Styles.Clear();
                lib.Styles.AddRange(copy.Styles);
                return $"style_library:{name}";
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
            case Style { Name: "" }: throw new ArgumentException("The default style cannot be duplicated.");
            case Style style:
            {
                var lib = LibraryRows.OwnerOf(ws, style)!;
                var copy = LibraryFiles.StylesFromJson(lib.Name, LibraryFiles.ToJson(lib)).Find(style.Name)!;
                copy.Name = Unique(style.Name, n => lib.Find(n) is not null);
                lib.Styles.Add(copy);
                ws.MarkLibraryModified(lib);
                return $"style:{lib.Name}/{copy.Name}";
            }
            default: throw new ArgumentException("ref must be a tool or style library, tool or style.");
        }
    }

    private static string Unique(string name, Func<string, bool> taken)
    {
        var candidate = name + " copy";
        for (var i = 2; taken(candidate); i++) candidate = $"{name} copy {i}";
        return candidate;
    }
}
