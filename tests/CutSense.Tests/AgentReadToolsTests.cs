// WHAT: Tests of the agent read tools (platform-agent-mcp.md, "Read tools with scope, filters and detail
// levels"): each scope and detail level, filters, paging that covers every entity once, truncation.
// HOW: A small document (two layers, a group, a Part with a Profile MOP) read through AgentSession.
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentReadToolsTests
{
    private static (Workspace Ws, AgentSession S, CircleEntity Circle, RectangleEntity Rect, Mop Mop) Setup()
    {
        var ws = new Workspace();
        var circle = ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 10 });
        var top = ws.Drawing.AddLayer("Top");
        var rect = ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(20, 0, 0), Width = 30, Height = 10 }, top);
        rect.GroupId = 1;
        ws.Drawing.Groups.Add(new EntityGroup(1, "Frame"));
        ws.Drawing.LastGroupId = 1;
        var mop = ws.AddMop(MopType.Profile, new Entity[] { circle });
        var s = new AgentSession(ws, w => w());
        ReadTools.Register(s);
        return (ws, s, circle, rect, mop);
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, JsonObject args)
    {
        var r = (JsonObject)await s.CallAsync(tool, args);
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        return r;
    }

    private static JsonObject Args(string json) => JsonNode.Parse(json)!.AsObject();

    [Fact]
    public async Task GetDocument_ListsLayersGroupsPartsAndSelection()
    {
        var (ws, s, circle, _, mop) = Setup();
        ws.Select(new Entity[] { circle });
        var r = await Call(s, "get_document", new JsonObject());
        Assert.Equal("Mm", (string?)r["units"]);
        Assert.Equal(2, r["layers"]!.AsArray().Count);
        Assert.Equal("group:1", (string?)r["groups"]![0]!["ref"]);
        Assert.Equal($"mop:{mop.Id}", (string?)r["machining"]!["parts"]![0]!["mops"]![0]!["ref"]);
        Assert.Equal("none", (string?)r["machining"]!["parts"]![0]!["mops"]![0]!["toolpath"]);
        Assert.False(r["machining"]!["parts"]![0]!["mops"]![0]!.AsObject().ContainsKey("has_toolpath"));
        Assert.Equal("entity:1", (string?)r["selection"]![0]);
        Assert.Equal($"layer:{ws.Drawing.ActiveLayer.Id}", (string?)r["active_layer"]);
    }

    [Fact]
    public async Task GetDocument_OverviewFields()
    {
        var (ws, s, circle, _, _) = Setup();
        var before = await Call(s, "get_document", new JsonObject());
        Assert.True(before.ContainsKey("file_path"));
        Assert.Null(before["file_path"]);
        Assert.Equal(new double[] { 0, 0, 0, 50, 10, 0 }, before["extents"]!.AsArray().Select(v => (double)v!).ToArray());
        Assert.Equal(1, (int)before["entity_types"]!["Circle"]!);
        Assert.Equal(1, (int)before["entity_types"]!["Rectangle"]!);
        Assert.Null(before["selection_bbox"]);
        Assert.False(before["stock"]!["defined"]!.GetValue<bool>());
        Assert.Equal(new double[] { 0, 0, 0 }, before["stock"]!["size"]!.AsArray().Select(v => (double)v!).ToArray());
        Assert.Equal(new double[] { 0, 0 }, before["stock"]!["offset"]!.AsArray().Select(v => (double)v!).ToArray());
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "doc.cts");
        ws.Save(path);
        await s.CallAsync("get_document", new JsonObject());
        var saved = await Call(s, "get_document", new JsonObject());
        Assert.Equal(path, (string?)saved["file_path"]);
        Assert.False(saved["dirty"]!.GetValue<bool>());
        ws.Select(new Entity[] { circle });
        await s.CallAsync("get_document", new JsonObject());
        var selected = await Call(s, "get_document", new JsonObject());
        var selectionBox = selected["selection_bbox"]!.AsArray().Select(v => (double)v!).ToArray();
        Assert.True(selectionBox.Zip(new double[] { 0, 0, 0, 10, 10, 0 }).All(p => Math.Abs(p.First - p.Second) < 0.02));
        ws.Set("Name", () => ws.Drawing.Name, v => ws.Drawing.Name = v, "edited");
        await s.CallAsync("get_document", new JsonObject());
        var edited = await Call(s, "get_document", new JsonObject());
        Assert.True(edited["dirty"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("document", 2)]
    [InlineData("layer:1", 1)]
    [InlineData("layer:2", 1)]
    [InlineData("group:1", 1)]
    [InlineData("mop:1", 1)]
    [InlineData("part:1", 1)]
    [InlineData("entity:2", 1)]
    public async Task ListEntities_ScopeSelectsEntities(string scope, int count)
    {
        var (_, s, _, _, _) = Setup();
        var r = await Call(s, "list_entities", new JsonObject { ["scope"] = scope });
        Assert.Equal(count, (int)r["total"]!);
        Assert.Equal(count, r["entities"]!.AsArray().Count);
    }

    [Fact]
    public async Task ListEntities_Filters()
    {
        var (_, s, _, _, _) = Setup();
        async Task<int> Total(string filters) => (int)(await Call(s, "list_entities", Args($"{{\"filters\":{filters}}}")))["total"]!;
        Assert.Equal(1, await Total("{\"type\":\"circle\"}"));
        Assert.Equal(2, await Total("{\"type\":[\"Circle\",\"Rectangle\"]}"));
        Assert.Equal(1, await Total("{\"layer\":\"layer:2\"}"));
        Assert.Equal(1, await Total("{\"group\":1}"));
        Assert.Equal(1, await Total("{\"ids\":[2]}"));
        Assert.Equal(1, await Total("{\"bbox\":[40,0,60,20]}"));
        Assert.Equal(0, await Total("{\"visible\":false}"));
    }

    [Fact]
    public async Task ListEntities_FilterHidden()
    {
        var (_, s, _, rect, _) = Setup();
        rect.Visible = false;
        var r = await Call(s, "list_entities", Args("{\"filters\":{\"visible\":false}}"));
        Assert.Equal(1, (int)r["total"]!);
    }

    [Fact]
    public async Task ListEntities_DetailLevels()
    {
        var (_, s, _, _, _) = Setup();
        var summary = (await Call(s, "list_entities", Args("{\"filters\":{\"ids\":[2]},\"detail\":\"summary\"}")))["entities"]![0]!.AsObject();
        Assert.Equal("entity:2", (string?)summary["ref"]);
        Assert.Equal("Rectangle", (string?)summary["type"]);
        Assert.Equal(30, (double)summary["width"]!);
        Assert.Equal(20, (double)summary["bbox"]![0]!);
        Assert.False(summary.ContainsKey("tag"));
        var medium = (await Call(s, "list_entities", Args("{\"filters\":{\"ids\":[2]},\"detail\":\"medium\"}")))["entities"]![0]!.AsObject();
        Assert.True(medium.ContainsKey("tag"));
        Assert.True(medium.ContainsKey("cornerRadius"));
    }

    [Fact]
    public async Task ListEntities_Paging_CoversEveryEntityOnce()
    {
        var (ws, s, _, _, _) = Setup();
        for (var i = 0; i < 10; i++) ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(i, 0, 0), Diameter = 1 });
        var seen = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            var r = await Call(s, "list_entities", Args($"{{\"page\":{page},\"page_size\":5}}"));
            Assert.Equal(3, (int)r["page_count"]!);
            seen.AddRange(r["entities"]!.AsArray().Select(e => (string)e!["ref"]!));
        }
        Assert.Equal(12, seen.Count);
        Assert.Equal(12, seen.Distinct().Count());
    }

    [Fact]
    public async Task Full_TruncatesLongGeometryInListsButNotInGetObject()
    {
        var (ws, s, _, _, _) = Setup();
        var line = new LineEntity();
        for (var i = 0; i < ReadTools.MaxItems + 50; i++) line.Points.Add(new Point3(i, 0, 0));
        ws.Drawing.AddEntity(line);
        var listed = (await Call(s, "list_entities", Args($"{{\"filters\":{{\"ids\":[{line.Id}]}},\"detail\":\"full\"}}")))["entities"]![0]!;
        Assert.Equal(ReadTools.MaxItems, listed["points"]!.AsArray().Count);
        Assert.Equal(ReadTools.MaxItems + 50, (int)listed["truncated"]!["points"]!);
        var whole = await Call(s, "get_object", Args($"{{\"ref\":\"entity:{line.Id}\",\"detail\":\"full\"}}"));
        Assert.Equal(ReadTools.MaxItems + 50, whole["points"]!.AsArray().Count);
        Assert.False(whole.ContainsKey("truncated"));
        var medium = (await Call(s, "list_entities", Args($"{{\"filters\":{{\"ids\":[{line.Id}]}},\"detail\":\"medium\"}}")))["entities"]![0]!;
        Assert.Equal(ReadTools.MaxItems + 50, (int)medium["pointsCount"]!);
        Assert.Null(medium["points"]);
    }

    [Fact]
    public async Task GetObject_Mop_FullShowsResolvedValuesWithOrigin()
    {
        var (_, s, _, _, mop) = Setup();
        mop.Properties.SetValue(MopProp.CutFeedrate, 750.0);
        var summary = await Call(s, "get_object", Args($"{{\"ref\":\"mop:{mop.Id}\"}}"));
        Assert.Equal("Profile", (string?)summary["type"]);
        Assert.Null(summary["properties"]);
        var medium = await Call(s, "get_object", Args($"{{\"ref\":\"mop:{mop.Id}\",\"detail\":\"medium\"}}"));
        Assert.Equal("entity:1", (string?)medium["sources"]![0]);
        Assert.Equal("none", (string?)medium["toolpath"]);
        Assert.False(medium.ContainsKey("has_toolpath"));
        var full = await Call(s, "get_object", Args($"{{\"ref\":\"mop:{mop.Id}\",\"detail\":\"full\"}}"));
        var feed = full["properties"]![MopProp.CutFeedrate]!;
        Assert.Equal(750, (double)feed["value"]!);
        Assert.Equal("Own", (string?)feed["origin"]);
        Assert.NotNull(full["properties"]![MopProp.TargetDepth]!["origin"]);
    }

    [Theory]
    [InlineData("layer:1", "name")]
    [InlineData("group:1", "name")]
    [InlineData("part:1", "mops")]
    [InlineData("machining", "parts")]
    [InlineData("document", "units")]
    public async Task GetObject_OtherRefs(string reference, string key)
    {
        var (_, s, _, _, _) = Setup();
        foreach (var detail in new[] { "summary", "full" })
        {
            var r = await Call(s, "get_object", new JsonObject { ["ref"] = reference, ["detail"] = detail });
            Assert.Equal(reference, (string?)r["ref"]);
            Assert.True(r.ContainsKey(key), r.ToJsonString());
        }
    }

    [Fact]
    public async Task Library_ListAndGet()
    {
        var (ws, s, _, _, _) = Setup();
        var libs = await Call(s, "list_library", Args("{\"kind\":\"tool\"}"));
        var name = (string)libs["libraries"]![0]!["name"]!;
        Assert.True((int)libs["libraries"]![0]!["items"]! > 0);
        var items = await Call(s, "list_library", Args($"{{\"kind\":\"tool\",\"library\":\"{name}\"}}"));
        var first = items["tools"]![0]!;
        Assert.NotNull(first["diameter"]);
        Assert.Null(first["flutes"]);
        var toolRef = (string)first["ref"]!;
        var full = await Call(s, "get_object", new JsonObject { ["ref"] = toolRef, ["detail"] = "full" });
        Assert.NotNull(full["flutes"]);
        var presets = await Call(s, "list_library", Args("{\"kind\":\"preset\"}"));
        var presetLib = (string)presets["libraries"]![0]!["name"]!;
        var presetItems = await Call(s, "list_library", Args($"{{\"kind\":\"preset\",\"library\":\"{presetLib}\",\"detail\":\"full\"}}"));
        Assert.NotNull(presetItems["presets"]![0]!["properties"]);
        Assert.Equal(ws.Libraries.Presets.First().Name, presetLib);
    }

    [Theory]
    [InlineData("get_object", "{\"ref\":\"entity:99\"}")]
    [InlineData("get_object", "{\"ref\":\"nonsense:1\"}")]
    [InlineData("list_entities", "{\"scope\":\"layer:99\"}")]
    [InlineData("list_entities", "{\"detail\":\"huge\"}")]
    [InlineData("list_library", "{\"kind\":\"gcode\"}")]
    public async Task BadRequests_AreErrors(string tool, string args)
    {
        var (_, s, _, _, _) = Setup();
        var r = (JsonObject)await s.CallAsync(tool, Args(args));
        Assert.Equal("error", (string?)r["kind"]);
    }

    [Fact]
    public async Task Reads_DoNotChangeTheDocument()
    {
        var (ws, s, _, _, _) = Setup();
        var before = ws.Revision;
        await Call(s, "get_document", new JsonObject());
        await Call(s, "list_entities", Args("{\"detail\":\"full\"}"));
        Assert.Equal(before, ws.Revision);
        Assert.False(ws.Undo.NextUndoName?.StartsWith("Agent") ?? false);
    }

    private static string[] Format(params int[] ids) =>
        ReadTools.EntityRefList(ids).AsArray().Select(x => (string)x!).ToArray();

    [Fact]
    public void EntityRefList_Runs()
    {
        Assert.Equal(new[] { "entity:1..3", "entity:5", "entity:7..10" }, Format(1, 2, 3, 5, 7, 8, 9, 10));
        Assert.Equal(new[] { "entity:4", "entity:5" }, Format(4, 5));
        Assert.Empty(Format());
        Assert.Equal(new[] { "entity:5", "entity:4", "entity:3" }, Format(5, 4, 3));
        Assert.Equal(new[] { "entity:1..3" }, Format(1, 2, 3));
    }

    [Fact]
    public void ExpandEntityItem_Forms()
    {
        Assert.Equal(new[] { 3, 4, 5 }, ReadTools.ExpandEntityItem(JsonValue.Create("entity:3..5")!));
        Assert.Equal(new[] { 7 }, ReadTools.ExpandEntityItem(JsonValue.Create("entity:7")!));
        Assert.Equal(new[] { 7 }, ReadTools.ExpandEntityItem(JsonValue.Create(7)!));
        var reversed = Assert.Throws<ArgumentException>(() => ReadTools.ExpandEntityItem(JsonValue.Create("entity:5..3")!));
        Assert.Equal("Invalid entity range 'entity:5..3': expected entity:A..B with A <= B.", reversed.Message);
        var nonInteger = Assert.Throws<ArgumentException>(() => ReadTools.ExpandEntityItem(JsonValue.Create("entity:a..5")!));
        Assert.Equal("Invalid entity range 'entity:a..5': expected entity:A..B with A <= B.", nonInteger.Message);
        var missingBound = Assert.Throws<ArgumentException>(() => ReadTools.ExpandEntityItem(JsonValue.Create("entity:5..")!));
        Assert.Equal("Invalid entity range 'entity:5..': expected entity:A..B with A <= B.", missingBound.Message);
    }

    [Fact]
    public async Task ListEntities_FilterIdsRange()
    {
        var (_, s, _, _, _) = Setup();
        var r = await Call(s, "list_entities", Args("{\"filters\":{\"ids\":[\"entity:1..2\"]}}"));
        Assert.Equal(2, (int)r["total"]!);
        Assert.Equal(new[] { "entity:1", "entity:2" }, r["entities"]!.AsArray().Select(e => (string)e!["ref"]!).ToArray());
    }
}
