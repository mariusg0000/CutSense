// WHAT: Tests of the V-Carve generator from the acceptance criteria of cam-operations-vcarve.md.
// HOW: Shapes are rectangles and circles; the toolpath is checked at known skeleton points
// (centre line, corner branch), for depth limits, passes, flat clearing, inlay and tool errors.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class VCarveTests
{
    private static (Drawing, Mop) Setup(double angle, double toolDiameter, double target, params Entity[] entities)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.VCarve, entities.Select(e => d.AddEntity(e).Id).ToArray());
        TestTools.Use(mop, toolDiameter, ToolProfile.VCutter, angle);
        mop.Properties.SetValue(MopProp.TargetDepth, target);
        return (d, mop);
    }

    private static Toolpath Run(Drawing d, Mop mop) =>
        VCarveGenerator.Generate(d, new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop,
            new PresetResolver(new[] { new PresetLibrary("Standard-mm") })), TestTools.Of(mop));

    private static RectangleEntity Rect(double w, double h, double x = 0, double y = 0) =>
        new() { LowerLeft = new Point3(x, y, 0), Width = w, Height = h };

    private static List<Move> Cuts(Toolpath t) => t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();

    [Fact]
    public void Rectangle_CentreLineDepthAndCornerBranch()
    {
        var (d, mop) = Setup(90, 12, -6, Rect(10, 40));
        var t = Run(d, mop);
        Assert.Contains(t.Moves, m => Math.Abs(m.End.X - 5) < 0.02 && Math.Abs(m.End.Y - 5) < 0.02 && Math.Abs(m.End.Z + 5) < 0.02);
        Assert.Equal(-5, Cuts(t).Min(m => m.End.Z), 2);
        // The branch from the corner (0, 0) reaches the first junction (5, 5) at Z = -5: depth equals the distance along the diagonal.
        var branch = Cuts(t).First(m => Math.Abs(m.End.X - 5) < 0.02 && Math.Abs(m.End.Y - 5) < 0.02);
        var from = t.Moves[t.Moves.IndexOf(branch) - 1].End;
        Assert.Contains(from.X, new[] { 0.0, 10.0 });        // a corner of the rectangle
        Assert.Equal(0, from.Z, 6);                          // entered at the surface
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void Rectangle_StartsAtACornerAtSurfaceWithoutPlungingIntoMaterial()
    {
        var (d, mop) = Setup(90, 12, -6, Rect(10, 40));
        var t = Run(d, mop);
        Assert.All(t.Moves.Where(m => m.Feed == FeedKind.Plunge), m => Assert.True(m.End.Z >= -1e-9));
        var firstCut = t.Moves.FindIndex(m => m.Feed == FeedKind.Cut);
        Assert.Equal(0, t.Moves[firstCut - 1].End.Z, 9);                 // the tool is at the surface when the first cut starts
    }

    [Fact]
    public void SixtyDegreeCutter_CentreDepthIsHalfWidthOverTanThirty()
    {
        var (d, mop) = Setup(60, 12, -10, Rect(6, 40));
        Assert.Equal(-3 / Math.Tan(30 * Math.PI / 180), Cuts(Run(d, mop)).Min(m => m.End.Z), 2);
    }

    [Fact]
    public void CutterReach_FlatAreaIsLeftWithNoneAndClearedByTheFlatTool()
    {
        var (d, mop) = Setup(90, 6, -3, Rect(20, 40));
        var none = Run(d, mop);
        Assert.Equal(-3, Cuts(none).Min(m => m.End.Z), 6);
        Assert.DoesNotContain(none.Moves, m => m.Feed == FeedKind.Cut && Math.Abs(m.End.X - 5) < 0.3 && Math.Abs(m.End.Y - 20) < 0.3 && m.End.Z < -2.9);

        Assert.Null(none.FollowUp);
        var flat = TestTools.AddFlat(mop, 3);
        var t = Run(d, mop);
        Assert.Equal(flat, t.FollowUpTool);
        Assert.True(t.CutLength > none.CutLength);                              // Simple adds the outline pass that cuts the sloped walls down to the floor
        var follow = t.FollowUp!;
        Assert.All(follow.Moves.Where(m => m.Feed == FeedKind.Cut), m => Assert.Equal(-3, m.End.Z, 6));
        Assert.Contains(follow.Moves, m => m.Feed == FeedKind.Cut && Math.Abs(m.End.X - 4.5) < 0.01);
        // The 3 mm tool stays inside the flat floor (x 3..17): its centre is at least 1.5 from the floor edge.
        Assert.All(follow.Moves.Where(m => m.Feed == FeedKind.Cut), m => Assert.InRange(m.End.X, 4.5 - 1e-6, 15.5 + 1e-6));
    }

    [Fact]
    public void FlatAreasToGeometry_IsTheRegionInsetByTheLimitRadius()
    {
        var (d, mop) = Setup(90, 6, -3, Rect(20, 40));
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var flat = VCarveGenerator.FlatAreas(d, ctx, TestTools.Of(mop));
        var box = Box3.FromPoints(flat.SelectMany(p => p.Flatten(0.01)));
        Assert.Equal(14, box.Max.X - box.Min.X, 3);
        Assert.Equal(34, box.Max.Y - box.Min.Y, 3);

        var (d2, mop2) = Setup(90, 6, -3, Rect(6, 40));
        var ctx2 = new MopContext(d2.Machining, d2.Machining.PartOf(mop2)!, mop2, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        Assert.Empty(VCarveGenerator.FlatAreas(d2, ctx2, null));
    }

    [Fact]
    public void Simple_TargetDepthZeroIsNoLimitAndKeepsTheEdgesStraight()
    {
        var (d, mop) = Setup(90, 12, 0, Rect(12, 40));
        var t = Run(d, mop);
        Assert.Equal(-6, Cuts(t).Min(m => m.End.Z), 6);
        Assert.Empty(t.Warnings);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        Assert.Empty(VCarveGenerator.FlatAreas(d, ctx, TestTools.Of(mop)));
        // Every cut tip touches both sides: depth equals the distance to the nearest edge.
        Assert.All(Cuts(t), m => Assert.Equal(Math.Min(Math.Min(m.End.X, 12 - m.End.X), Math.Min(m.End.Y, 40 - m.End.Y)), -m.End.Z, 2));
    }

    [Fact]
    public void Simple_TargetDepthLimitsTheDepthAndTheFlatToolClearsTheFloor()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(20, 40));
        var none = Run(d, mop);
        Assert.Equal(-3, Cuts(none).Min(m => m.End.Z), 6);
        Assert.Contains(none.Warnings, w => w.Contains("Flat Clearing Tool"));
        TestTools.AddFlat(mop, 3);
        var t = Run(d, mop);
        Assert.Empty(t.Warnings);
        Assert.All(t.FollowUp!.Moves.Where(m => m.Feed == FeedKind.Cut), m => Assert.Equal(-3, m.End.Z, 6));
    }

    [Fact]
    public void Simple_TargetDepthBelowTheReachOrZeroDoesNotLimit()
    {
        var (d0, m0) = Setup(90, 12, 0, Rect(20, 40));
        Assert.Equal(-6, Cuts(Run(d0, m0)).Min(m => m.End.Z), 6);
        var (d, mop) = Setup(90, 12, -8, Rect(20, 40));
        Assert.Equal(-6, Cuts(Run(d, mop)).Min(m => m.End.Z), 6);
    }

    [Fact]
    public void Simple_TooSmallCutterWarnsAndLimitsTheDepth()
    {
        var (d, mop) = Setup(90, 6, -20, Rect(12, 40));
        var t = Run(d, mop);
        Assert.Equal(-3, Cuts(t).Min(m => m.End.Z), 6);
        Assert.Contains(t.Warnings, w => w.Contains("cutter limits"));
    }

    [Fact]
    public void DepthIncrement_PassesAreLimitedThenFull()
    {
        var (d, mop) = Setup(90, 20, -10, Rect(10, 40));
        mop.Properties.SetValue(MopProp.DepthIncrement, 2.0);
        var t = Run(d, mop);
        var rapids = t.Moves.Select((m, i) => (m, i)).Where(x => x.m.Type == MoveType.Rapid && x.m.End.Z == 5).Select(x => x.i).ToList();
        var floors = new List<double>();
        for (var k = 0; k < rapids.Count; k++)
        {
            var end = k + 1 < rapids.Count ? rapids[k + 1] : t.Moves.Count;
            floors.Add(t.Moves.Skip(rapids[k]).Take(end - rapids[k]).Min(m => m.End.Z));
        }
        var distinct = floors.Where(f => f < 0).Select(f => Math.Round(f, 6)).Distinct().OrderByDescending(f => f).ToList();
        Assert.Equal(new[] { -2.0, -4.0, -5.0 }, distinct);
    }

    [Fact]
    public void Tool_NotAVCutterOrBadAngleIsAnError()
    {
        var (d, mop) = Setup(90, 12, -6, Rect(10, 40));
        TestTools.Use(mop, 12, ToolProfile.EndMill);
        var t = Run(d, mop);
        Assert.Empty(t.Moves);
        Assert.Contains(t.Warnings, w => w.StartsWith("Error:"));
        TestTools.Use(mop, 12, ToolProfile.VCutter, 0);
        t = Run(d, mop);
        Assert.Empty(t.Moves);
        Assert.Contains(t.Warnings, w => w.StartsWith("Error:"));
    }

    [Fact]
    public void RingStroke_HasOnePlungeAndTextLikeHolesAreNotCarved()
    {
        var (d, mop) = Setup(90, 30, -20, new CircleEntity { Diameter = 20 }, new CircleEntity { Diameter = 10 });
        var t = Run(d, mop);
        Assert.Equal(1, t.Moves.Count(m => m.Feed == FeedKind.Plunge));
        Assert.Equal(-2.5, Cuts(t).Min(m => m.End.Z), 1);
        Assert.All(t.Moves.Where(m => m.Feed == FeedKind.Cut), m => Assert.InRange(Math.Sqrt(m.End.X * m.End.X + m.End.Y * m.End.Y), 7.4, 7.6));
    }

    [Fact]
    public void OverlappingCircles_AreCarvedAsTheirUnionAndOpenShapesAreReported()
    {
        var line = new LineEntity();
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(5, 5, 0));
        var (d, mop) = Setup(90, 40, -30, new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 20 },
            new CircleEntity { Center = new Point3(10, 0, 0), Diameter = 20 }, line);
        var t = Run(d, mop);
        Assert.Contains(t.Warnings, w => w.Contains("open shapes"));
        Assert.Contains(t.Moves, m => m.Feed == FeedKind.Cut && m.End.X > 14.9);       // reaches the far circle's side
        Assert.Contains(t.Moves, m => m.Feed == FeedKind.Cut && m.End.X < 0.1 && m.End.X > -0.1 || m.End.X < 5);
    }

    [Fact]
    public void Inlay_MaleClampsAtTheGapAndWarnsWhenMarginIsTooSmall()
    {
        var (d, mop) = Setup(90, 40, -3, Rect(20, 20));
        mop.Properties.SetValue(MopProp.InlayMode, "Male");
        mop.Properties.SetValue(MopProp.InlayGap, 0.2);
        mop.Properties.SetValue(MopProp.InlayMargin, 8.0);
        var t = Run(d, mop);
        Assert.Equal(-2.8, Cuts(t).Min(m => m.End.Z), 3);
        Assert.Empty(t.Warnings);

        mop.Properties.SetValue(MopProp.InlayMargin, 4.0);
        t = Run(d, mop);
        Assert.Equal(-2.0, Cuts(t).Min(m => m.End.Z), 1);
        Assert.Contains(t.Warnings, w => w.Contains("Inlay Margin"));
    }

    [Fact]
    public void Inlay_FemaleClearsTheFloorAtTargetDepth()
    {
        var (d, mop) = Setup(90, 40, -3, Rect(20, 20));
        mop.Properties.SetValue(MopProp.InlayMode, "Female");
        TestTools.AddFlat(mop, 2);
        var t = Run(d, mop);
        Assert.Equal(-3, Cuts(t).Min(m => m.End.Z), 6);
        // Floor ring: the limit radius 3 from the wall plus the 1 mm flat tool radius.
        Assert.Contains(t.FollowUp!.Moves, m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z + 3) < 1e-6 && Math.Abs(m.End.X - 4) < 0.1);
    }

    private static Toolpath RunAdvanced(Drawing d, Mop mop)
    {
        mop.Properties.SetValue(MopProp.VCarveMode, "Advanced");
        return Run(d, mop);
    }

    [Fact]
    public void Advanced_RingIsInsetByDepthAtTargetDepth()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 30));
        var t = RunAdvanced(d, mop);
        var ring = Cuts(t).Where(m => Math.Abs(m.End.Z + 3) < 1e-6).ToList();
        Assert.NotEmpty(ring);
        Assert.All(ring, m => Assert.True(Math.Min(Math.Min(m.End.X, 30 - m.End.X), Math.Min(m.End.Y, 30 - m.End.Y)) > 3 - 1e-6));
        Assert.Contains(ring, m => Math.Abs(m.End.X - 3) < 1e-6 && Math.Abs(m.End.Y - 3) < 1e-6);
        Assert.DoesNotContain(Cuts(t), m => m.End.Z < -3 - 1e-6);
    }

    [Fact]
    public void Advanced_CornerRisesToTheOutlineCorner()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 30));
        var t = RunAdvanced(d, mop);
        Assert.Contains(t.Moves, m => m.Feed == FeedKind.Cut && Math.Abs(m.End.X) < 1e-6 && Math.Abs(m.End.Y) < 1e-6 && Math.Abs(m.End.Z) < 1e-6);
    }

    [Fact]
    public void Advanced_NarrowStrokeKeepsTheSkeletonDepth()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(4, 40));
        var t = RunAdvanced(d, mop);
        Assert.Equal(-2, Cuts(t).Min(m => m.End.Z), 2);
    }

    [Fact]
    public void Advanced_FlatAreaIsTheInsetRegion()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 30));
        mop.Properties.SetValue(MopProp.VCarveMode, "Advanced");
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var flat = Assert.Single(VCarveGenerator.FlatAreas(d, ctx, TestTools.Of(mop)));
        Assert.Equal(3, flat.Points.Min(q => q.Position.X), 6);
        Assert.Equal(27, flat.Points.Max(q => q.Position.X), 6);
        Assert.Equal(3, flat.Points.Min(q => q.Position.Y), 6);
        Assert.Equal(27, flat.Points.Max(q => q.Position.Y), 6);
    }

    [Fact]
    public void FlatTool_GcodeChangesToolForTheClearing()
    {
        var ws = new CutSense.Core.Session.Workspace();
        var rect = Rect(20, 40);
        ws.AddEntity(rect);
        var mop = ws.AddMop(MopType.VCarve, new Entity[] { rect });
        TestTools.Install(ws, mop, 6.0, ToolProfile.VCutter, 90);
        var v = Convert.ToInt32(mop.Properties.Get(MopProp.ToolNumber).Value);
        var flat = TestTools.InstallFlat(ws, mop, 3);
        var text = ws.ProduceGcode().Text;
        var first = text.IndexOf("T" + v, StringComparison.Ordinal);
        var second = text.IndexOf("T" + flat, first + 1, StringComparison.Ordinal);
        Assert.True(first >= 0 && second > first, text[..Math.Min(text.Length, 600)]);
    }

    [Fact]
    public void FemaleWithoutFlatTool_Warns()
    {
        var (d, mop) = Setup(90, 6, -3, Rect(20, 40));
        mop.Properties.SetValue(MopProp.InlayMode, "Female");
        Assert.Contains(Run(d, mop).Warnings, w => w.Contains("Flat Clearing Tool"));
    }

    [Fact]
    public void Advanced_FlatToolClearsTheCentreInsideTheInset()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 60));
        TestTools.AddFlat(mop, 4);
        var t = RunAdvanced(d, mop);
        var cuts = t.FollowUp!.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();
        Assert.All(cuts, m => Assert.Equal(-3, m.End.Z, 6));
        Assert.Contains(cuts, m => Math.Abs(m.End.X - 15) < 1);
        Assert.Equal(5, cuts.Min(m => m.End.X), 6);
        Assert.All(cuts, m => Assert.InRange(m.End.X, 5 - 1e-6, 25 + 1e-6));     // inset 3 plus the 2 mm tool radius
    }

    private static List<double> Levels(Toolpath t) =>
        t.FollowUp!.Moves.Where(m => m.Feed == FeedKind.Cut).Select(m => Math.Round(m.End.Z, 6)).Distinct().OrderByDescending(z => z).ToList();

    [Fact]
    public void FlatClearing_RunsInLevelsOfItsOwnIncrement()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 60));
        TestTools.AddFlat(mop, 3);
        mop.Properties.SetValue(MopProp.FlatClearingDepthIncrement, 1.0);
        var t = RunAdvanced(d, mop);
        Assert.Equal(new List<double> { -1, -2, -3 }, Levels(t));
        // Level -1: the wall slope puts the cut at inset 1, the 3 mm tool centre at 1 + 1.5 more.
        Assert.All(t.FollowUp!.Moves.Where(m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z + 1) < 1e-6), m => Assert.InRange(m.End.X, 2.5 - 1e-6, 27.5 + 1e-6));
    }

    [Fact]
    public void FlatClearing_ZeroIncrementIsOnePassAndVDepthIncrementIsIgnored()
    {
        var (d, mop) = Setup(90, 12, -3, Rect(30, 60));
        TestTools.AddFlat(mop, 3);
        mop.Properties.SetValue(MopProp.DepthIncrement, 1.0);
        Assert.Equal(new List<double> { -3 }, Levels(RunAdvanced(d, mop)));
    }

    [Fact]
    public void FlatClearing_NarrowIslandStartsAtItsOwnHeight()
    {
        // Wide block (30) and narrow block (10, x 50..60): the V pass leaves the narrow one nothing above level 2.
        var (d, mop) = Setup(90, 12, -3, Rect(30, 30), Rect(10, 30, 50));
        TestTools.AddFlat(mop, 1);
        mop.Properties.SetValue(MopProp.FlatClearingDepthIncrement, 1.0);
        var moves = RunAdvanced(d, mop).FollowUp!.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();
        Assert.All(moves.Where(m => Math.Abs(m.End.Z + 1) < 1e-6), m => Assert.True(m.End.X < 30));
        Assert.Contains(moves, m => Math.Abs(m.End.Z + 2) < 1e-6 && m.End.X > 50);
    }

    // ---------------------------------------------------------------- inspector rows

    private static (CutSense.Core.Session.Workspace Ws, Mop Mop) RowsSetup()
    {
        var ws = new CutSense.Core.Session.Workspace();
        var rect = Rect(20, 40);
        ws.AddEntity(rect);
        var mop = ws.AddMop(MopType.VCarve, new Entity[] { rect });
        TestTools.Install(ws, mop, 12, ToolProfile.VCutter, 90);
        return (ws, mop);
    }

    private static List<CutSense.Core.Session.PropertyRow> Shown(CutSense.Core.Session.Workspace ws, Mop mop) =>
        CutSense.Core.Session.PropertyRows.For(ws, mop).Where(r => r.IsShown).ToList();

    [Fact]
    public void Rows_SectionOrderAndVisibilityFollowTheMode()
    {
        var (ws, mop) = RowsSetup();
        var simple = Shown(ws, mop);
        var order = simple.Select(r => r.Section).Distinct().ToList();
        Assert.Equal(new[] { "Header", "Tool", "Depth" }, order.Take(3));
        Assert.Equal(new[] { "Feeds and speeds", "More" }, order.TakeLast(2));
        Assert.Contains(simple, r => r.Name == "Target Depth");
        Assert.DoesNotContain(simple, r => r.Name is "Inlay Margin" or "Inlay Gap" or "Flat Clearing Step Over");
        mop.Properties.SetValue(MopProp.VCarveMode, "Advanced");
        mop.Properties.SetValue(MopProp.InlayMode, "Female");
        var advanced = Shown(ws, mop);
        Assert.Contains(advanced, r => r.Name == "Target Depth");
        Assert.Contains(advanced, r => r.Name == "Inlay Margin");
    }

    [Fact]
    public void Rows_ToolChoicesAreVCuttersAndInfoShowsTheTool()
    {
        var (ws, mop) = RowsSetup();
        var rows = CutSense.Core.Session.PropertyRows.For(ws, mop);
        var tool = rows.Single(r => r.Name == "Tool");
        var library = ws.Libraries.Tools.First(t => t.Name == "Default-mm");
        Assert.All(tool.Choices, c => Assert.Equal(ToolProfile.VCutter, library.Tools.First(t => t.Name == c).Profile));
        Assert.Equal("Ø12 · V 90°", rows.Single(r => r.Name == "Tool Info").Get());
        var flat = rows.Single(r => r.Name == "Flat Clearing Tool");
        Assert.Equal("None", flat.Choices[0]);
        Assert.DoesNotContain(flat.Choices.Skip(1), c => library.Tools.First(t => t.Name == c).Profile == ToolProfile.VCutter);
    }

    [Fact]
    public void Rows_ClearingAFieldResetsItAndPlaceholderShowsTheInheritedValue()
    {
        var (ws, mop) = RowsSetup();
        var row = CutSense.Core.Session.PropertyRows.For(ws, mop).Single(r => r.Name == "Depth Increment");
        var inherited = row.Placeholder!();
        row.Set!("0.7");
        Assert.True(row.IsOwn!());
        Assert.Equal("0.7", row.Get());
        row.Set!("");
        Assert.False(row.IsOwn!());
        Assert.Equal(inherited, row.Get());
        Assert.Equal("mm", row.Unit);
        Assert.Equal(CutSense.Core.Session.RowKind.Segmented, CutSense.Core.Session.PropertyRows.For(ws, mop).Single(r => r.Name == "VCarve Mode").Kind);
    }

    [Fact]
    public void Rows_FlatStepOverAppearsWithAFlatTool()
    {
        var (ws, mop) = RowsSetup();
        Assert.DoesNotContain(Shown(ws, mop), r => r.Name == "Flat Clearing Step Over");
        TestTools.InstallFlat(ws, mop, 3);
        Assert.Contains(Shown(ws, mop), r => r.Name == "Flat Clearing Step Over");
    }
}
