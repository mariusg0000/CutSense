// WHAT: Tests of the toolpath model and the Profile generator (T7), derived from the acceptance
// criteria of cam-operations-2d.md (Profile, Common behaviours) and acceptance-scenarios.md (1, 2).
// HOW: A drawing with one MOP is built in memory and the generated moves are inspected: bounding
// box of the cutting moves, distinct depths, plunge order and direction (shoelace area).
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class ProfileTests
{
    private static (Drawing Drawing, Mop Mop) Setup(params Entity[] entities)
    {
        var d = new Drawing();
        var ids = entities.Select(e => d.AddEntity(e).Id).ToArray();
        var mop = d.Machining.AddMop(MopType.Profile, ids);
        mop.Properties.SetValue(MopProp.ToolDiameter, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        return (d, mop);
    }

    private static Toolpath Run(Drawing d, Mop mop)
    {
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return ProfileGenerator.Generate(d, ctx, null);
    }

    private static RectangleEntity Rect(double w, double h, double x = 0) =>
        new() { LowerLeft = new Point3(x, 0, 0), Width = w, Height = h };

    private static List<Move> Cuts(Toolpath t) => t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();

    private static (double W, double H) Size(IEnumerable<Move> moves)
    {
        var p = moves.Select(m => m.End).ToList();
        return (p.Max(q => q.X) - p.Min(q => q.X), p.Max(q => q.Y) - p.Min(q => q.Y));
    }

    private static double Area(IEnumerable<Move> moves)
    {
        var p = moves.Select(m => m.End).ToList();
        double twice = 0;
        for (var i = 0; i < p.Count; i++) twice += p[i].X * p[(i + 1) % p.Count].Y - p[(i + 1) % p.Count].X * p[i].Y;
        return twice / 2;
    }

    [Fact]
    public void Outside_Rectangle_GivesRoundedRectangle56x36()
    {
        var (d, mop) = Setup(Rect(50, 30));
        var t = Run(d, mop);
        var (w, h) = Size(Cuts(t));
        Assert.Equal(56, w, 3);
        Assert.Equal(36, h, 3);
        var arcs = Cuts(t).Where(m => m.IsArc).ToList();
        Assert.Equal(4, arcs.Count);
        Assert.All(arcs, a => Assert.Equal(3, Math.Sqrt((a.End.X - a.Center.X) * (a.End.X - a.Center.X) + (a.End.Y - a.Center.Y) * (a.End.Y - a.Center.Y)), 3));
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void Inside_Rectangle_Gives44x24()
    {
        var (d, mop) = Setup(Rect(50, 30));
        mop.Properties.SetValue(MopProp.InsideOutside, "Inside");
        var (w, h) = Size(Cuts(Run(d, mop)));
        Assert.Equal(44, w, 3);
        Assert.Equal(24, h, 3);
    }

    [Fact]
    public void Scenario2_InsideCircle_RadiusThree_TenLevels()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 8 });
        mop.Properties.SetValue(MopProp.InsideOutside, "Inside");
        mop.Properties.SetValue(MopProp.ToolDiameter, 2.0);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        mop.Properties.SetValue(MopProp.TargetDepth, -5.0);
        mop.Properties.SetValue(MopProp.ClearancePlane, 1.5);
        var t = Run(d, mop);
        Assert.All(Cuts(t), m => Assert.Equal(3, Math.Sqrt(m.End.X * m.End.X + m.End.Y * m.End.Y), 3));
        var levels = Cuts(t).Select(m => m.End.Z).Distinct().ToList();
        Assert.Equal(10, levels.Count);
        Assert.Equal(-5, levels.Min(), 9);
        Assert.Equal(1.5, t.Moves[0].End.Z, 9);
        Assert.Equal(MoveType.Rapid, t.Moves[0].Type);
    }

    [Fact]
    public void Scenario1_Profile_23Levels()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 0.5 });
        mop.Properties.SetValue(MopProp.InsideOutside, "Inside");
        mop.Properties.SetValue(MopProp.ToolDiameter, 0.125);
        mop.Properties.SetValue(MopProp.StockSurface, -0.064);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.02);
        mop.Properties.SetValue(MopProp.TargetDepth, -0.51);
        var levels = Cuts(Run(d, mop)).Select(m => m.End.Z).Distinct().ToList();
        Assert.Equal(23, levels.Count);
        Assert.Equal(-0.084, levels[0], 9);
        Assert.Equal(-0.51, levels[^1], 9);
    }

    [Fact]
    public void OpenPolyline_ReversingMovesTheCutToTheOtherSide()
    {
        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, 0));
        line.Shape.Points.Add(new PolyPoint(20, 0));
        var (d, mop) = Setup(line);
        Assert.All(Cuts(Run(d, mop)), m => Assert.Equal(-3, m.End.Y, 3));
        line.Shape.Points.Reverse();
        Assert.All(Cuts(Run(d, mop)), m => Assert.Equal(3, m.End.Y, 3));
    }

    [Fact]
    public void MillingDirection_ClimbOutsideIsCcw_ConventionalIsCw_InsideReversed()
    {
        var (d, mop) = Setup(Rect(50, 30));
        Assert.True(Area(Cuts(Run(d, mop))) > 0);
        mop.Properties.SetValue(MopProp.MillingDirection, "Conventional");
        Assert.True(Area(Cuts(Run(d, mop))) < 0);
        mop.Properties.SetValue(MopProp.InsideOutside, "Inside");
        Assert.True(Area(Cuts(Run(d, mop))) > 0);
        mop.Properties.SetValue(MopProp.MillingDirection, "Climb");
        Assert.True(Area(Cuts(Run(d, mop))) < 0);
    }

    [Fact]
    public void MillingDirection_MixedAlternatesPerLevel()
    {
        var (d, mop) = Setup(Rect(50, 30));
        mop.Properties.SetValue(MopProp.MillingDirection, "Mixed");
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var cuts = Cuts(Run(d, mop));
        var first = cuts.Where(m => m.End.Z == -0.5).ToList();
        var second = cuts.Where(m => m.End.Z == -1).ToList();
        Assert.True(Area(first) > 0);
        Assert.True(Area(second) < 0);
    }

    [Fact]
    public void CutWidth_AddsParallelPasses_FarthestFirst_RoughingClearanceOffsets()
    {
        var (d, mop) = Setup(Rect(50, 30));
        mop.Properties.SetValue(MopProp.ToolDiameter, 2.0);
        mop.Properties.SetValue(MopProp.CutWidth, 4.0);
        mop.Properties.SetValue(MopProp.StepOver, 0.5);
        var t = Run(d, mop);
        var widths = new List<double>();
        foreach (var plunge in t.Moves.Select((m, i) => (m, i)).Where(x => x.m.Feed == FeedKind.Plunge).Select(x => x.i))
        {
            var run = t.Moves.Skip(plunge + 1).TakeWhile(m => m.Feed == FeedKind.Cut);
            widths.Add(Size(run).W);
        }
        Assert.Equal(new[] { 56.0, 54, 52 }, widths.Select(w => Math.Round(w, 3)));

        mop.Properties.SetValue(MopProp.CutWidth, 0.0);
        mop.Properties.SetValue(MopProp.RoughingClearance, 0.5);
        Assert.Equal(53, Size(Cuts(Run(d, mop))).W, 3);
    }

    [Fact]
    public void CutOrdering_DepthFirstVersusByLevel()
    {
        var (d, mop) = Setup(Rect(10, 10), Rect(10, 10, 100));
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var depthFirst = Run(d, mop).Moves.Where(m => m.Feed == FeedKind.Plunge).Select(m => m.End.Z).ToList();
        Assert.Equal(new[] { -0.5, -1, -0.5, -1 }, depthFirst);
        mop.Properties.SetValue(MopProp.CutOrdering, "ByLevel");
        var byLevel = Run(d, mop).Moves.Where(m => m.Feed == FeedKind.Plunge).Select(m => m.End.Z).ToList();
        Assert.Equal(new[] { -0.5, -0.5, -1, -1 }, byLevel);
    }

    [Fact]
    public void LinkingRetractsToClearanceUnlessWithinCrossoverDistance()
    {
        var (d, mop) = Setup(Rect(10, 10), Rect(10, 10, 20));
        var far = Run(d, mop);
        Assert.Contains(far.Moves, m => m.Type == MoveType.Rapid && m.End.Z == 5);
        // The end of the first contour is 20 from the start of the second: crossover 4 x 6 = 24.
        mop.Properties.SetValue(MopProp.MaxCrossoverDistance, 4.0);
        var near = Run(d, mop);
        Assert.Contains(near.Moves, m => m.Feed == FeedKind.Stepover);
        Assert.Equal(1, near.Moves.Count(m => m.Feed == FeedKind.Plunge));
    }

    [Fact]
    public void Warnings_NoToolDiameter_MissingSource_NoValidSource()
    {
        var (d, mop) = Setup(Rect(10, 10));
        mop.Properties.SetValue(MopProp.ToolDiameter, 0.0);
        var t = Run(d, mop);
        Assert.Empty(t.Moves);
        Assert.Single(t.Warnings);

        mop.Properties.SetValue(MopProp.ToolDiameter, 6.0);
        mop.PrimitiveIds.Add(999);
        Assert.Contains("999", Run(d, mop).Warnings.Single());

        var (d2, mop2) = Setup(Rect(4, 4));
        mop2.Properties.SetValue(MopProp.InsideOutside, "Inside");
        var collapsed = Run(d2, mop2);
        Assert.Empty(collapsed.Moves);
        Assert.NotEmpty(collapsed.Warnings);
    }
}

public class LeadMoveTests
{
    private static (Drawing Drawing, Mop Mop) Setup(Entity entity)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new[] { d.AddEntity(entity).Id });
        mop.Properties.SetValue(MopProp.ToolDiameter, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -6.0);
        return (d, mop);
    }

    private static Toolpath Run(Drawing d, Mop mop)
    {
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return ProfileGenerator.Generate(d, ctx, null);
    }

    private static PolylineEntity Line(double length)
    {
        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, 0));
        line.Shape.Points.Add(new PolyPoint(length, 0));
        return line;
    }

    [Fact]
    public void Spiral_AngleZero_ThreeLoopsThenOneFlatCircle()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 20 });
        mop.Properties.SetValue(MopProp.DepthIncrement, 2.0);
        mop.Properties.SetValue(MopProp.LeadInType, "Spiral");
        var t = Run(d, mop);
        var ramp = t.Moves.Where(m => m.Feed == FeedKind.LeadIn).ToList();
        var flat = t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();
        Assert.All(flat, m => Assert.Equal(-6, m.End.Z, 9));
        Assert.Equal(3 * flat.Count, ramp.Count);
        Assert.Equal(new[] { -2.0, -4, -6 }, ramp.Where((m, i) => (i + 1) % flat.Count == 0).Select(m => Math.Round(m.End.Z, 9)));
        for (var i = 1; i < ramp.Count; i++) Assert.True(ramp[i].End.Z <= ramp[i - 1].End.Z + 1e-12);
        Assert.Single(t.Moves, m => m.Feed == FeedKind.Plunge);
    }

    [Fact]
    public void Spiral_Angle15_RampsAtAngleThenLevelPassPerLevel()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 20 });
        mop.Properties.SetValue(MopProp.DepthIncrement, 2.0);
        mop.Properties.SetValue(MopProp.LeadInType, "Spiral");
        mop.Properties.SetValue(MopProp.LeadInSpiralAngle, 15.0);
        var t = Run(d, mop);
        var rampLength = t.LengthOf(m => m.Feed == FeedKind.LeadIn);
        var horizontal = 3 * 2 / Math.Tan(15 * Math.PI / 180);
        Assert.Equal(Math.Sqrt(horizontal * horizontal + 36), rampLength, 1);
        foreach (var z in new[] { -2.0, -4, -6 })
            Assert.Contains(t.Moves, m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z - z) < 1e-9);
        Assert.Equal(-6, t.Moves.Last(m => m.Feed == FeedKind.LeadIn).End.Z, 9);
    }

    [Fact]
    public void Spiral_OpenShape_WarnsAndPlunges()
    {
        var (d, mop) = Setup(Line(20));
        mop.Properties.SetValue(MopProp.LeadInType, "Spiral");
        var t = Run(d, mop);
        Assert.Single(t.Warnings);
        Assert.Contains(t.Moves, m => m.Feed == FeedKind.Plunge);
        Assert.DoesNotContain(t.Moves, m => m.Feed == FeedKind.LeadIn);
    }

    [Fact]
    public void Tangent_LeadInAndOut_MeetPathTangentiallyOnTheWasteSide()
    {
        var (d, mop) = Setup(Line(20));
        mop.Properties.SetValue(MopProp.LeadInType, "Tangent");
        mop.Properties.SetValue(MopProp.LeadInTangentRadius, 3.0);
        mop.Properties.SetValue(MopProp.LeadOutType, "Tangent");
        mop.Properties.SetValue(MopProp.LeadOutTangentRadius, 3.0);
        var t = Run(d, mop);
        // Outside = right of the travel direction: toolpath at y = -3, waste further to -y.
        var lead = t.Moves.Select((m, i) => (m, i)).Where(x => x.m.Feed == FeedKind.LeadIn).ToList();
        var arc = Assert.Single(lead).m;
        var from = t.Moves[lead[0].i - 1].End;
        Assert.Equal(0, arc.End.X, 6);
        Assert.Equal(-3, arc.End.Y, 6);
        Assert.Equal(-6, from.Y, 6);              // arrives from the waste side
        Assert.Equal(-3, from.X, 6);
        Assert.Equal(MoveType.ArcCw, arc.Type);
        // Tangent at the end of a clockwise arc is (sin a, -cos a), a = angle from the centre: here +X.
        var (cx, cy) = (arc.Center.X, arc.Center.Y);
        var a = Math.Atan2(arc.End.Y - cy, arc.End.X - cx);
        Assert.Equal(1, Math.Sin(a), 6);

        var last = t.Moves.Last(m => m.Feed == FeedKind.LeadOut);
        Assert.Equal(23, last.End.X, 6);           // x = 20 + radius
        Assert.Equal(-6, last.End.Y, 6);
        Assert.Equal(MoveType.ArcCw, last.Type);
    }

    [Fact]
    public void Tangent_BadRadius_WarnsAndPlunges()
    {
        var (d, mop) = Setup(Line(20));
        mop.Properties.SetValue(MopProp.LeadInType, "Tangent");
        mop.Properties.SetValue(MopProp.LeadInTangentRadius, 0.0);
        var t = Run(d, mop);
        Assert.Single(t.Warnings);
        Assert.DoesNotContain(t.Moves, m => m.Feed == FeedKind.LeadIn);
    }

    [Fact]
    public void SpiralLeadOut_IsNotSupported_Warns()
    {
        var (d, mop) = Setup(Line(20));
        mop.Properties.SetValue(MopProp.LeadOutType, "Spiral");
        Assert.Single(Run(d, mop).Warnings);
    }
}

public class TabTests
{
    private static (Drawing Drawing, Mop Mop) Setup(params Entity[] entities)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, entities.Select(e => d.AddEntity(e).Id).ToArray());
        mop.Properties.SetValue(MopProp.ToolDiameter, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -6.0);
        mop.Properties.SetValue(MopProp.TabMethod, "Automatic");
        mop.Properties.SetValue(MopProp.TabDistance, 80.0);
        mop.Properties.SetValue(MopProp.TabHeight, 2.0);
        mop.Properties.SetValue(MopProp.TabWidth, 4.0);
        return (d, mop);
    }

    private static Toolpath Run(Drawing d, Mop mop)
    {
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return ProfileGenerator.Generate(d, ctx, null);
    }

    private static RectangleEntity Square(double size, double x = 0) =>
        new() { LowerLeft = new Point3(x, x, 0), Width = size, Height = size };

    private static Polyline Closed(double size, double at = 0)
    {
        var p = new Polyline { Closed = true };
        p.Points.Add(new PolyPoint(at, at));
        p.Points.Add(new PolyPoint(at + size, at));
        p.Points.Add(new PolyPoint(at + size, at + size));
        p.Points.Add(new PolyPoint(at, at + size));
        return p;
    }

    private static TabSettings Settings(double distance, int min, int max, TabMethod method = TabMethod.Automatic, double threshold = 0) =>
        new(method, distance, min, max, threshold, 2, 4, TabStyle.Square, false, 0);

    [Fact]
    public void Plan_CountIsRoundedDistanceClampedToMinAndMax()
    {
        var sources = new[] { Closed(40) };                       // perimeter 160
        Assert.Equal(4, Tabs.Plan(sources, Settings(30, 2, 4), new Point3[0], 0.01)[0].Count);
        Assert.Equal(5, Tabs.Plan(sources, Settings(30, 2, 8), new Point3[0], 0.01)[0].Count);
        Assert.Equal(2, Tabs.Plan(sources, Settings(0, 2, 8), new Point3[0], 0.01)[0].Count);
        Assert.Equal(3, Tabs.Plan(sources, Settings(1000, 3, 8), new Point3[0], 0.01)[0].Count);
        Assert.Empty(Tabs.Plan(sources, Settings(30, 2, 8, TabMethod.Automatic, 200), new Point3[0], 0.01));
        Assert.Empty(Tabs.Plan(sources, Settings(30, 2, 8, TabMethod.None), new Point3[0], 0.01));
    }

    [Fact]
    public void Plan_OuterAndInnerOnlyTakeTheirShapes()
    {
        var sources = new[] { Closed(40), Closed(10, 15) };
        Assert.Equal(new[] { 0 }, Tabs.Plan(sources, Settings(80, 2, 8, TabMethod.AutomaticOuter), new Point3[0], 0.01).Keys);
        Assert.Equal(new[] { 1 }, Tabs.Plan(sources, Settings(80, 2, 8, TabMethod.AutomaticInner), new Point3[0], 0.01).Keys);
    }

    [Fact]
    public void Plan_ManualPointsGoToTheNearestShape()
    {
        var sources = new[] { Closed(40), Closed(10, 100) };
        var plan = Tabs.Plan(sources, Settings(80, 2, 8, TabMethod.Manual), new[] { new Point3(20, 0, 0), new Point3(105, 100, 0) }, 0.01);
        Assert.Single(plan[0]);
        Assert.Single(plan[1]);
    }

    [Fact]
    public void Square_TabsHoldTheToolAtTabTopForWidthPlusToolDiameter()
    {
        var (d, mop) = Setup(Square(40));
        var t = Run(d, mop);
        var top = t.Moves.Where(m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z + 4) < 1e-9).ToList();
        Assert.Equal(2 * 10, t.LengthOf(m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z + 4) < 1e-9), 3);
        Assert.Equal(2, t.Moves.Count(m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9));
        Assert.Equal(3, t.Moves.Count(m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 6) < 1e-9));  // entry + 2 drops
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void Manual_TabIsCentredOnTheNearestPointOfTheToolpath()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.TabMethod, "Manual");
        mop.TabPoints.Add(new Point3(20, 0, 0));
        var t = Run(d, mop);
        var top = t.Moves.Where(m => Math.Abs(m.End.Z + 4) < 1e-9).ToList();
        Assert.Equal(-3, top.Max(m => m.End.Y), 6);
        Assert.Equal(15, top.Min(m => m.End.X), 6);
        Assert.Equal(25, top.Max(m => m.End.X), 6);
    }

    [Fact]
    public void PathNeverStartsInsideATab()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.TabMethod, "Manual");
        foreach (var p in new[] { new Point3(20, 0, 0), new Point3(40, 20, 0), new Point3(20, 40, 0), new Point3(0, 20, 0) })
            mop.TabPoints.Add(p);
        var t = Run(d, mop);
        var firstDown = t.Moves.First(m => m.Feed == FeedKind.Plunge);
        Assert.Equal(-6, firstDown.End.Z, 9);
        Assert.Equal(4, t.Moves.Count(m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9));
    }

    [Fact]
    public void Triangle_RampsDownAtFortyFiveDegreesAndSkipCrossesWithRapid()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.TabStyle, "Triangle");
        var t = Run(d, mop);
        Assert.DoesNotContain(t.Moves, m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9);
        // Per tab: flat top 10 plus the rising 45 degree ramp (2 horizontal, 2 vertical); the falling ramp ends at -6.
        Assert.Equal(2 * (10 + 2 * Math.Sqrt(2)), t.LengthOf(m => m.Feed == FeedKind.Cut && m.End.Z > -6 + 1e-6), 1);

        mop.Properties.SetValue(MopProp.TabStyle, "Skip");
        var skip = Run(d, mop);
        Assert.Equal(2, skip.Moves.Count(m => m.Type == MoveType.Rapid && Math.Abs(m.End.Z + 4) < 1e-9));
    }

    [Fact]
    public void Square_WithLeadIns_LeavesTheTabOnARamp()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.TabUseLeadIns, true);
        mop.Properties.SetValue(MopProp.LeadInSpiralAngle, 45.0);
        var t = Run(d, mop);
        Assert.Equal(2 * 2 * Math.Sqrt(2), t.LengthOf(m => m.Feed == FeedKind.LeadIn), 1);
        Assert.Equal(2, t.Moves.Count(m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9));   // the rises only
    }

    [Fact]
    public void LevelsAtOrAboveTheTabTop_AreCutWithoutTabs()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.DepthIncrement, 2.0);
        var t = Run(d, mop);
        // Level -4 is plunged to once; the two tabs of level -6 each rise to -4.
        Assert.Equal(3, t.Moves.Count(m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9));
    }

    [Fact]
    public void Warnings_TabHeightAtSurface_OpenShapeEnd_SpiralLeadIn()
    {
        var (d, mop) = Setup(Square(40));
        mop.Properties.SetValue(MopProp.TabHeight, 6.0);
        Assert.Contains("tab height", Run(d, mop).Warnings.Single());

        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, 0));
        line.Shape.Points.Add(new PolyPoint(40, 0));
        var (d2, mop2) = Setup(line);
        mop2.Properties.SetValue(MopProp.TabMethod, "Manual");
        mop2.TabPoints.Add(new Point3(1, 0, 0));
        var open = Run(d2, mop2);
        Assert.Single(open.Warnings);
        Assert.DoesNotContain(open.Moves, m => m.Feed == FeedKind.Plunge && Math.Abs(m.End.Z + 4) < 1e-9);

        var (d3, mop3) = Setup(Square(40));
        mop3.Properties.SetValue(MopProp.LeadInType, "Spiral");
        var spiral = Run(d3, mop3);
        Assert.Single(spiral.Warnings);
        Assert.DoesNotContain(spiral.Moves, m => m.Feed == FeedKind.LeadIn);
    }

    [Fact]
    public void ManualTabs_SurviveSaveAndLoad()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        mop.TabPoints.Add(new Point3(1, 2, 3));
        var back = CamAll.Core.Io.DrawingFile.FromJson(CamAll.Core.Io.DrawingFile.ToJson(d));
        Assert.Equal(new Point3(1, 2, 3), Assert.Single(back.Machining.Parts[0].Mops[0].TabPoints));
    }
}

public class CornerOvercutTests
{
    [Fact]
    public void InsideSquare_OvercutVisitsEachCornerPoint()
    {
        var d = new Drawing();
        var rect = d.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 20 });
        var mop = d.Machining.AddMop(MopType.Profile, new[] { rect.Id });
        mop.Properties.SetValue(MopProp.ToolDiameter, 4.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        mop.Properties.SetValue(MopProp.InsideOutside, "Inside");
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var plain = ProfileGenerator.Generate(d, ctx, null);
        Assert.DoesNotContain(plain.Moves, m => Math.Abs(m.End.X) < 1e-6 && Math.Abs(m.End.Y) < 1e-6);
        mop.Properties.SetValue(MopProp.CornerOvercut, true);
        var cut = ProfileGenerator.Generate(d, ctx, null);
        foreach (var (x, y) in new[] { (0.0, 0.0), (20.0, 0.0), (20.0, 20.0), (0.0, 20.0) })
            Assert.Contains(cut.Moves, m => Math.Abs(m.End.X - x) < 1e-6 && Math.Abs(m.End.Y - y) < 1e-6);
    }
}
