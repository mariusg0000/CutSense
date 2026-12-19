// WHAT: Tests of the agent CAM tools (platform-agent-mcp.md, "CAM tools, libraries and post"): create_mop,
// tabs, generate_toolpaths, post, manage_library and undo_agent_step match the GUI commands, are one undo
// step, reject blocked properties and never put gcode into a result.
// HOW: The tools run through AgentSession on a workspace with a fixed clock; the GUI side is the Workspace
// command or the file produced by Workspace.ProduceGcode on the same workspace.
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentCamToolsTests
{
    private static Workspace Doc()
    {
        var ws = new Workspace(null, () => new DateTime(2026, 1, 1));
        var rect = new PolylineEntity();
        rect.Shape.Closed = true;
        rect.Shape.Points.AddRange(new[] { new PolyPoint(0, 0), new PolyPoint(30, 0), new PolyPoint(30, 20), new PolyPoint(0, 20) });
        ws.Drawing.AddEntity(rect);
        ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(15, 10, 0), Diameter = 6 });
        return ws;
    }

    private static AgentSession Session(Workspace ws, Func<Task<string?>>? save = null)
    {
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        CamTools.Register(s, save);
        return s;
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, string json, string kind = "ok")
    {
        var r = (JsonObject)await s.CallAsync(tool, JsonNode.Parse(json)!.AsObject());
        Assert.True((string?)r["kind"] == kind, r.ToJsonString());
        return r;
    }

    private static string Json(Workspace ws) =>
        System.Text.RegularExpressions.Regex.Replace(DrawingFile.ToJson(ws.Drawing), "\"last(Entity|Group|Layer|Part|Mop)Id\": \\d+", "");

    private static string Temp() => Directory.CreateTempSubdirectory("cutsense-agent").FullName;

    [Fact]
    public async Task CreateMop_MatchesGuiCommand_InOneUndoStep()
    {
        var gui = Doc();
        gui.AddMop(MopType.Profile, new[] { gui.Drawing.FindEntity(1)! });
        var ws = Doc();
        var s = Session(ws);
        var r = await Call(s, "create_mop", """{"type":"Profile","sources":[1]}""");
        Assert.Equal(Json(gui), Json(ws));
        Assert.StartsWith("mop:", (string)r["ref"]!);
        Assert.Equal("Agent: create_mop", ws.Undo.NextUndoName);
        ws.UndoLast();
        Assert.Empty(ws.Drawing.Machining.AllMops);
    }

    [Fact]
    public async Task CreateMop_RangeSources()
    {
        var ws = Doc();
        ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(30, 10, 0), Diameter = 6 });
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":["entity:1..3"]}""");
        var mop = ws.Drawing.Machining.AllMops.Single();
        Assert.Equal(new[] { 1, 2, 3 }, mop.PrimitiveIds);
    }

    [Fact]
    public async Task CreateMop_AppliesPropertiesAndStyle()
    {
        var ws = Doc();
        var s = Session(ws);
        var r = await Call(s, "create_mop", """{"type":"Pocket","sources":[1],"properties":{"Cut Feedrate":123}}""");
        var mop = ws.Drawing.Machining.AllMops.Single();
        Assert.Equal(123.0, ws.ContextFor(ws.Drawing.Machining.Parts[0], mop).GetDouble(MopProp.CutFeedrate));
        Assert.Equal($"mop:{mop.Id}", (string)r["ref"]!);
    }

    [Fact]
    public async Task CreateMop_NcFileAndBlockedPropertyAreBlocked_ChangingNothing()
    {
        var ws = Doc();
        var s = Session(ws);
        var before = Json(ws);
        await Call(s, "create_mop", """{"type":"NcFile","sources":[]}""", "blocked");
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"Custom MOP Header":"G1 X1"}}""", "blocked");
        Assert.Equal(before, Json(ws));
        Assert.False(ws.Undo.CanUndo);
    }

    [Fact]
    public async Task CreateMop_NormalizedPropertySpelling()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"target_depth":-3}}""");
        var mop = ws.Drawing.Machining.AllMops.Single();
        Assert.Equal(-3.0, ws.ContextFor(ws.Drawing.Machining.Parts[0], mop).GetDouble(MopProp.TargetDepth));
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"custom_mop_header":"x"}}""", "blocked");
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"CUSTOM-MOP-HEADER":"x"}}""", "blocked");
    }

    [Fact]
    public async Task Tabs_MatchGuiCommands()
    {
        var gui = Doc();
        var gm = gui.AddMop(MopType.Profile, new[] { gui.Drawing.FindEntity(1)! });
        TabCommands.Add(gui, gm, new Point3(10, 0, 0));
        var ws = Doc();
        var s = Session(ws);
        var r = await Call(s, "create_mop", """{"type":"Profile","sources":[1]}""");
        var mop = (string)r["ref"]!;
        var added = await Call(s, "tabs", $$$"""{"op":"add","mop":"{{{mop}}}","point":[10,0,0]}""");
        Assert.Equal(1, (int)added["tabs"]!);
        var tabPoints = added["tab_points"]!.AsArray();
        Assert.Single(tabPoints);
        var tabPoint = tabPoints[0]!.AsArray();
        Assert.True(Math.Abs((double)tabPoint[0]! - 10) < 0.01);
        Assert.True(Math.Abs((double)tabPoint[1]!) < 0.01);
        Assert.True(Math.Abs((double)tabPoint[2]!) < 0.01);
        Assert.Equal(Json(gui), Json(ws));
        await Call(s, "tabs", $$$"""{"op":"remove","mop":"{{{mop}}}","point":[11,1,0]}""");
        Assert.Empty(ws.Drawing.Machining.AllMops.Single().TabPoints);
        await Call(s, "tabs", $$$"""{"op":"autocalc","mop":"{{{mop}}}"}""");
        await Call(s, "tabs", $$$"""{"op":"add","mop":"{{{mop}}}"}""", "error");
    }

    [Fact]
    public async Task GenerateToolpaths_StoresToolpaths_WithoutUndoStep()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"Tool":1}}""");
        var undo = ws.Undo.NextUndoName;
        var r = await Call(s, "generate_toolpaths", "{}");
        var mop = ws.Drawing.Machining.AllMops.Single();
        Assert.NotEmpty(ws.Toolpaths[mop].Moves);
        var item = (JsonObject)r["mops"]![0]!;
        Assert.Equal($"mop:{mop.Id}", (string)item["ref"]!);
        Assert.Contains("toolpath length", (string)item["statistics"]!);
        var metrics = item["metrics"]!.AsObject();
        Assert.True((double)metrics["cut_length"]! > 0);
        Assert.Equal(6, metrics["bbox"]!.AsArray().Count);
        Assert.True((int)metrics["move_count"]! > 0);
        Assert.Equal((double)metrics["time"]!["cut"]! + (double)metrics["time"]!["rapid"]!, (double)metrics["time"]!["total"]!, 5);
        Assert.Equal(undo, ws.Undo.NextUndoName);
        await Call(s, "generate_toolpaths", $$$"""{"ref":"mop:{{{mop.Id}}}"}""");
    }

    [Fact]
    public async Task GenerateToolpaths_IsCancelledByUserEdit()
    {
        var ws = Doc();
        var s = Session(ws);
        for (var i = 0; i < 40; i++) await Call(s, "create_mop", """{"type":"Pocket","sources":[1]}""");
        var call = s.CallAsync("generate_toolpaths", new JsonObject());
        ws.Set("Name", () => ws.Drawing.Name, v => ws.Drawing.Name = v, "edited");
        var r = (JsonObject)await call;
        Assert.Equal("interrupted", (string)r["kind"]!);
        Assert.True(ws.Toolpaths.Count < 40);
    }

    [Fact]
    public async Task Post_WritesFileNextToDocument_ReturnsNoGcode()
    {
        var dir = Temp();
        var ws = Doc();
        ws.Save(Path.Combine(dir, "job.cts"));
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":[1]}""");
        var r = await Call(s, "post", "{}");
        var path = (string)r["path"]!;
        Assert.Equal(Path.Combine(dir, "job" + ws.Options.DefaultGcodeExtension), path);
        var text = File.ReadAllText(path);
        Assert.Equal(ws.ProduceGcode().Text, text);
        Assert.Equal(text.Count(c => c == '\n'), (int)r["lines"]!);
        Assert.DoesNotContain("G1", r.ToJsonString());
        Assert.DoesNotContain(text.Split('\n')[3], r.ToJsonString());
    }

    [Fact]
    public async Task Post_ReturnsMetricsFromGcode_WithoutGcodeText()
    {
        var dir = Temp();
        var ws = Doc();
        ws.Save(Path.Combine(dir, "job.cts"));
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":[1],"properties":{"TargetDepth":-3,"DepthIncrement":10}}""");
        var mop = ws.Drawing.Machining.AllMops.Single();
        var toolNumber = ws.ContextFor(ws.Drawing.Machining.PartOf(mop)!, mop).ToolNumber;
        Assert.True(toolNumber > 0);
        var r = await Call(s, "post", "{}");
        var metrics = r["metrics"]!.AsObject();
        Assert.Equal(-3, (double)metrics["min_z"]!, 6);
        Assert.Equal(-3, (double)metrics["bbox"]![2]!, 6);
        Assert.True((double)metrics["cut_length"]! > 0);
        Assert.True((double)metrics["rapid_length"]! >= 0);
        Assert.Contains(toolNumber, metrics["tools_used"]!.AsArray().Select(t => (int)t!));
        Assert.DoesNotContain("G1", r.ToJsonString());
        Assert.DoesNotContain("G0", r.ToJsonString());
    }

    [Fact]
    public async Task Post_UnsavedDocument_AsksForSavePath_AndCancelReturnsNotSaved()
    {
        var dir = Temp();
        var ws = Doc();
        var answer = (string?)null;
        var s = Session(ws, () => Task.FromResult(answer));
        await Call(s, "create_mop", """{"type":"Profile","sources":[1]}""");
        await Call(s, "post", "{}", "not_saved");
        Assert.Null(ws.FilePath);
        answer = Path.Combine(dir, "new.cts");
        var r = await Call(s, "post", "{}");
        Assert.Equal(answer, ws.FilePath);
        Assert.True(File.Exists((string)r["path"]!));
        Assert.Equal(dir, Path.GetDirectoryName((string)r["path"]!));
    }

    [Fact]
    public async Task ManageLibrary_CreateAddDuplicateDelete_ReturnPreviousContent()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "manage_library", """{"op":"create_library","params":{"kind":"tool","name":"Agent"}}""");
        var add = await Call(s, "manage_library", """{"op":"add_item","params":{"kind":"tool","library":"Agent"}}""");
        var tool = (string)add["ref"]!;
        await Call(s, "set_properties", $$$"""{"ref":"{{{tool}}}","properties":{"Diameter":6}}""");
        var dup = await Call(s, "manage_library", $$$"""{"op":"duplicate","params":{"ref":"{{{tool}}}"}}""");
        Assert.NotEqual(tool, (string)dup["ref"]!);
        Assert.Equal(2, ws.Libraries.Tools.Single(l => l.Name == "Agent").Tools.Count);
        var del = await Call(s, "manage_library", $$$"""{"op":"delete","params":{"ref":"{{{dup["ref"]}}}"}}""");
        Assert.Equal(6.0, (double)del["previous"]!["diameter"]!);
        await Call(s, "manage_library", """{"op":"create_library","params":{"kind":"preset","name":"S"}}""");
        await Call(s, "manage_library", """{"op":"add_item","params":{"kind":"preset","library":"S","name":"Rough"}}""");
        var copy = await Call(s, "manage_library", """{"op":"duplicate","params":{"ref":"preset_library:S"}}""");
        Assert.Single(ws.Libraries.Presets.Single(l => l.Name == "S copy").Presets);
        await Call(s, "manage_library", $$$"""{"op":"delete","params":{"ref":"{{{copy["ref"]}}}"}}""");
        Assert.DoesNotContain(ws.Libraries.Presets, l => l.Name == "S copy");
        await Call(s, "manage_library", """{"op":"delete","params":{"ref":"preset:S/"}}""", "error");
    }

    [Fact]
    public async Task ToolChangeText_IsBlocked()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "manage_library", """{"op":"create_library","params":{"kind":"tool","name":"Agent"}}""");
        await Call(s, "manage_library", """{"op":"add_item","params":{"kind":"tool","library":"Agent"}}""");
        await Call(s, "set_properties", """{"ref":"tool:Agent/1","properties":{"Tool Change":"M6"}}""", "blocked");
        Assert.Equal("", ws.Libraries.Tools.Single(l => l.Name == "Agent").Tools[0].ToolChange);
    }

    [Fact]
    public async Task UndoAgentStep_UndoesOnlyAgentSteps()
    {
        var ws = Doc();
        var s = Session(ws);
        await Call(s, "create_mop", """{"type":"Profile","sources":[1]}""");
        var r = await Call(s, "undo_agent_step", "{}");
        Assert.Equal("Agent: create_mop", (string)r["undone"]!);
        Assert.Empty(ws.Drawing.Machining.AllMops);
        ws.Set("Name", () => ws.Drawing.Name, v => ws.Drawing.Name = v, "edited");
        await Call(s, "undo_agent_step", "{}", "user_changes");
        await Call(s, "undo_agent_step", "{}", "error");
        Assert.Equal("edited", ws.Drawing.Name);
    }
}
