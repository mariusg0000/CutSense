// WHAT: Tests of the read-only `measure` and `validate` agent tools: geometry totals of entities
// and the MOP problems that block toolpath generation, checked without generating.
// HOW: Small documents (a closed rectangle, an open line, MOPs on them) driven through
// AgentSession with all tool families registered, as the app registers them. Each fixture is
// built completely (including toolpath generation and post-generation edits) before the session
// is created, so the session's first call adopts the state instead of reporting user changes.
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentCheckToolsTests
{
    private static PolylineEntity Rect(double width = 10, double height = 20)
    {
        var rect = new PolylineEntity();
        rect.Shape.Closed = true;
        rect.Shape.Points.AddRange(new[]
        {
            new PolyPoint(0, 0), new PolyPoint(width, 0), new PolyPoint(width, height), new PolyPoint(0, height),
        });
        return rect;
    }

    private static LineEntity Line()
    {
        var line = new LineEntity();
        line.Points.AddRange(new[] { new Point3(0, 0, 0), new Point3(10, 0, 0) });
        return line;
    }

    private static (Workspace Ws, AgentSession S) Setup(Action<Workspace> build)
    {
        var ws = new Workspace();
        build(ws);
        var s = new AgentSession(ws, w => w());
        ReadTools.Register(s);
        CadTools.Register(s);
        CamTools.Register(s);
        DescribeTool.Register(s);
        CheckTools.Register(s);
        return (ws, s);
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, JsonObject args)
    {
        var r = (JsonObject)await s.CallAsync(tool, args);
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        return r;
    }

    private static async Task<JsonObject> CallRaw(AgentSession s, string tool, JsonObject args) =>
        (JsonObject)await s.CallAsync(tool, args);

    private static JsonObject Ids(params int[] ids) =>
        new() { ["ids"] = new JsonArray(ids.Select(i => (JsonNode)i).ToArray()) };

    private static List<JsonObject> Issues(JsonObject validate) =>
        validate["issues"]!.AsArray().Select(i => i!.AsObject()).ToList();

    private static JsonObject IssueFor(JsonObject validate, string mopRef, string severity) =>
        Issues(validate).Single(i => (string?)i["ref"] == mopRef && (string?)i["severity"] == severity);

    // ------------------------------------------------------------------ measure

    [Fact]
    public async Task Measure_ClosedRectangle_Totals()
    {
        var rect = Rect();
        var (_, s) = Setup(ws => ws.Drawing.AddEntity(rect));
        var r = await Call(s, "measure", new JsonObject { ["ids"] = new JsonArray { $"entity:{rect.Id}" } });
        Assert.Equal(1, (int)r["count"]!);
        Assert.Equal(60, (double)r["length"]!);
        Assert.Equal(200, (double)r["area"]!);
        Assert.Equal(1, (int)r["closed_count"]!);
        Assert.Equal(0, (int)r["open_count"]!);
        Assert.Equal(new[] { 0.0, 0.0, 0.0, 10.0, 20.0, 0.0 }, r["bbox"]!.AsArray().Select(v => v!.GetValue<double>()));
        Assert.Equal(new[] { 10.0, 20.0, 0.0 }, r["size"]!.AsArray().Select(v => v!.GetValue<double>()));
        Assert.Equal(new[] { 5.0, 10.0, 0.0 }, r["center"]!.AsArray().Select(v => v!.GetValue<double>()));
        var items = r["entities"]!.AsArray();
        var item = Assert.Single(items)!.AsObject();
        Assert.Equal($"entity:{rect.Id}", (string?)item["ref"]);
        Assert.Equal(60, (double)item["length"]!);
        Assert.Equal(200, (double)item["area"]!);
        Assert.True((bool)item["closed"]!);
    }

    [Fact]
    public async Task Measure_OpenLine_LengthWithoutArea()
    {
        var line = Line();
        var (_, s) = Setup(ws => ws.Drawing.AddEntity(line));
        var r = await Call(s, "measure", Ids(line.Id));
        Assert.Equal(1, (int)r["count"]!);
        Assert.Equal(10, (double)r["length"]!);
        Assert.Equal(0, (double)r["area"]!);
        Assert.Equal(0, (int)r["closed_count"]!);
        Assert.Equal(1, (int)r["open_count"]!);
        Assert.False((bool)Assert.Single(r["entities"]!.AsArray())!.AsObject()["closed"]!);
    }

    [Fact]
    public async Task Measure_PointList_WithoutOutlines_CountsOpen()
    {
        var points = new PointListEntity();
        points.Points.AddRange(new[] { new Point3(0, 0, 0), new Point3(10, 0, 0) });
        var (_, s) = Setup(ws => ws.Drawing.AddEntity(points));
        var r = await Call(s, "measure", Ids(points.Id));
        Assert.Equal(0, (double)r["length"]!);
        Assert.Equal(0, (double)r["area"]!);
        Assert.Equal(0, (int)r["closed_count"]!);
        Assert.Equal(1, (int)r["open_count"]!);
        Assert.False((bool)Assert.Single(r["entities"]!.AsArray())!.AsObject()["closed"]!);
    }

    [Fact]
    public async Task Measure_RangeIds()
    {
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(Rect());
            ws.Drawing.AddEntity(Line());
        });
        var r = await Call(s, "measure", new JsonObject { ["ids"] = new JsonArray { "entity:1..2" } });
        Assert.Equal(2, (int)r["count"]!);
        Assert.Equal(70, (double)r["length"]!);
        Assert.Equal(200, (double)r["area"]!);
        Assert.Equal(2, r["entities"]!.AsArray().Count);
    }

    [Fact]
    public async Task Measure_TwentyIds_ListPresent_TwentyOneIds_NoList()
    {
        var rects = Enumerable.Range(0, 21).Select(_ => Rect()).ToList();
        var (_, s) = Setup(ws => rects.ForEach(r => ws.Drawing.AddEntity(r)));
        var twenty = await Call(s, "measure", Ids(rects.Take(20).Select(r => r.Id).ToArray()));
        Assert.Equal(20, (int)twenty["count"]!);
        Assert.Equal(20, twenty["entities"]!.AsArray().Count);
        var twentyOne = await Call(s, "measure", Ids(rects.Select(r => r.Id).ToArray()));
        Assert.Equal(21, (int)twentyOne["count"]!);
        Assert.Null(twentyOne["entities"]);
    }

    [Fact]
    public async Task Measure_UnknownId_IsError()
    {
        var (_, s) = Setup(_ => { });
        var r = await CallRaw(s, "measure", Ids(9999));
        Assert.Equal("error", (string?)r["kind"]);
        Assert.Contains("entity:9999", (string?)r["message"] ?? r.ToJsonString());
    }

    // ------------------------------------------------------------------ validate

    [Fact]
    public async Task Validate_PocketOnOpenLine_IsError()
    {
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            var line = Line();
            ws.Drawing.AddEntity(line);
            mop = ws.AddMop(MopType.Pocket, new[] { line });
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"mop:{mop!.Id}" });
        var issue = IssueFor(r, $"mop:{mop.Id}", "error");
        Assert.Contains("open", (string?)issue["message"]);
    }

    [Fact]
    public async Task Validate_DeletedSource_IsErrorMentioningMissingSource()
    {
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            var rect = Rect();
            ws.Drawing.AddEntity(rect);
            mop = ws.AddMop(MopType.Profile, new[] { rect });
            ws.DeleteEntities(new[] { rect });
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"mop:{mop!.Id}" });
        Assert.Contains(Issues(r), i => (string?)i["severity"] == "error"
            && ((string?)i["message"] ?? "").Contains("no longer exists"));
    }

    [Fact]
    public async Task Validate_ToolNotInLibrary_IsError()
    {
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            var rect = Rect();
            ws.Drawing.AddEntity(rect);
            mop = ws.AddMop(MopType.Profile, new[] { rect });
            mop.Properties.SetValue(MopProp.ToolNumber, 999);
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"mop:{mop!.Id}" });
        var issue = IssueFor(r, $"mop:{mop.Id}", "error");
        Assert.Contains("not in library", (string?)issue["message"]);
    }

    [Fact]
    public async Task Validate_CleanFixture_NoIssues()
    {
        var (_, s) = Setup(ws =>
        {
            var rect = Rect();
            ws.Drawing.AddEntity(rect);
            ws.AddMop(MopType.Profile, new[] { rect });
            ws.GenerateToolpaths();
        });
        var r = await Call(s, "validate", new JsonObject());
        Assert.Empty(Issues(r));
        Assert.Equal(0, (int)r["error_count"]!);
        Assert.Equal(0, (int)r["warning_count"]!);
    }

    [Fact]
    public async Task Validate_EnabledNeverGenerated_WarnsNoToolpath()
    {
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            var rect = Rect();
            ws.Drawing.AddEntity(rect);
            mop = ws.AddMop(MopType.Profile, new[] { rect });
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"mop:{mop!.Id}" });
        var issue = IssueFor(r, $"mop:{mop.Id}", "warning");
        Assert.Contains("no toolpath", (string?)issue["message"]);
    }

    [Fact]
    public async Task Validate_AfterSourceEdit_WarnsStaleToolpath()
    {
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            var rect = Rect();
            ws.Drawing.AddEntity(rect);
            mop = ws.AddMop(MopType.Profile, new[] { rect });
            ws.GenerateToolpaths();
            rect.Shape.Points[1] = new PolyPoint(12, 0); // edit of the source shape
            ws.Touch();
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"mop:{mop!.Id}" });
        var issue = IssueFor(r, $"mop:{mop.Id}", "warning");
        Assert.Contains("toolpath is stale", (string?)issue["message"]);
    }

    [Fact]
    public async Task Validate_PartRef_OnlyThatPartsMops()
    {
        Part? firstPart = null;
        Mop? firstMop = null, secondMop = null;
        var (_, s) = Setup(ws =>
        {
            var rect1 = Rect();
            ws.Drawing.AddEntity(rect1);
            firstMop = ws.AddMop(MopType.Profile, new[] { rect1 });
            firstPart = ws.Drawing.Machining.ActivePart;
            ws.Drawing.Machining.ActivePart = null; // the next MOP starts a new part
            var rect2 = Rect();
            ws.Drawing.AddEntity(rect2);
            secondMop = ws.AddMop(MopType.Profile, new[] { rect2 });
            secondMop.Properties.SetValue(MopProp.ToolNumber, 999);
        });
        var r = await Call(s, "validate", new JsonObject { ["ref"] = $"part:{firstPart!.Id}" });
        Assert.NotEmpty(Issues(r)); // ungenerated toolpath warning of the first part's MOP
        Assert.All(Issues(r), i => Assert.Equal($"mop:{firstMop!.Id}", (string?)i["ref"]));
        Assert.DoesNotContain(Issues(r), i => (string?)i["ref"] == $"mop:{secondMop!.Id}");
    }

    [Fact]
    public async Task Validate_UnknownRef_IsError()
    {
        var (_, s) = Setup(_ => { });
        var mop = await CallRaw(s, "validate", new JsonObject { ["ref"] = "mop:9999" });
        Assert.Equal("error", (string?)mop["kind"]);
        var part = await CallRaw(s, "validate", new JsonObject { ["ref"] = "part:9999" });
        Assert.Equal("error", (string?)part["kind"]);
    }

    // ------------------------------------------------------------------ tools/list

    [Fact]
    public void ToolsList_MeasureAndValidate_AreReadOnly()
    {
        var (_, s) = Setup(_ => { });
        var tools = s.ListTools().Select(t => t!.AsObject()).ToList();
        foreach (var name in new[] { "measure", "validate" })
        {
            var tool = tools.Single(t => (string?)t["name"] == name);
            Assert.True((bool)tool["annotations"]!.AsObject()["readOnlyHint"]!);
            Assert.True((bool)tool["annotations"]!.AsObject()["idempotentHint"]!);
            Assert.False((bool)tool["annotations"]!.AsObject()["destructiveHint"]!);
        }
        Assert.Equal("Measure entities", (string?)tools.Single(t => (string?)t["name"] == "measure")["title"]);
        Assert.Equal("Validate machining", (string?)tools.Single(t => (string?)t["name"] == "validate")["title"]);
    }
}
