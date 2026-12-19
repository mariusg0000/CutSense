// WHAT: Tests of the agent CAD tools (platform-agent-mcp.md, "CAD tools"): every edit operation gives the
// same document as the GUI command and is undone in one Undo; property writes use the grid setters and
// reject blocked properties; create, organize, delete and import behave as the GUI commands.
// HOW: Two identical workspaces: the GUI command runs directly on one, the tool through AgentSession on the other;
// the drawings are compared as native JSON.
using System.Text.Json;
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentCadToolsTests
{
    private static Workspace Doc()
    {
        var ws = new Workspace();
        var rect = new PolylineEntity();
        rect.Shape.Closed = true;
        rect.Shape.Points.AddRange(new[] { new PolyPoint(0, 0), new PolyPoint(30, 0), new PolyPoint(30, 20), new PolyPoint(0, 20) });
        ws.Drawing.AddEntity(rect);
        ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(25, 10, 0), Diameter = 16 });
        ws.Drawing.AddEntity(new LineEntity { Points = { new Point3(-5, 5, 0), new Point3(40, 5, 0) } });
        return ws;
    }

    private static Workspace RectDoc()
    {
        var ws = new Workspace();
        ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 10, Height = 10 });
        return ws;
    }

    private static AgentSession Session(Workspace ws)
    {
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        return s;
    }

    private static JsonObject Args(string json) => JsonNode.Parse(json)!.AsObject();

    private static async Task<JsonObject> Call(AgentSession s, string tool, string json, string kind = "ok")
    {
        var r = (JsonObject)await s.CallAsync(tool, Args(json));
        Assert.True((string?)r["kind"] == kind, r.ToJsonString());
        return r;
    }

    /// <summary>The drawing as JSON without the ID counters, which undo keeps so IDs are never reused.</summary>
    private static string Json(Workspace ws) =>
        System.Text.RegularExpressions.Regex.Replace(DrawingFile.ToJson(ws.Drawing), "\"last(Entity|Group|Layer)Id\": \\d+", "");

    private static List<Entity> Pick(Workspace ws, params int[] ids) => ids.Select(i => ws.Drawing.FindEntity(i)!).ToList();

    private static List<int> ExpandRefs(IEnumerable<string> refs) => refs.SelectMany(r => ReadTools.ExpandEntityItem(JsonValue.Create(r)!)).ToList();

    private static string[] Refs(JsonObject r, string key) => r[key]!.AsArray().Select(x => (string)x!).ToArray();

    private static string TempJsonFile(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, content);
        return path;
    }

    public static IEnumerable<object[]> Ops() => new[]
    {
        new object[] { "move", """{"dx":3,"dy":-2,"dz":0}""" },
        new object[] { "rotate", """{"center":[0,0,0],"degrees":30}""" },
        new object[] { "resize", """{"sx":2,"sy":0.5,"sz":1}""" },
        new object[] { "mirror", """{"a":[0,0,0],"b":[1,1,0]}""" },
        new object[] { "align", """{"x":{"point":"min","target":5},"y":{"point":"center","target":10}}""" },
        new object[] { "center", """{"of_points":false}""" },
        new object[] { "array", """{"count":3,"offset":[40,0,0],"scale":1}""" },
        new object[] { "polar_array", """{"center":[0,0,0],"count":3,"angles":[0,0,90]}""" },
        new object[] { "explode", "{}" },
        new object[] { "join", "{}" },
        new object[] { "offset", """{"distance":2}""" },
        new object[] { "open_offset", """{"distance":1}""" },
        new object[] { "union", "{}" },
        new object[] { "subtract", "{}" },
        new object[] { "intersect", "{}" },
        new object[] { "trim", """{"cutters":[3],"delete_inside":true}""" },
        new object[] { "fillet", """{"radius":2}""" },
        new object[] { "intersection_points", "{}" },
        new object[] { "break_at_intersections", "{}" },
        new object[] { "to_polylines", "{}" },
        new object[] { "to_region", "{}" },
        new object[] { "reverse", "{}" },
        new object[] { "clean", "{}" },
        new object[] { "arc_fit", """{"tolerance":0.01}""" },
        new object[] { "set_start_point", """{"point":[30,20,0]}""" },
        new object[] { "remove_overlaps", "{}" },
        new object[] { "apply_transform", "{}" },
        new object[] { "divide", """{"count":4}""" },
        new object[] { "step_around", """{"distance":5}""" },
        new object[] { "fill", """{"step":5,"offset_rows":true}""" },
        new object[] { "centers", "{}" },
    };

    /// <summary>Ops that leave this small drawing as it is (already baked, nothing to fit, clean or trim); only equality with the GUI is checked.</summary>
    private static readonly HashSet<string> NoDataEffect = new() { "apply_transform", "arc_fit", "clean", "open_offset", "trim" };

    private static void Gui(Workspace ws, string op, JsonObject p)
    {
        var e = Pick(ws, 1, 2);
        double N(string k, double d = 0) => p[k]?.GetValue<double>() ?? d;
        Point3 P(string k) => new(p[k]![0]!.GetValue<double>(), p[k]![1]!.GetValue<double>(), p[k]![2]?.GetValue<double>() ?? 0);
        switch (op)
        {
            case "move": EditCommands.Move(ws, e, N("dx"), N("dy"), N("dz")); break;
            case "rotate": EditCommands.Rotate(ws, e, P("center"), N("degrees")); break;
            case "resize": EditCommands.Resize(ws, e, N("sx"), N("sy"), N("sz")); break;
            case "mirror": EditCommands.Mirror(ws, e, P("a"), P("b")); break;
            case "align": EditCommands.Align(ws, e, (AlignPoint.Min, 5), (AlignPoint.Center, 10), (AlignPoint.None, 0)); break;
            case "center": EditCommands.Center(ws, e, false); break;
            case "array": EditCommands.ArrayCopy(ws, e, 3, P("offset")); break;
            case "polar_array": EditCommands.PolarArray(ws, e, P("center"), 3, P("angles")); break;
            case "explode": EditCommands.Explode(ws, e); break;
            case "join": EditCommands.Join(ws, e, ws.Tolerance); break;
            case "offset": EditCommands.Offset(ws, e, N("distance")); break;
            case "open_offset": EditCommands.OpenOffset(ws, e, N("distance")); break;
            case "union": EditCommands.Union(ws, e); break;
            case "subtract": EditCommands.Subtract(ws, e); break;
            case "intersect": EditCommands.Intersect(ws, e); break;
            case "trim": EditCommands.Trim(ws, e, Pick(ws, 3), true); break;
            case "fillet": EditCommands.Fillet(ws, e, N("radius")); break;
            case "intersection_points": EditCommands.IntersectionPoints(ws, e); break;
            case "break_at_intersections": EditCommands.BreakAtIntersections(ws, e); break;
            case "to_polylines": EditCommands.ToPolylines(ws, e); break;
            case "to_region": EditCommands.ToRegion(ws, e); break;
            case "reverse": EditCommands.Reverse(ws, e); break;
            case "clean": EditCommands.Clean(ws, e); break;
            case "arc_fit": EditCommands.ArcFit(ws, e, N("tolerance")); break;
            case "set_start_point": EditCommands.SetStartPoint(ws, e, P("point")); break;
            case "remove_overlaps": EditCommands.RemoveOverlaps(ws, e); break;
            case "apply_transform": EditCommands.ApplyTransformations(ws, e); break;
            case "divide": PointCommands.Divide(ws, e, 4); break;
            case "step_around": PointCommands.StepAround(ws, e, N("distance")); break;
            case "fill": PointCommands.Fill(ws, e, N("step"), true); break;
            case "centers": PointCommands.Centers(ws, e); break;
            default: throw new ArgumentException(op);
        }
    }

    [Theory]
    [MemberData(nameof(Ops))]
    public async Task EditEntities_EqualsGuiCommandAndUndoesInOneStep(string op, string p)
    {
        var gui = Doc();
        Gui(gui, op, Args(p));
        var ws = Doc();
        var original = Json(ws);
        var s = Session(ws);
        await Call(s, "edit_entities", $$"""{"op":"{{op}}","ids":[1,2],"params":{{p}}}""");
        Assert.Equal(Json(gui), Json(ws));
        if (!NoDataEffect.Contains(op))
        {
            Assert.NotEqual(original, Json(ws));
            Assert.Equal("Agent: edit_entities", ws.Undo.NextUndoName);
        }
        ws.UndoLast();
        Assert.Equal(original, Json(ws));
    }

    [Fact]
    public async Task EditEntities_ReportsCreatedAndRemovedIds()
    {
        var ws = Doc();
        var r = await Call(Session(ws), "edit_entities", """{"op":"explode","ids":[1]}""");
        Assert.Equal(new[] { "entity:1" }, Refs(r, "removed"));
        Assert.Equal(new[] { "entity:4..7" }, Refs(r, "created"));
    }

    [Fact]
    public async Task EditEntities_UnknownOpOrIdIsAnError()
    {
        var s = Session(Doc());
        await Call(s, "edit_entities", """{"op":"nope","ids":[1]}""", "error");
        await Call(s, "edit_entities", """{"op":"reverse","ids":[99]}""", "error");
    }

    [Fact]
    public async Task CreateEntities_AddsSeveralInOneUndoStepToTheChosenLayer()
    {
        var ws = Doc();
        var top = ws.Drawing.AddLayer("Top");
        var s = Session(ws);
        var r = await Call(s, "create_entities", $$"""
            {"layer":"layer:{{top.Id}}","entities":[
              {"type":"Circle","center":[1,2,0],"diameter":5},
              {"type":"Polyline","closed":true,"points":[[0,0,0,0],[10,0,0,0],[10,5,0,0]]}]}
            """);
        Assert.Equal(2, r["created"]!.AsArray().Count);
        Assert.Equal(2, top.EntityCount);
        ws.UndoLast();
        Assert.Equal(0, top.EntityCount);
    }

    [Fact]
    public async Task EditEntities_Move_ReturnsBboxAffectedAndCount()
    {
        var ws = RectDoc();
        var r = await Call(Session(ws), "edit_entities", """{"op":"move","ids":[1],"params":{"dx":5}}""");
        Assert.Equal(new double[] { 5, 0, 0, 15, 10, 0 }, r["bbox"]!.AsArray().Select(v => (double)v!).ToArray());
        Assert.Equal(1, (int)r["affected_count"]!);
        Assert.Contains(r["affected"]!.AsArray(), e => (string?)e!["ref"] == "entity:1");
        Assert.Equal("Rectangle", (string?)r["affected"]![0]!["type"]);
    }

    [Fact]
    public async Task CreateEntities_TwentyFive_ReturnsTwentyAffectedAndFullBbox()
    {
        var ws = new Workspace();
        var entities = string.Join(",", Enumerable.Range(0, 25).Select(i => $"{{\"type\":\"Circle\",\"center\":[{i * 10},0,0],\"diameter\":10}}"));
        var r = await Call(Session(ws), "create_entities", $$"""{"entities":[{{entities}}]}""");
        Assert.Equal(new[] { "entity:1..25" }, Refs(r, "created"));
        Assert.Equal(20, r["affected"]!.AsArray().Count);
        Assert.Equal(25, (int)r["affected_count"]!);
        var bbox = r["bbox"]!.AsArray().Select(v => (double)v!).ToArray();
        Assert.Equal(-5, bbox[0], 6);
        Assert.True(Math.Abs(bbox[1] + 5) < 0.02);
        Assert.Equal(0, bbox[2], 6);
        Assert.Equal(245, bbox[3], 6);
        Assert.True(Math.Abs(bbox[4] - 5) < 0.02);
        Assert.Equal(0, bbox[5], 6);
    }

    [Fact]
    public async Task SetProperties_EntityReturnsNewBbox_MopOnlyOmitsAffectedFields()
    {
        var ws = RectDoc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = Session(ws);
        var r = await Call(s, "set_properties", """{"ref":"entity:1","properties":{"Width":44}}""");
        Assert.Equal(new double[] { 0, 0, 0, 44, 10, 0 }, r["bbox"]!.AsArray().Select(v => (double)v!).ToArray());
        Assert.Equal(1, (int)r["affected_count"]!);
        Assert.Equal("entity:1", (string?)r["affected"]![0]!["ref"]);
        var m = await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"Name":"Outer"}}""");
        Assert.False(m.ContainsKey("bbox"));
        Assert.False(m.ContainsKey("affected"));
        Assert.False(m.ContainsKey("affected_count"));
    }

    [Fact]
    public async Task Organize_ReturnsRefsMembersMovedAndActive()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = Session(ws);
        var layer = await Call(s, "organize", """{"op":"create_layer","params":{"name":"Cuts"}}""");
        var lref = (string)layer["ref"]!;
        Assert.StartsWith("layer:", lref);
        var renamed = await Call(s, "organize", $$$"""{"op":"rename","params":{"ref":"{{{lref}}}","name":"Renamed"}}""");
        Assert.Equal(lref, (string)renamed["ref"]!);
        Assert.Equal("Renamed", (string)renamed["name"]!);
        var active = await Call(s, "organize", $$$"""{"op":"set_active_layer","params":{"layer":"{{{lref}}}"}}""");
        Assert.Equal(lref, (string)active["active_layer"]!);
        var moved = await Call(s, "organize", $$$"""{"op":"move_to_layer","params":{"ids":[1,2],"layer":"{{{lref}}}"}}""");
        Assert.Equal(lref, (string)moved["layer"]!);
        Assert.Equal(new[] { "entity:1", "entity:2" }, moved["moved"]!.AsArray().Select(x => (string)x!).ToArray());
        var group = await Call(s, "organize", """{"op":"group","params":{"ids":[1,2]}}""");
        Assert.StartsWith("group:", (string)group["ref"]!);
        Assert.Equal(new[] { "entity:1", "entity:2" }, group["members"]!.AsArray().Select(x => (string)x!).ToArray());
        var ungrouped = await Call(s, "organize", """{"op":"ungroup","params":{"ids":[1]}}""");
        Assert.Equal(new[] { (string)group["ref"]! }, ungrouped["ungrouped"]!.AsArray().Select(x => (string)x!).ToArray());
        var part = await Call(s, "organize", """{"op":"create_part"}""");
        var pref = (string)part["ref"]!;
        Assert.StartsWith("part:", pref);
        var activePart = await Call(s, "organize", $$$"""{"op":"set_active_part","params":{"part":"{{{pref}}}"}}""");
        Assert.Equal(pref, (string)activePart["active_part"]!);
        var part2 = await Call(s, "organize", """{"op":"create_part"}""");
        var pref2 = (string)part2["ref"]!;
        var movedMop = await Call(s, "organize", $$$"""{"op":"move_mop","params":{"mop":"mop:{{{mop.Id}}}","part":"{{{pref2}}}","index":0}}""");
        Assert.Equal($"mop:{mop.Id}", (string)movedMop["mop"]!);
        Assert.Equal(pref2, (string)movedMop["part"]!);
        Assert.Equal(0, (int)movedMop["index"]!);
    }

    [Fact]
    public async Task CreateEntities_RejectsScriptsAndBadInput()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "create_entities", """{"entities":[{"type":"Script","script":"x"}]}""", "blocked");
        await Call(s, "create_entities", """{"entities":[{"type":"Teapot"}]}""", "error");
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task CreateEntities_BadPolylinePoint_ReportsIndexTypeAndExpectedForm_AndCreatesNothing()
    {
        var ws = Doc();
        var s = Session(ws);
        var r = await Call(s, "create_entities", """{"entities":[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Polyline","closed":true,"points":[[0,0,0,0,0],[10,0,0],[10,10,0]]}]}""", "error");
        var message = (string?)r["message"];
        Assert.StartsWith("entities[1] (Polyline): ", message);
        Assert.Contains("[x,y,z,bulge]", message);
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task CreateEntities_TwoElementPoints_AcceptedWithFullBbox()
    {
        var ws = new Workspace();
        var r = await Call(Session(ws), "create_entities", """{"entities":[{"type":"Line","points":[[0,0],[10,5]]},{"type":"Polyline","closed":true,"points":[[0,0],[10,0],[10,10]]}]}""");
        Assert.Equal(new double[] { 0, 0, 0, 10, 10, 0 }, r["bbox"]!.AsArray().Select(v => (double)v!).ToArray());
    }

    [Fact]
    public async Task CreateEntities_CreatedFollowsInputOrder()
    {
        var ws = Doc();
        ws.Drawing.RemoveEntity(ws.Drawing.FindEntity(2)!);
        var r = await Call(Session(ws), "create_entities", """{"entities":[{"type":"Circle","center":[0,0],"diameter":10},{"type":"Line","points":[[0,0],[1,1]]},{"type":"Text","text":"Hi","location":[0,0],"height":5},{"type":"Rectangle","lowerLeft":[0,0],"width":20,"height":10},{"type":"Polyline","closed":true,"points":[[0,0],[10,0],[10,5]]}]}""");
        var created = ExpandRefs(Refs(r, "created"));
        var types = new[] { "Circle", "Line", "Text", "Rectangle", "Polyline" };
        Assert.Equal(types.Length, created.Count);
        for (var i = 0; i < types.Length; i++)
            Assert.Equal(types[i], ws.Drawing.FindEntity(created[i])!.TypeName);
    }

    [Fact]
    public async Task CreateEntities_MissingType_ReportsIndexAndNoType_AndCreatesNothing()
    {
        var ws = Doc();
        var s = Session(ws);
        var r = await Call(s, "create_entities", """{"entities":[{"center":[0,0,0],"diameter":10}]}""", "error");
        Assert.StartsWith("entities[0] (no type): ", (string?)r["message"]);
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task CreateEntities_FromPath_CreatesThree()
    {
        var path = TempJsonFile("""[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Line","points":[[0,0],[10,5]]},{"type":"Rectangle","lowerLeft":[0,0],"width":20,"height":10}]""");
        try
        {
            var ws = new Workspace();
            var r = await Call(Session(ws), "create_entities", JsonSerializer.Serialize(new { path }));
            Assert.Equal(new[] { "entity:1..3" }, Refs(r, "created"));
            Assert.Equal(6, r["bbox"]!.AsArray().Count);
            Assert.Equal(3, (int)r["affected_count"]!);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CreateEntities_FromPath_BadPolylinePoint_CreatesNothing()
    {
        var path = TempJsonFile("""[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Circle","center":[20,0,0],"diameter":10},{"type":"Polyline","closed":true,"points":[[0,0,0,0,0],[10,0,0],[10,10,0]]}]""");
        try
        {
            var ws = Doc();
            var r = await Call(Session(ws), "create_entities", JsonSerializer.Serialize(new { path }), "error");
            Assert.StartsWith("entities[2] (Polyline):", (string?)r["message"]);
            Assert.Equal(3, ws.Drawing.AllEntities.Count());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CreateEntities_FromPath_ScriptIsBlockedAndCreatesNothing()
    {
        var path = TempJsonFile("""[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Script","script":"x"}]""");
        try
        {
            var ws = Doc();
            await Call(Session(ws), "create_entities", JsonSerializer.Serialize(new { path }), "blocked");
            Assert.Equal(3, ws.Drawing.AllEntities.Count());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CreateEntities_FromPath_HonorsLayer()
    {
        var path = TempJsonFile("""[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Circle","center":[20,0,0],"diameter":10}]""");
        try
        {
            var ws = Doc();
            var top = ws.Drawing.AddLayer("Top");
            await Call(Session(ws), "create_entities", JsonSerializer.Serialize(new { path, layer = $"layer:{top.Id}" }));
            Assert.Equal(2, top.EntityCount);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CreateEntities_BothEntitiesAndPathAndNeither_AreErrors()
    {
        var path = TempJsonFile("[]");
        try
        {
            var ws = Doc();
            var s = Session(ws);
            var both = await Call(s, "create_entities", JsonSerializer.Serialize(new { path, entities = Array.Empty<object>() }), "error");
            Assert.Equal("Give exactly one of entities and path.", (string?)both["message"]);
            var neither = await Call(s, "create_entities", "{}", "error");
            Assert.Equal("Give exactly one of entities and path.", (string?)neither["message"]);
            Assert.Equal(3, ws.Drawing.AllEntities.Count());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CreateEntities_FromPath_MissingFileInvalidJsonAndRootObject()
    {
        var ws = Doc();
        var s = Session(ws);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var r1 = await Call(s, "create_entities", JsonSerializer.Serialize(new { path = missing }), "error");
        Assert.Equal($"No file {missing}.", (string?)r1["message"]);
        var invalid = TempJsonFile("{not json");
        try
        {
            var r2 = await Call(s, "create_entities", JsonSerializer.Serialize(new { path = invalid }), "error");
            Assert.StartsWith($"Invalid JSON in {invalid}:", (string?)r2["message"]);
        }
        finally { File.Delete(invalid); }
        var rootObject = TempJsonFile("""{"type":"Circle"}""");
        try
        {
            var r3 = await Call(s, "create_entities", JsonSerializer.Serialize(new { path = rootObject }), "error");
            Assert.Equal($"{rootObject} must contain a JSON array of entity objects.", (string?)r3["message"]);
        }
        finally { File.Delete(rootObject); }
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public void CreateEntities_Schema_PathIsStringAndEntitiesNotRequired()
    {
        var s = Session(new Workspace());
        var tool = s.ListTools().Select(t => t!.AsObject()).Single(t => (string?)t["name"] == "create_entities");
        var schema = tool["inputSchema"]!.AsObject();
        var required = schema["required"]?.AsArray().Select(v => (string)v!).ToList() ?? new List<string>();
        Assert.DoesNotContain("entities", required);
        Assert.Equal("string", (string?)schema["properties"]!["path"]!["type"]);
    }

    [Fact]
    public async Task SetProperties_UsesGridSettersForEntitiesLayersAndMops()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 30, Height = 20 });
        var s = Session(ws);
        var r = await Call(s, "set_properties", """{"ref":"entity:4","properties":{"Width":44,"Corner Radius":3}}""");
        Assert.Equal(44, ((RectangleEntity)ws.Drawing.FindEntity(4)!).Width);
        Assert.Equal("30", (string?)r["changed"]![0]!["previous"]);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"TargetDepth":2.5,"Name":"Outer"}}""");
        Assert.Equal("Outer", mop.Name);
        var gui = Doc();
        var guiMop = gui.AddMop(MopType.Profile, new[] { gui.Drawing.FindEntity(1)! });
        PropertyRows.For(gui, guiMop).First(x => x.Name == "Target Depth").Set!("2.5");
        Assert.Equal(PropertyRows.For(gui, guiMop).First(x => x.Name == "Target Depth").Get(), PropertyRows.For(ws, mop).First(x => x.Name == "Target Depth").Get());
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"TargetDepth":null}}""");
        Assert.False(PropertyRows.For(ws, mop).First(x => x.Name == "Target Depth").IsOwn!());
    }

    [Fact]
    public async Task SetProperties_BlockedReadonlyAndUnknownChangeNothing()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = Session(ws);
        var before = Json(ws);
        foreach (var name in new[] { "CustomMopHeader", "Custom Mop Footer", "CustomScript", "custom_mop_header", "CUSTOM MOP HEADER" })
            await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"Name":"X","{{{name}}}":"G1 X0"}}""", "blocked");
        await Call(s, "set_properties", """{"ref":"machining","properties":{"CustomFileHeader":"M3"}}""", "blocked");
        await Call(s, "set_properties", """{"ref":"machining","properties":{"PostProcessorMacros":"x"}}""", "blocked");
        await Call(s, "set_properties", """{"ref":"document","properties":{"Script":"x"}}""", "blocked");
        await Call(s, "set_properties", """{"ref":"entity:1","properties":{"ID":9}}""", "error");
        await Call(s, "set_properties", """{"ref":"entity:1","properties":{"Bogus":1}}""", "error");
        Assert.Equal(before, Json(ws));
        Assert.NotEqual("X", mop.Name);
    }

    [Fact]
    public async Task SetProperties_LibraryItemReturnsPreviousValue()
    {
        var ws = Doc();
        var lib = ws.AddToolLibrary("Mine");
        var tool = LibraryRows.AddTool(ws, lib);
        var s = Session(ws);
        var r = await Call(s, "set_properties", $$$"""{"ref":"tool:Mine/{{{tool.Index}}}","properties":{"Name":"Endmill"}}""");
        Assert.Equal("Endmill", tool.Name);
        Assert.NotNull((string?)r["changed"]![0]!["previous"]);
    }

    [Fact]
    public async Task Organize_MatchesGuiCommands()
    {
        var ws = Doc();
        var s = Session(ws);
        var layer = await Call(s, "organize", """{"op":"create_layer","params":{"name":"Cuts"}}""");
        var lref = (string)layer["ref"]!;
        await Call(s, "organize", $$$"""{"op":"move_to_layer","params":{"ids":[1,2],"layer":"{{{lref}}}"}}""");
        Assert.Equal(2, ws.Drawing.Layers.First(l => $"layer:{l.Id}" == lref).EntityCount);
        var g = await Call(s, "organize", """{"op":"group","params":{"ids":[1,2]}}""");
        Assert.NotEqual(0, ws.Drawing.FindEntity(1)!.GroupId);
        await Call(s, "organize", """{"op":"ungroup","params":{"ids":[1]}}""");
        Assert.Equal(0, ws.Drawing.FindEntity(1)!.GroupId);
        var part = await Call(s, "organize", """{"op":"create_part"}""");
        Assert.Equal((string)part["ref"]!, $"part:{ws.Drawing.Machining.ActivePart!.Id}");
        await Call(s, "organize", $$$"""{"op":"rename","params":{"ref":"{{{lref}}}","name":"Renamed"}}""");
        Assert.Contains(ws.Drawing.Layers, l => l.Name == "Renamed");
        await Call(s, "organize", """{"op":"group","params":{"ids":[1]}}""", "error");
        Assert.NotNull(g);
    }

    [Fact]
    public async Task Delete_RemovesEntitiesMopsAndLayersInOneStep()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = Session(ws);
        var before = Json(ws);
        var r = await Call(s, "delete", $$"""{"refs":["entity:2","mop:{{mop.Id}}"]}""");
        Assert.Equal("entity:2", (string?)r["removed"]![0]);
        Assert.Empty(ws.Drawing.Machining.AllMops);
        await Call(s, "delete", """{"refs":["group:1"]}""", "error");
        ws.UndoLast();
        Assert.Equal(before, Json(ws));
    }

    [Fact]
    public async Task ImportFile_AddsDxfAndMeshAndRefusesGcode()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var dxf = Path.Combine(dir, "a.dxf");
        File.WriteAllText(dxf, DxfWriter.Write(Doc().Drawing, 0.01));
        var stl = Path.Combine(dir, "a.stl");
        File.WriteAllText(stl, "solid t\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid t\n");
        var nc = Path.Combine(dir, "a.nc");
        File.WriteAllText(nc, "G0 X0 Y0\n");
        var ws = new Workspace();
        var s = Session(ws);
        var r = await Call(s, "import_file", JsonSerializer.Serialize(new { path = dxf }));
        Assert.Equal(new[] { "entity:1..3" }, Refs(r, "created"));
        await Call(s, "import_file", JsonSerializer.Serialize(new { path = stl }));
        Assert.Equal(4, ws.Drawing.AllEntities.Count());
        await Call(s, "import_file", JsonSerializer.Serialize(new { path = nc }), "blocked");
        await Call(s, "import_file", JsonSerializer.Serialize(new { path = Path.Combine(dir, "missing.dxf") }), "error");
        ws.UndoLast();
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task Show_SelectsEntitiesAndZooms()
    {
        var ws = Doc();
        var zoomed = new List<Entity>();
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s, zoomed.AddRange);
        var r = await Call(s, "show", """{"ids":[2]}""");
        Assert.Equal("entity:2", (string?)r["selected"]![0]);
        Assert.Equal(new[] { 2 }, ws.Selection.Select(e => e.Id));
        Assert.Single(zoomed);
        await Call(s, "show", "{}");
        Assert.Empty(ws.Selection);
    }

    [Fact]
    public async Task SetProperties_NormalizedSpellingsAndSuggestion()
    {
        var ws = Doc();
        ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 30, Height = 20 });
        var s = Session(ws);
        await Call(s, "set_properties", """{"ref":"entity:2","properties":{"diameter":12}}""");
        Assert.Equal(12, ((CircleEntity)ws.Drawing.FindEntity(2)!).Diameter);
        await Call(s, "set_properties", """{"ref":"entity:4","properties":{"lower_left":[1,2,0]}}""");
        Assert.Equal(new Point3(1, 2, 0), ((RectangleEntity)ws.Drawing.FindEntity(4)!).LowerLeft);
        var r = await Call(s, "set_properties", """{"ref":"entity:2","properties":{"Diamter":3}}""", "error");
        Assert.Contains("Diameter", (string?)r["message"]);
    }

    [Fact]
    public async Task SetProperties_MopSourcesAcceptReferences()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var group = GroupCommands.Group(ws, Pick(ws, 1, 2))!;
        var s = Session(ws);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":"entity:2"}}""");
        Assert.Equal(new[] { 2 }, mop.PrimitiveIds);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":["entity:2",3]}}""");
        Assert.Equal(new[] { 2, 3 }, mop.PrimitiveIds);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"source_groups":["group:{{{group.Id}}}"]}}""");
        Assert.Equal(new[] { group.Id }, mop.GroupIds);
    }

    [Fact]
    public async Task SetProperties_MopToolAcceptsToolReferenceAndRejectsWrongLibrary()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var part = ws.Drawing.Machining.PartOf(mop)!;
        var ctx = ws.ContextFor(part, mop);
        var expected = ctx.ToolLibraryName(ws.Drawing.Units);
        var tool = ws.ToolsFor(ctx)!.Tools[0];
        var before = ctx.ToolNumber;
        var s = Session(ws);
        var wrong = await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"tool":"tool:Other/1"}}""", "error");
        Assert.Contains(expected, (string?)wrong["message"]);
        Assert.Equal(before, ws.ContextFor(part, mop).ToolNumber);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"tool":"tool:{{{expected}}}/{{{tool.Index}}}"}}""");
        Assert.Equal(tool.Index, ws.ContextFor(part, mop).ToolNumber);
    }

    [Fact]
    public async Task SetProperties_MopSourcesRejectWrongReferenceKind()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = Session(ws);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":["group:1"]}}""", "error");
        Assert.Equal(new[] { 1 }, mop.PrimitiveIds);
    }

    [Fact]
    public async Task CreateEntities_1032_SingleRange()
    {
        var ws = new Workspace();
        var entities = string.Join(",", Enumerable.Range(0, 1032).Select(i => $"{{\"type\":\"Circle\",\"center\":[{i},0,0],\"diameter\":10}}"));
        var r = await Call(Session(ws), "create_entities", $$"""{"entities":[{{entities}}]}""");
        var created = Refs(r, "created");
        var single = Assert.Single(created);
        Assert.Equal("entity:1..1032", single);
        var bounds = single["entity:".Length..].Split("..").Select(int.Parse).ToArray();
        Assert.Equal(1031, bounds[1] - bounds[0]);
        Assert.Empty(Refs(r, "removed"));
    }

    [Fact]
    public async Task CreateEntities_Two_SingleRefs()
    {
        var ws = new Workspace();
        var r = await Call(Session(ws), "create_entities", """{"entities":[{"type":"Circle","center":[0,0,0],"diameter":10},{"type":"Circle","center":[20,0,0],"diameter":10}]}""");
        Assert.Equal(new[] { "entity:1", "entity:2" }, Refs(r, "created"));
        Assert.Empty(Refs(r, "removed"));
    }

    [Fact]
    public async Task Delete_LayerWithThreeEntities_RemovedIsOneRange()
    {
        var ws = Doc();
        var layer = ws.Drawing.AddLayer("Cuts");
        for (var i = 0; i < 3; i++)
            ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(60 + i * 20, 0, 0), Diameter = 10 }, layer);
        var r = await Call(Session(ws), "delete", $$"""{"refs":["layer:{{layer.Id}}"]}""");
        Assert.Equal(new[] { "entity:4..6" }, Refs(r, "removed"));
        Assert.Empty(Refs(r, "created"));
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task Organize_RangeIds_MovedAndMembersAreRanges()
    {
        var ws = Doc();
        var s = Session(ws);
        var layer = await Call(s, "organize", """{"op":"create_layer","params":{"name":"Cuts"}}""");
        var lref = (string)layer["ref"]!;
        var moved = await Call(s, "organize", $$$"""{"op":"move_to_layer","params":{"ids":["entity:1..3"],"layer":"{{{lref}}}"}}""");
        Assert.Equal(new[] { "entity:1..3" }, Refs(moved, "moved"));
        var group = await Call(s, "organize", """{"op":"group","params":{"ids":["entity:1..3"]}}""");
        Assert.Equal(new[] { "entity:1..3" }, Refs(group, "members"));
    }

    [Fact]
    public async Task Delete_RangeRefs_RemovesAll()
    {
        var ws = Doc();
        var r = await Call(Session(ws), "delete", """{"refs":["entity:1..3"]}""");
        Assert.Equal(new[] { "entity:1..3" }, Refs(r, "removed"));
        Assert.Empty(Refs(r, "created"));
        Assert.Empty(ws.Drawing.AllEntities);
    }

    [Fact]
    public async Task Delete_RangeWithMissingId_ErrorsNamingItAndDeletesNothing()
    {
        var ws = Doc();
        var r = await Call(Session(ws), "delete", """{"refs":["entity:2..9"]}""", "error");
        Assert.Contains("No object entity:4.", (string?)r["message"] ?? "");
        Assert.Equal(3, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task EditEntities_RangeIds_MovesAll()
    {
        var ws = Doc();
        var r = await Call(Session(ws), "edit_entities", """{"op":"move","ids":["entity:1..3"],"params":{"dx":5}}""");
        Assert.Equal(3, (int)r["affected_count"]!);
        Assert.Equal(30, ((CircleEntity)ws.Drawing.FindEntity(2)!).Center.X);
    }

    [Fact]
    public async Task EditEntities_RangeWithMissingId_ErrorsNamingItAndMovesNothing()
    {
        var ws = Doc();
        var r = await Call(Session(ws), "edit_entities", """{"op":"move","ids":["entity:2..9"],"params":{"dx":5}}""", "error");
        Assert.Contains("No object entity:4.", (string?)r["message"] ?? "");
        Assert.Equal(25, ((CircleEntity)ws.Drawing.FindEntity(2)!).Center.X);
        Assert.Equal(-5, ((LineEntity)ws.Drawing.FindEntity(3)!).Points[0].X);
    }

    [Fact]
    public async Task SetProperties_MopSources_RangesExpandAndGetObjectWritesRange()
    {
        var ws = Doc();
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        ReadTools.Register(s);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":["entity:1..3"]}}""");
        Assert.Equal(new[] { 1, 2, 3 }, mop.PrimitiveIds);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":"entity:2..3"}}""");
        Assert.Equal(new[] { 2, 3 }, mop.PrimitiveIds);
        await Call(s, "set_properties", $$$"""{"ref":"mop:{{{mop.Id}}}","properties":{"sources":["entity:1..3"]}}""");
        var obj = await Call(s, "get_object", $$"""{"ref":"mop:{{mop.Id}}","detail":"medium"}""");
        Assert.Equal(new[] { "entity:1..3" }, Refs(obj, "sources"));
    }

    [Fact]
    public async Task Show_RangeIds_SelectedAndDocumentSelectionAreRanges()
    {
        var ws = Doc();
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        ReadTools.Register(s);
        var r = await Call(s, "show", """{"ids":["entity:1..3"]}""");
        Assert.Equal(new[] { "entity:1..3" }, Refs(r, "selected"));
        var doc = await Call(s, "get_document", "{}");
        Assert.Equal(new[] { "entity:1..3" }, Refs(doc, "selection"));
    }

    // WHAT: Every get_object full key that maps to a writable grid row (same mapping as set_properties:
    // CadTools.FindRow, not readonly, not blocked) written back with its own value succeeds.
    // HOW: Skipped are nested containers without a flat row (stock, nesting) and keys without a writable row
    // (ids, type, read-only, blocked, geometry-only).
    [Fact]
    public async Task SetProperties_RoundTripsGetObjectFullKeys()
    {
        var ws = Doc();
        ws.Drawing.AddEntity(new ArcEntity { Center = new Point3(1, 2, 0), Radius = 5, Start = 10, Sweep = 90 });
        ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 30, Height = 20, CornerRadius = 2 });
        var points = new PointListEntity();
        points.Points.AddRange(new[] { new Point3(1, 1, 0), new Point3(2, 2, 0) });
        ws.Drawing.AddEntity(points);
        var surface = new SurfaceEntity();
        surface.AddTriangle(new Point3(0, 0, 0), new Point3(1, 0, 0), new Point3(0, 1, 0));
        ws.Drawing.AddEntity(surface);
        ws.Drawing.AddEntity(new TextEntity { Text = "Hi", Font = "Arial", Height = 5, Location = new Point3(1, 2, 0) });
        var region = new RegionEntity();
        region.Outer.Points.AddRange(new[] { new PolyPoint(0, 0), new PolyPoint(10, 0), new PolyPoint(10, 10) });
        var hole = new Polyline { Closed = true };
        hole.Points.AddRange(new[] { new PolyPoint(2, 2), new PolyPoint(4, 2), new PolyPoint(4, 4) });
        region.Holes.Add(hole);
        ws.Drawing.AddEntity(region);
        var spline = new SplineEntity();
        spline.ControlPoints.AddRange(new[] { new Point3(0, 0, 0), new Point3(5, 5, 0), new Point3(10, 0, 0) });
        spline.Weights.AddRange(new[] { 1.0, 1.0, 1.0 });
        ws.Drawing.AddEntity(spline);
        ws.Drawing.AddEntity(new BitmapEntity { Source = "img.png", Position = new Point3(1, 2, 0), Width = 10, Height = 20 });
        var part = ws.Drawing.Machining.ActivePart!;
        part.MachiningOrigin = new Point3(3, 4, 0);
        var mop = ws.AddMop(MopType.Profile, new[] { ws.Drawing.FindEntity(1)! });
        mop.StartPoint = new Point3(1, 1, 0);
        var sourceGroup = GroupCommands.Group(ws, Pick(ws, 1, 2))!;
        mop.GroupIds.Add(sourceGroup.Id);
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        ReadTools.Register(s);
        var mopArgs = new JsonObject { ["ref"] = $"mop:{mop.Id}", ["properties"] = new JsonObject { ["Tool"] = 1.0 } };
        var toolResult = (JsonObject)await s.CallAsync("set_properties", mopArgs);
        Assert.True((string?)toolResult["kind"] == "ok", toolResult.ToJsonString());
        var seen = new HashSet<string>();
        var targets = new List<(string, object)>();
        foreach (var e in ws.Drawing.AllEntities) targets.Add(("entity:" + e.Id, e));
        var layer = ws.Drawing.Layers.First();
        targets.Add(("layer:" + layer.Id, layer));
        targets.Add(("part:" + part.Id, part));
        targets.Add(("machining", ws.Drawing.Machining));
        targets.Add(("document", ws.Drawing));
        targets.Add(("mop:" + mop.Id, mop));
        foreach (var (reference, node) in targets) await RoundTripKeys(s, ws, reference, node, seen);
        foreach (var aliasKey in new[] { "color", "units", "source", "origin", "ToolNumber", "sources", "source_groups", "tool" })
            Assert.Contains(aliasKey, seen);
    }

    private static async Task RoundTripKeys(AgentSession s, Workspace ws, string reference, object node, HashSet<string> seen)
    {
        var full = await Call(s, "get_object", JsonSerializer.Serialize(new { @ref = reference, detail = "full" }));
        var rows = PropertyRows.For(ws, node);
        var props = new JsonObject();
        void Consider(string key, JsonNode? value)
        {
            if (value is null or JsonObject) return;
            var row = CadTools.FindRow(rows, key);
            if (row is null || row.IsReadonly || AgentPolicy.IsBlocked(key)) return;
            props[key] = value.DeepClone();
            seen.Add(key);
        }
        foreach (var (key, value) in full) Consider(key, value);
        if (node is Mop && full["properties"] is JsonObject mopProps)
            foreach (var (key, entry) in mopProps) Consider(key, entry?["value"]);
        if (props.Count == 0) return;
        var parsed = (JsonObject)JsonNode.Parse(props.ToJsonString())!;
        var args = new JsonObject { ["ref"] = reference, ["properties"] = parsed };
        var r = (JsonObject)await s.CallAsync("set_properties", args);
        Assert.True((string?)r["kind"] == "ok", reference + ": " + r.ToJsonString());
    }
}
