// WHAT: Toolpath state (none/current/stale) and the shared ToolpathMetrics computation: a Profile
// MOP on a known rectangle gives a known enlarged bbox, target depth and lengths; the statistics
// text built from the metrics is unchanged; generating or storing does not bump ContentRevision.
// HOW: A Workspace with a 100x50 rectangle at the origin, an outside Profile MOP, a 6 mm tool,
// target depth -3 in a single pass; the state is read through the agent tools.
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class ToolpathMetricsTests
{
    private static (Workspace Ws, Mop Mop) Fixture()
    {
        var ws = new Workspace(null, () => new DateTime(2026, 1, 1));
        var rect = ws.Drawing.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 100, Height = 50 });
        var mop = ws.AddMop(MopType.Profile, new[] { rect });
        TestTools.Install(ws, mop, 6.0);
        mop.Properties.SetValue(MopProp.InsideOutside, "Outside");
        mop.Properties.SetValue(MopProp.TargetDepth, -3.0);
        mop.Properties.SetValue(MopProp.DepthIncrement, 10.0);
        return (ws, mop);
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, string json)
    {
        var r = (JsonObject)await s.CallAsync(tool, JsonNode.Parse(json)!.AsObject());
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        return r;
    }

    [Fact]
    public void Metrics_ProfileRectangle_BboxMinZLengthsTime_StatisticsTextUnchanged()
    {
        var (ws, mop) = Fixture();
        var part = ws.Drawing.Machining.PartOf(mop)!;
        var ctx = ws.ContextFor(part, mop);
        var revision = ws.ContentRevision;
        var path = MopToolpaths.Generate(ws.Drawing, ctx, ws.ToolsFor(ctx));
        var text = ws.StoreToolpath(mop, ctx, path);
        Assert.Equal(revision, ws.ContentRevision);
        Assert.Equal(ToolpathState.Current, ws.ToolpathStateFor(mop));
        Assert.Equal("Profile1: toolpath length 326.85 mm, machining time 0:00:50, rapid time 0:00:00, total 0:00:51.", text);

        var metrics = ws.MetricsFor(ctx, ws.Toolpaths[mop]).ToJson();
        var bbox = metrics["bbox"]!.AsArray();
        Assert.Equal(-3, (double)bbox[0]!, 3);
        Assert.Equal(-3, (double)bbox[1]!, 3);
        Assert.Equal(-3, (double)bbox[2]!, 3);
        Assert.Equal(103, (double)bbox[3]!, 3);
        Assert.Equal(53, (double)bbox[4]!, 3);
        Assert.Equal(-3, (double)metrics["min_z"]!, 3);
        Assert.True((double)metrics["cut_length"]! > 0);
        Assert.True((double)metrics["rapid_length"]! >= 0);
        Assert.True((int)metrics["move_count"]! > 0);
        var time = metrics["time"]!.AsObject();
        Assert.Equal((double)time["cut"]! + (double)time["rapid"]!, (double)time["total"]!, 5);
    }

    [Fact]
    public void Metrics_FollowUp_IsNested()
    {
        var path = new Toolpath();
        path.Moves.Add(new Move(MoveType.Rapid, new Point3(0, 0, -3), new Point3(0, 0, -3), FeedKind.None));
        path.Moves.Add(new Move(MoveType.Line, new Point3(10, 0, -3), new Point3(10, 0, -3), FeedKind.Cut));
        var follow = new Toolpath();
        follow.Moves.Add(new Move(MoveType.Rapid, new Point3(0, 0, -3), new Point3(0, 0, -3), FeedKind.None));
        follow.Moves.Add(new Move(MoveType.Line, new Point3(5, 0, -3), new Point3(5, 0, -3), FeedKind.Cut));
        path.FollowUp = follow;
        var metrics = ToolpathMetrics.Compute(path).ToJson();
        Assert.Equal(5, (double)metrics["follow_up"]!["cut_length"]!);
        Assert.Null(metrics["time"]);
    }

    [Fact]
    public async Task ToolpathState_NoneCurrentStaleCurrent_ThroughAgentTools()
    {
        var (ws, mop) = Fixture();
        var s = new AgentSession(ws, w => w());
        CadTools.Register(s);
        CamTools.Register(s);
        ReadTools.Register(s);
        async Task<string> State()
        {
            var o = await Call(s, "get_object", $$$"""{"ref":"mop:{{{mop.Id}}}","detail":"medium"}""");
            return (string)o["toolpath"]!;
        }
        async Task<string> DocumentState()
        {
            var d = await Call(s, "get_document", "{}");
            return (string)d["machining"]!["parts"]![0]!["mops"]![0]!["toolpath"]!;
        }
        Assert.Equal("none", await State());
        Assert.Equal("none", await DocumentState());
        var full = await Call(s, "get_object", $$$"""{"ref":"mop:{{{mop.Id}}}","detail":"full"}""");
        Assert.Equal("none", (string)full["toolpath"]!);
        Assert.False(full.ContainsKey("has_toolpath"));

        var generated = await Call(s, "generate_toolpaths", "{}");
        var entry = generated["mops"]![0]!.AsObject();
        Assert.True(entry.ContainsKey("metrics"), generated.ToJsonString());
        Assert.True((double)entry["metrics"]!["cut_length"]! > 0);
        Assert.Equal(-3, (double)entry["metrics"]!["min_z"]!, 6);
        Assert.Equal("current", await State());
        Assert.Equal("current", await DocumentState());

        await Call(s, "set_properties", """{"ref":"entity:1","properties":{"Width":120}}""");
        Assert.Equal("stale", await State());
        Assert.Equal("stale", await DocumentState());

        await Call(s, "generate_toolpaths", "{}");
        Assert.Equal("current", await State());
        Assert.Equal("current", await DocumentState());
    }
}
