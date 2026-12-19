// WHAT: Tests of the `describe` agent tool (MCP discovery): entity-type examples round-trip through
// create_entities, MOP-type properties are the applicable schema properties, MOP rows carry origin and
// blocked marks, and every writable name describe returns for an entity is accepted by set_properties.
// HOW: A small document (a circle, a Pocket MOP on it) driven through AgentSession with all tool
// families registered, as the app registers them.
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentDescribeToolTests
{
    private static (Workspace Ws, AgentSession S, CircleEntity Circle) Setup()
    {
        var ws = new Workspace();
        var circle = ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 10 });
        var s = new AgentSession(ws, w => w());
        ReadTools.Register(s);
        CadTools.Register(s);
        CamTools.Register(s);
        DescribeTool.Register(s);
        return (ws, s, circle);
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, JsonObject args)
    {
        var r = (JsonObject)await s.CallAsync(tool, args);
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        return r;
    }

    private static async Task<JsonObject> CallRaw(AgentSession s, string tool, JsonObject args) =>
        (JsonObject)await s.CallAsync(tool, args);

    private static JsonObject Args(string json) => JsonNode.Parse(json)!.AsObject();

    private static JsonObject Row(JsonObject describe, string normalizedName) =>
        describe["properties"]!.AsArray().Select(p => p!.AsObject())
            .Single(p => AgentPolicy.NormalizePropertyName((string)p["name"]!) == normalizedName);

    private static bool HasRow(JsonObject describe, string normalizedName) =>
        describe["properties"]!.AsArray().Select(p => p!.AsObject())
            .Any(p => AgentPolicy.NormalizePropertyName((string)p["name"]!) == normalizedName);

    [Fact]
    public async Task EntityTypeArc_ExamplePassedUnchangedToCreateEntities_CreatesOneArc()
    {
        var (ws, s, _) = Setup();
        var describe = await Call(s, "describe", Args("{\"entity_type\":\"Arc\"}"));
        Assert.Equal("Arc", (string?)describe["entity_type"]);
        Assert.Contains("type", describe["fields"]!.AsArray().Select(f => (string)f!));
        Assert.DoesNotContain("id", describe["fields"]!.AsArray().Select(f => (string)f!));
        var example = describe["example"]!.DeepClone();
        var created = await Call(s, "create_entities", new JsonObject { ["entities"] = new JsonArray(example) });
        Assert.Single(created["created"]!.AsArray());
        Assert.Single(ws.Drawing.AllEntities.OfType<ArcEntity>());
    }

    [Fact]
    public async Task EveryEntityType_ExampleRoundTripsThroughCreateEntities()
    {
        var (ws, s, _) = Setup();
        var types = (await Call(s, "describe", new JsonObject()))["entity_types"]!.AsArray().Select(t => (string)t!).ToList();
        foreach (var type in types)
        {
            var describe = await Call(s, "describe", new JsonObject { ["entity_type"] = type });
            var example = describe["example"]!.DeepClone();
            var created = await Call(s, "create_entities", new JsonObject { ["entities"] = new JsonArray(example) });
            Assert.Single(created["created"]!.AsArray());
            if (type == "Bitmap")
            {
                // A bitmap needs a source image file, so its example stays the default and says so.
                Assert.Equal("Bitmap example is the default: a bitmap needs a source image file.", (string?)describe["note"]);
                continue;
            }
            var id = int.Parse(((string)created["created"]![0]!).Split(':')[1]);
            var box = ws.Drawing.FindEntity(id)!.Extents();
            Assert.True(box.Width > 0 || box.Height > 0 || box.Depth > 0, $"{type} example has zero extent");
        }
        Assert.Equal(types.Count + 1, ws.Drawing.AllEntities.Count());
    }

    [Fact]
    public async Task BadEntityAndMopTypes_AreErrors()
    {
        var (_, s, _) = Setup();
        var script = await CallRaw(s, "describe", Args("{\"entity_type\":\"Script\"}"));
        Assert.Equal("error", (string?)script["kind"]);
        Assert.Contains("Arc", (string?)script["message"]);
        var ncFile = await CallRaw(s, "describe", Args("{\"mop_type\":\"NcFile\"}"));
        Assert.Equal("error", (string?)ncFile["kind"]);
        var unknown = await CallRaw(s, "describe", Args("{\"ref\":\"entity:99\"}"));
        Assert.Equal("error", (string?)unknown["kind"]);
        var several = await CallRaw(s, "describe", Args("{\"ref\":\"entity:1\",\"mop_type\":\"Pocket\"}"));
        Assert.Equal("error", (string?)several["kind"]);
    }

    [Fact]
    public async Task MopTypePocket_ShowsTargetDepthWithDefaultAndHelp_AndNoProfileOnlyProperty()
    {
        var (_, s, _) = Setup();
        var describe = await Call(s, "describe", Args("{\"mop_type\":\"Pocket\"}"));
        var target = describe["properties"]!.AsArray().Select(p => p!.AsObject())
            .Single(p => (string?)p["name"] == MopProp.TargetDepth);
        Assert.NotNull(target["default"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)target["help"]));
        Assert.Equal("number", (string?)target["kind"]);
        Assert.False(HasRow(describe, AgentPolicy.NormalizePropertyName(MopProp.InsideOutside)));
    }

    [Fact]
    public async Task MopRef_MarksCustomHeaderBlocked_AndShowsOriginForTargetDepth()
    {
        var (ws, s, circle) = Setup();
        var mop = ws.AddMop(MopType.Pocket, new Entity[] { circle });
        await Call(s, "describe", new JsonObject()); // adopt the AddMop state as the session snapshot
        var describe = await Call(s, "describe", new JsonObject { ["ref"] = $"mop:{mop.Id}" });
        var header = Row(describe, AgentPolicy.NormalizePropertyName(MopProp.CustomMopHeader));
        Assert.True((bool)header["blocked"]!);
        var target = Row(describe, AgentPolicy.NormalizePropertyName(MopProp.TargetDepth));
        Assert.False(string.IsNullOrWhiteSpace((string?)target["origin"]));
        Assert.Contains("own", target.AsObject().Select(p => p.Key));
        Assert.Contains("inherited", target.AsObject().Select(p => p.Key));
    }

    [Fact]
    public async Task EntityRef_EveryWritableValueWrittenBackViaSetProperties_IsAccepted()
    {
        var (_, s, circle) = Setup();
        var describe = await Call(s, "describe", new JsonObject { ["ref"] = $"entity:{circle.Id}" });
        var props = new JsonObject();
        foreach (var p in describe["properties"]!.AsArray().Select(x => x!.AsObject()))
        {
            if ((bool)p["read_only"]! || (bool)p["blocked"]!) continue;
            props[(string)p["name"]!] = p["value"]!.DeepClone();
        }
        Assert.NotEmpty(props);
        var set = await Call(s, "set_properties", new JsonObject { ["ref"] = $"entity:{circle.Id}", ["properties"] = props });
        Assert.Equal(props.Count, set["changed"]!.AsArray().Count);
    }

    [Fact]
    public async Task NoParameter_ListsTypesWithoutScriptOrNcFile()
    {
        var (_, s, _) = Setup();
        var describe = await Call(s, "describe", new JsonObject());
        var entityTypes = describe["entity_types"]!.AsArray().Select(t => (string)t!).ToList();
        var mopTypes = describe["mop_types"]!.AsArray().Select(t => (string)t!).ToList();
        Assert.Contains("Arc", entityTypes);
        Assert.Contains("Pocket", mopTypes);
        Assert.DoesNotContain("Script", entityTypes);
        Assert.DoesNotContain("NcFile", mopTypes);
    }

    [Fact]
    public async Task TwiceInARow_LeavesContentRevisionAndUndoUnchanged()
    {
        var (ws, s, circle) = Setup();
        var revision = ws.ContentRevision;
        var nextUndo = ws.Undo.NextUndoName;
        var parts = ws.Drawing.Machining.Parts.Count;
        var mops = ws.Drawing.Machining.Parts.Sum(p => p.Mops.Count);
        await Call(s, "describe", new JsonObject { ["ref"] = $"entity:{circle.Id}" });
        await Call(s, "describe", Args("{\"mop_type\":\"Pocket\"}"));
        await Call(s, "describe", Args("{\"entity_type\":\"Arc\"}"));
        await Call(s, "describe", new JsonObject());
        Assert.Equal(revision, ws.ContentRevision);
        Assert.Equal(nextUndo, ws.Undo.NextUndoName);
        Assert.Equal(parts, ws.Drawing.Machining.Parts.Count);
        Assert.Equal(mops, ws.Drawing.Machining.Parts.Sum(p => p.Mops.Count));
    }

    [Fact]
    public async Task CreatableEntityTypes_MatchNonScriptEntitySubclasses_AndEachBuilds()
    {
        // DrawingFile has no type table to derive from (ReadEntity is a switch), so completeness is
        // pinned here: every non-Script concrete Entity subclass TypeName must be listed by describe{},
        // and every listed name must build a default instance (describe{entity_type} uses EntityFromJson).
        var (_, s, _) = Setup();
        var listed = (await Call(s, "describe", new JsonObject()))["entity_types"]!.AsArray().Select(t => (string)t!).ToList();
        var subclassNames = typeof(Entity).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(Entity).IsAssignableFrom(t))
            .Select(t => ((Entity)Activator.CreateInstance(t)!).TypeName)
            .Where(n => n != "Script")
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(subclassNames, listed.OrderBy(n => n, StringComparer.Ordinal).ToList());
        foreach (var name in listed)
            await Call(s, "describe", new JsonObject { ["entity_type"] = name });
    }

    [Fact]
    public void ToolsList_IncludesDescribeReadOnly()
    {
        var (_, s, _) = Setup();
        var tool = s.ListTools().Select(t => t!.AsObject()).Single(t => (string?)t["name"] == "describe");
        Assert.Equal("Describe properties", (string?)tool["title"]);
        Assert.True((bool)tool["annotations"]!["readOnlyHint"]!);
        Assert.True((bool)tool["annotations"]!["idempotentHint"]!);
    }
}
