// WHAT: Tests of the read-only `render_svg` agent tool: an SVG of the visible entities of a scope, with
// optional entity labels and stored toolpaths, for text-only clients.
// HOW: Small documents (rectangles on the Default and a second layer, a Profile MOP) driven through
// AgentSession with all tool families registered, as the app registers them; the returned SVG is parsed
// with XDocument and checked structurally (groups, labels, viewBox, toolpath dashes).
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentSvgToolTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static PolylineEntity Rect(double x = 0, double y = 0, double width = 10, double height = 10)
    {
        var rect = new PolylineEntity();
        rect.Shape.Closed = true;
        rect.Shape.Points.AddRange(new[]
        {
            new PolyPoint(x, y), new PolyPoint(x + width, y), new PolyPoint(x + width, y + height), new PolyPoint(x, y + height),
        });
        return rect;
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
        SvgTool.Register(s);
        return (ws, s);
    }

    private static async Task<JsonObject> Call(AgentSession s, JsonObject args)
    {
        var r = (JsonObject)await s.CallAsync("render_svg", args);
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        return r;
    }

    private static async Task<JsonObject> CallRaw(AgentSession s, JsonObject args) =>
        (JsonObject)await s.CallAsync("render_svg", args);

    private static XDocument SvgOf(JsonObject r) => XDocument.Parse((string)r["svg"]!);

    private static List<XElement> Groups(XDocument doc, string id) =>
        doc.Descendants(Svg + "g").Where(g => (string?)g.Attribute("id") == id).ToList();

    private static double[] ViewBox(XDocument doc) =>
        ((string)doc.Root!.Attribute("viewBox")!).Split(' ').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();

    [Fact]
    public async Task Rectangle_GroupCountBboxAndViewBox()
    {
        var rect = Rect();
        Layer? layer = null;
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(rect);
            layer = ws.Drawing.Layers[0];
        });
        var r = await Call(s, new JsonObject());
        Assert.Equal(1, (int)r["count"]!);
        Assert.Equal(new[] { 0.0, 0.0, 0.0, 10.0, 10.0, 0.0 }, r["bbox"]!.AsArray().Select(v => v!.GetValue<double>()));
        var doc = SvgOf(r);
        var group = Assert.Single(Groups(doc, $"entity:{rect.Id}"));
        Assert.Equal($"layer:{layer!.Id}", (string?)group.Attribute("data-layer"));
        Assert.NotNull(group.Descendants(Svg + "path").FirstOrDefault());
        var vb = ViewBox(doc);
        Assert.True(vb[0] <= 0 && vb[1] <= -10 && vb[0] + vb[2] >= 10 && vb[1] + vb[3] >= 0,
            $"viewBox {string.Join(' ', vb)} does not cover the flipped [0,10]x[-10,0] region");
    }

    [Fact]
    public async Task Labels_DefaultOneText_LabelsFalseNoText()
    {
        var rect = Rect();
        var (_, s) = Setup(ws => ws.Drawing.AddEntity(rect));
        var labelled = SvgOf(await Call(s, new JsonObject()));
        var text = Assert.Single(labelled.Descendants(Svg + "text"));
        Assert.Equal(rect.Id.ToString(), text.Value);
        var unlabelled = SvgOf(await Call(s, new JsonObject { ["labels"] = false }));
        Assert.Empty(unlabelled.Descendants(Svg + "text"));
    }

    [Fact]
    public async Task HiddenEntityAndEntityOnHiddenLayer_AreNotRendered()
    {
        var shown = Rect();
        var hiddenEntity = Rect(20);
        var onHiddenLayer = Rect(40);
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(shown);
            ws.Drawing.AddEntity(hiddenEntity);
            hiddenEntity.Visible = false;
            var layer = ws.Drawing.AddLayer("Hidden");
            ws.Drawing.AddEntity(onHiddenLayer, layer);
            layer.Visible = false;
        });
        var r = await Call(s, new JsonObject());
        Assert.Equal(1, (int)r["count"]!);
        var doc = SvgOf(r);
        Assert.Single(Groups(doc, $"entity:{shown.Id}"));
        Assert.Empty(Groups(doc, $"entity:{hiddenEntity.Id}"));
        Assert.Empty(Groups(doc, $"entity:{onHiddenLayer.Id}"));
    }

    [Fact]
    public async Task IdsOverrideScope_OnlyGivenEntityRendered()
    {
        var first = Rect();
        var second = Rect(20);
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(first);
            ws.Drawing.AddEntity(second);
        });
        var r = await Call(s, new JsonObject
        {
            ["scope"] = "document",
            ["ids"] = new JsonArray { $"entity:{first.Id}" },
        });
        Assert.Equal(1, (int)r["count"]!);
        var doc = SvgOf(r);
        Assert.Single(Groups(doc, $"entity:{first.Id}"));
        Assert.Empty(Groups(doc, $"entity:{second.Id}"));
    }

    [Fact]
    public async Task IdsRange_RendersBothEntities()
    {
        var first = Rect();
        var second = Rect(20);
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(first);
            ws.Drawing.AddEntity(second);
        });
        var r = await Call(s, new JsonObject
        {
            ["ids"] = new JsonArray { $"entity:{first.Id}..{second.Id}" },
        });
        Assert.Equal(2, (int)r["count"]!);
        var doc = SvgOf(r);
        Assert.Single(Groups(doc, $"entity:{first.Id}"));
        Assert.Single(Groups(doc, $"entity:{second.Id}"));
    }

    [Fact]
    public async Task LayerScope_OnlyThatLayer_UnknownScopeIsError()
    {
        var onDefault = Rect();
        var onSecond = Rect(20);
        Layer? secondLayer = null;
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(onDefault);
            secondLayer = ws.Drawing.AddLayer("Second");
            ws.Drawing.AddEntity(onSecond, secondLayer);
        });
        var r = await Call(s, new JsonObject { ["scope"] = $"layer:{secondLayer!.Id}" });
        Assert.Equal(1, (int)r["count"]!);
        var doc = SvgOf(r);
        Assert.Empty(Groups(doc, $"entity:{onDefault.Id}"));
        Assert.Single(Groups(doc, $"entity:{onSecond.Id}"));

        var unknown = await CallRaw(s, new JsonObject { ["scope"] = "layer:9999" });
        Assert.Equal("error", (string?)unknown["kind"]);
        var bogus = await CallRaw(s, new JsonObject { ["scope"] = "nope" });
        Assert.Equal("error", (string?)bogus["kind"]);
    }

    [Fact]
    public async Task Toolpaths_DrawnWhenRequested_AbsentByDefault()
    {
        var rect = Rect();
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(rect);
            mop = ws.AddMop(MopType.Profile, new[] { rect });
            ws.GenerateToolpaths();
        });
        var off = SvgOf(await Call(s, new JsonObject()));
        Assert.Empty(Groups(off, "toolpaths"));

        var on = SvgOf(await Call(s, new JsonObject { ["toolpaths"] = true }));
        var toolpaths = Assert.Single(Groups(on, "toolpaths"));
        var mopGroup = Assert.Single(Groups(on, $"mop:{mop!.Id}"));
        Assert.Contains(mopGroup, toolpaths.Elements());
        var paths = mopGroup.Descendants(Svg + "path").ToList();
        Assert.NotEmpty(paths);
        Assert.Contains(paths, p => p.Attribute("stroke-dasharray") is not null);
        Assert.Contains(paths, p => p.Attribute("stroke-dasharray") is null); // a solid feed path
    }

    [Fact]
    public async Task ToolpathsOnly_HiddenSource_Count0BboxNullToolpathsPresent()
    {
        var rect = Rect();
        Mop? mop = null;
        var (_, s) = Setup(ws =>
        {
            ws.Drawing.AddEntity(rect);
            rect.Visible = false;
            mop = ws.AddMop(MopType.Profile, new[] { rect });
            ws.GenerateToolpaths();
        });
        var r = await Call(s, new JsonObject { ["scope"] = $"mop:{mop!.Id}", ["toolpaths"] = true });
        Assert.Equal(0, (int)r["count"]!);
        Assert.Null(r["bbox"]);
        var doc = SvgOf(r);
        Assert.Empty(Groups(doc, $"entity:{rect.Id}"));
        var toolpaths = Assert.Single(Groups(doc, "toolpaths"));
        var mopGroup = Assert.Single(Groups(doc, $"mop:{mop.Id}"));
        Assert.Contains(mopGroup, toolpaths.Elements());
        Assert.NotEmpty(mopGroup.Descendants(Svg + "path"));
    }

    [Fact]
    public async Task MoreThan1000VisibleEntities_IsErrorMentioningNarrowerScope()
    {
        var (_, s) = Setup(ws =>
        {
            for (var i = 0; i < 1001; i++) ws.Drawing.AddEntity(Rect(i * 20));
        });
        var r = await CallRaw(s, new JsonObject());
        Assert.Equal("error", (string?)r["kind"]);
        Assert.Contains("narrower scope", (string?)r["message"] ?? "");
    }

    [Fact]
    public async Task Coordinates_AtMost3DecimalsInMm_4InInch()
    {
        var mmRect = Rect(0.123456, 0.765432, 10.123456, 9.876543);
        var (_, sm) = Setup(w => w.Drawing.AddEntity(mmRect));
        var mm = (string)(await Call(sm, new JsonObject()))["svg"]!;
        Assert.All(Regex.Matches(mm, @"-?\d+\.(\d+)"), m => Assert.True(m.Groups[1].Value.Length <= 3, m.Value));

        var inRect = Rect(0.123456, 0.765432, 10.123456, 9.876543);
        var (_, si) = Setup(w => { w.Drawing.Units = Units.Inch; w.Drawing.AddEntity(inRect); });
        var inch = (string)(await Call(si, new JsonObject()))["svg"]!;
        Assert.All(Regex.Matches(inch, @"-?\d+\.(\d+)"), m => Assert.True(m.Groups[1].Value.Length <= 4, m.Value));
    }

    [Fact]
    public async Task EmptyDocument_IsError()
    {
        var (_, s) = Setup(_ => { });
        var r = await CallRaw(s, new JsonObject());
        Assert.Equal("error", (string?)r["kind"]);
        Assert.Contains("Nothing visible to render", (string?)r["message"] ?? "");
    }

    [Fact]
    public void Tool_IsReadOnlyWithTitle()
    {
        var (_, s) = Setup(_ => { });
        var tool = s.ListTools().Select(t => t!.AsObject()).Single(t => (string?)t["name"] == "render_svg");
        Assert.False(string.IsNullOrWhiteSpace((string?)tool["title"]));
        var annotations = tool["annotations"]!.AsObject();
        Assert.True((bool)annotations["readOnlyHint"]!);
        Assert.True((bool)annotations["idempotentHint"]!);
        Assert.False((bool)annotations["destructiveHint"]!);
    }
}
