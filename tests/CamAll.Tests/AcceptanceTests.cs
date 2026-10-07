// WHAT: Headless end-to-end checks of acceptance scenarios 2, 3, 4, 5 and 9 of acceptance-scenarios.md
// (scenario 1 lives in PostTests). They drive the Workspace as the UI does: edit commands, MOP
// creation, Paste format, toolpath generation and gcode production.
// HOW: Geometry is built in memory; fonts, DXF files and views are outside these checks.
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Post;
using CamAll.Core.Session;
using Xunit;

namespace CamAll.Tests;

public class AcceptanceTests
{
    private static Workspace Make()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        return ws;
    }

    private static List<Move> Cuts(Toolpath t) => t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();

    private static PostResult Gcode(Workspace ws) => ws.ProduceGcode();

    private static bool OnlyLinearMoves(string gcode) =>
        !gcode.Split('\n').Any(l => l.StartsWith("G2 ") || l.StartsWith("G3 ") || l.StartsWith("G02") || l.StartsWith("G03"));

    // ---------------------------------------------------------------- scenario 2

    [Fact]
    public void Scenario2_OutlineAndInnerHoleWithPasteFormat()
    {
        var ws = Make();
        var star = new PolylineEntity();
        star.Shape.Closed = true;
        for (var i = 0; i < 60; i++)
        {
            var r = i % 2 == 0 ? 30 : 27;
            var a = i * 2 * Math.PI / 60;
            star.Shape.Points.Add(new PolyPoint(r * Math.Cos(a), r * Math.Sin(a)));
        }
        var hole = new CircleEntity { Center = Point3.Origin, Diameter = 8 };
        ws.AddEntity(star);
        ws.AddEntity(hole);
        var outer = ws.AddMop(MopType.Profile, new[] { star });
        foreach (var (p, v) in new (string, object)[]
        {
            (MopProp.ToolDiameter, 2.0), (MopProp.DepthIncrement, 0.5), (MopProp.TargetDepth, -5.0),
            (MopProp.CutFeedrate, 200.0), (MopProp.PlungeFeedrate, 100.0), (MopProp.ClearancePlane, 1.5),
        }) outer.Properties.SetValue(p, v);
        var inner = ws.AddMop(MopType.Profile, new Entity[] { hole });
        var name = inner.Name;
        TreeCommands.PasteFormat(ws, TreeCommands.CopyMopsText(new[] { outer }), new[] { inner });
        inner.Properties.SetValue(MopProp.InsideOutside, "Inside");
        Assert.Equal(name, inner.Name);
        Assert.Equal(new[] { hole.Id }, inner.PrimitiveIds);

        ws.GenerateToolpaths();
        foreach (var mop in new[] { outer, inner })
        {
            var levels = ws.Toolpaths[mop].Moves.Where(m => m.Feed == FeedKind.Cut).Select(m => Math.Round(m.End.Z, 6)).Distinct().ToList();
            Assert.Equal(10, levels.Count);
            Assert.Equal(-5, levels.Min(), 6);
        }
        var radii = Cuts(ws.Toolpaths[inner]).Select(m => Math.Sqrt(m.End.X * m.End.X + m.End.Y * m.End.Y)).ToList();
        Assert.Equal(3, radii.Average(), 2);
        Assert.True(Cuts(ws.Toolpaths[outer]).All(m => Math.Sqrt(m.End.X * m.End.X + m.End.Y * m.End.Y) > 27));
        Assert.DoesNotContain(Gcode(ws).Warnings, w => w.StartsWith("Error:"));
    }

    // ---------------------------------------------------------------- scenario 3

    [Fact]
    public void Scenario3_IslandPocketFinalDepthAndNegativeRoughingClearance()
    {
        var ws = Make();
        var outer = new RectangleEntity { LowerLeft = new Point3(-30, -30, 0), Width = 60, Height = 60 };
        var island = new RectangleEntity { LowerLeft = new Point3(-12, -12, 0), Width = 24, Height = 24 };
        var core = new RectangleEntity { LowerLeft = new Point3(-4, -4, 0), Width = 8, Height = 8 };
        ws.AddEntity(outer);
        ws.AddEntity(island);
        ws.AddEntity(core);
        var pocket = ws.AddMop(MopType.Pocket, new Entity[] { outer, island, core });
        pocket.Properties.SetValue(MopProp.ToolDiameter, 3.0);
        pocket.Properties.SetValue(MopProp.TargetDepth, -2.0);
        pocket.Properties.SetValue(MopProp.DepthIncrement, 0.9);
        pocket.Properties.SetValue(MopProp.FinalDepthIncrement, 0.1);
        ws.GenerateToolpaths();
        var path = ws.Toolpaths[pocket];
        Assert.Empty(path.Warnings);

        // Pocket within an island within a pocket: the cut stays in the ring between outer and island
        // and in the core, never in the island's body between 12 and 4 from the centre.
        bool InIslandBody(Point3 p) => Math.Abs(p.X) < 12 - 1.5 + 1e-6 && Math.Abs(p.Y) < 12 - 1.5 + 1e-6 && !(Math.Abs(p.X) < 4 + 1.5 && Math.Abs(p.Y) < 4 + 1.5);
        Assert.DoesNotContain(Cuts(path), m => InIslandBody(m.End) && !(Math.Abs(m.End.X) < 4 - 1.5 + 1e-6 && Math.Abs(m.End.Y) < 4 - 1.5 + 1e-6));
        Assert.Contains(Cuts(path), m => Math.Abs(m.End.X) < 2.6 && Math.Abs(m.End.Y) < 2.6);

        // The last level is 0.1 above the target depth removed in the final pass: levels end at -2 with -1.9 before.
        var levels = Cuts(path).Select(m => Math.Round(m.End.Z, 6)).Distinct().OrderByDescending(z => z).ToList();
        Assert.Equal(-2, levels[^1], 6);
        Assert.Equal(-1.9, levels[^2], 6);

        // Negative roughing clearance over-cuts the geometry by that amount.
        var simple = ws.AddMop(MopType.Pocket, new Entity[] { outer });
        simple.Properties.SetValue(MopProp.ToolDiameter, 3.0);
        simple.Properties.SetValue(MopProp.TargetDepth, -1.0);
        simple.Properties.SetValue(MopProp.RoughingClearance, -0.5);
        ws.GenerateToolpaths(simple);
        var reach = Cuts(ws.Toolpaths[simple]).Max(m => Math.Abs(m.End.X));
        Assert.Equal(30 + 0.5 - 1.5, reach, 2);
    }

    [Fact]
    public void Scenario3_RenamedMopsAppearAsGcodeCommentsInTreeOrder()
    {
        var ws = Make();
        var a = new CircleEntity { Center = Point3.Origin, Diameter = 20 };
        ws.AddEntity(a);
        var m1 = ws.AddMop(MopType.Pocket, new Entity[] { a });
        var m2 = ws.AddMop(MopType.Profile, new Entity[] { a });
        TreeCommands.Rename(ws, m2, "Outline");
        TreeCommands.Rename(ws, m1, "Heart");
        TreeCommands.Nudge(ws, m2, -1);
        var lines = Gcode(ws).Text.Split('\n').Select(l => l.Trim()).ToList();
        Assert.True(lines.IndexOf("(Outline)") >= 0 && lines.IndexOf("(Outline)") < lines.IndexOf("(Heart)"));
        TreeCommands.Rename(ws, m1, "Bad (name)");
        Assert.DoesNotContain(Gcode(ws).Text.Split('\n'), l => l.Trim().StartsWith("(Bad (name"));
    }

    // ---------------------------------------------------------------- scenario 4

    [Fact]
    public void Scenario4_OffsetFillPointsFeedADrillOneHolePerPoint()
    {
        var ws = Make();
        var shape = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 12 };
        var holeOfShape = new RectangleEntity { LowerLeft = new Point3(8, 4, 0), Width = 4, Height = 4 };
        ws.AddEntity(shape);
        ws.AddEntity(holeOfShape);
        var count = PointCommands.Fill(ws, new Entity[] { shape, holeOfShape }, 2, offsetRows: true);
        var points = ws.Drawing.AllEntities.OfType<PointListEntity>().Last();
        Assert.Equal(count, points.Points.Count);
        Assert.All(points.Points, p =>
        {
            Assert.InRange(p.X, 0, 20);
            Assert.InRange(p.Y, 0, 12);
            Assert.False(p.X > 8 && p.X < 12 && p.Y > 4 && p.Y < 8);
        });
        var layer = ws.Drawing.Layers[0];
        var drill = ws.AddMop(MopType.Drill, new Entity[] { points });
        drill.Properties.SetValue(MopProp.ToolDiameter, 1.5);
        drill.Properties.SetValue(MopProp.TargetDepth, -3.0);
        TreeCommands.HideAllBut(ws, TreeCommands.AddLayer(ws, "Other"));
        Assert.False(layer.Visible);
        Assert.Contains(points, layer.Entities);
        Assert.Contains(drill, ws.Drawing.Machining.Parts[0].Mops);

        ws.GenerateToolpaths();
        var path = ws.Toolpaths[drill];
        var holes = path.Moves.Where(m => m.Type == MoveType.Drill).ToList();
        Assert.Equal(points.Points.Count, holes.Count);
        Assert.All(holes, m => Assert.Equal(-3, m.Cycle!.Bottom, 6));
        Assert.Equal(holes.Count, holes.Select(m => (Math.Round(m.End.X, 4), Math.Round(m.End.Y, 4))).Distinct().Count());
    }

    // ---------------------------------------------------------------- scenario 5

    [Fact]
    public void Scenario5_EngraveWithVCutterAutoTargetDepthIsOneDepthIncrement()
    {
        var ws = Make();
        var rect = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 10 };
        ws.AddEntity(rect);
        var mop = ws.AddMop(MopType.Engrave, new Entity[] { rect });
        mop.Properties.SetValue(MopProp.ToolProfile, "VCutter");
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.3);
        mop.Properties.SetAuto(MopProp.TargetDepth);
        ws.Drawing.Machining.Stock.SizeZ = 0.3;
        ws.GenerateToolpaths();
        var path = ws.Toolpaths[mop];
        Assert.DoesNotContain(path.Warnings, w => w.StartsWith("Error:"));
        Assert.Equal(-0.3, Cuts(path).Min(m => m.End.Z), 6);
    }

    // ---------------------------------------------------------------- scenario 9

    private static Workspace CarveSetup(double target)
    {
        var ws = Make();
        var rect = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 40 };
        ws.AddEntity(rect);
        var mop = ws.AddMop(MopType.VCarve, new Entity[] { rect });
        mop.Properties.SetValue(MopProp.ToolProfile, "VCutter");
        mop.Properties.SetValue(MopProp.ToolVeeAngle, 90.0);
        mop.Properties.SetValue(MopProp.ToolDiameter, 12.0);
        mop.Properties.SetValue(MopProp.StockSurface, 0.0);
        mop.Properties.SetValue(MopProp.TargetDepth, target);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.0);
        return ws;
    }

    [Fact]
    public void Scenario9_VCarveGcodeIsOnlyLinearAndIdenticalOnRepeatedRuns()
    {
        var ws = CarveSetup(-3);
        var first = Gcode(ws).Text;
        Assert.Contains("G1", first);
        Assert.True(OnlyLinearMoves(first));
        Assert.Equal(first, Gcode(ws).Text);
    }

    [Fact]
    public void Scenario9_FlatBottomNoneLeavesCentreUncutAndSameToolClearsIt()
    {
        var ws = CarveSetup(-3);
        var mop = ws.Drawing.Machining.Parts[0].Mops[0];
        ws.GenerateToolpaths();
        var none = ws.Toolpaths[mop];
        Assert.DoesNotContain(Cuts(none), m => Math.Abs(m.End.X - 5) < 0.3 && Math.Abs(m.End.Y - 20) < 0.3 && m.End.Z < -2.9);
        mop.Properties.SetValue(MopProp.FlatBottomClearing, "SameTool");
        ws.GenerateToolpaths();
        Assert.Contains(Cuts(ws.Toolpaths[mop]), m => Math.Abs(m.End.Z + 3) < 1e-6 && m.End.X > 5.0 && m.End.X < 15.0);
    }
}
