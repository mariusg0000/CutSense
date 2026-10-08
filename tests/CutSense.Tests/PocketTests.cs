// WHAT: Tests of the region fill patterns and the Pocket generator (T9), derived from
// cam-operations-2d.md (Pocket, Common behaviours), cad-entities.md (Region fill patterns) and
// acceptance-scenarios.md (1, 3).
// HOW: Regions and drawings are built in memory; moves are inspected through distances to known
// centres, bounding boxes, distinct depths and traversal order.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class PocketTests
{
    private static (Drawing Drawing, Mop Mop) Setup(params Entity[] entities)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Pocket, entities.Select(e => d.AddEntity(e).Id).ToArray());
        TestTools.Use(mop, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        return (d, mop);
    }

    private static Toolpath Run(Drawing d, Mop mop)
    {
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return PocketGenerator.Generate(d, ctx, TestTools.Of(ctx.Mop));
    }

    private static RectangleEntity Square(double size) =>
        new() { LowerLeft = new Point3(-size / 2, -size / 2, 0), Width = size, Height = size };

    private static Polyline Rect(double size)
    {
        var p = new Polyline { Closed = true };
        p.Points.Add(new PolyPoint(-size / 2, -size / 2));
        p.Points.Add(new PolyPoint(size / 2, -size / 2));
        p.Points.Add(new PolyPoint(size / 2, size / 2));
        p.Points.Add(new PolyPoint(-size / 2, size / 2));
        return p;
    }

    private static List<Move> Cuts(Toolpath t) => t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();

    private static double Half(IEnumerable<Move> moves) => moves.Max(m => Math.Max(Math.Abs(m.End.X), Math.Abs(m.End.Y)));

    // ------------------------------------------------------------ region fill

    [Fact]
    public void Fill_OutsideOffsets_ConcentricSquaresAtStepFromTheEdge()
    {
        var region = Shapes2D.Offset(new[] { Rect(40) }, -1, 0.001);     // margin 1
        var pieces = RegionFill.Fill(region, RegionFillStyle.OutsideOffsets, 2, 0.001);
        var halves = pieces.Select(p => p.Path.Extents().Max.X).ToList();
        // Innermost first; distances from the edge 1, 3, 5, ... => half widths 19, 17, 15, ...
        Assert.Equal(19.0, halves[^1], 6);
        Assert.Equal(17.0, halves[^2], 6);
        Assert.Equal(15.0, halves[^3], 6);
        Assert.All(pieces, p => Assert.False(p.AroundIsland));
    }

    [Fact]
    public void Fill_Hatch_ZigzagsAndStaysInsideTheRegion()
    {
        var region = new List<Polyline> { Rect(40) };
        var pieces = RegionFill.Fill(region, RegionFillStyle.HorizontalHatch, 5, 0.001);
        Assert.InRange(pieces.Count, 7, 9);                              // rows -20 .. 20 in steps of 5; edge rows may lie on the boundary
        var rightward = pieces.Select(p => p.Path.Points[0].X < p.Path.Points[^1].X).ToList();
        for (var i = 1; i < rightward.Count; i++) Assert.NotEqual(rightward[i - 1], rightward[i]);
        Assert.All(pieces, p => Assert.Equal(p.Path.Points[0].Y, p.Path.Points[^1].Y, 9));
        var vertical = RegionFill.Fill(region, RegionFillStyle.VerticalHatch, 5, 0.001);
        Assert.All(vertical, p => Assert.Equal(p.Path.Points[0].X, p.Path.Points[^1].X, 9));
    }

    [Fact]
    public void Fill_IslandBreaksHatchRowsAndInsideOffsetsGrowFromTheIsland()
    {
        var island = new Polyline { Closed = true };
        island.Points.Add(new PolyPoint(0, 0, 0, 1));
        island.Points.Add(new PolyPoint(10, 0, 0, 1));
        var region = Shapes2D.Offset(new[] { Rect(40) }, 0, 0.001).Concat(new[] { island }).ToList();

        var hatch = RegionFill.Fill(region, RegionFillStyle.HorizontalHatch, 5, 0.001);
        var plain = RegionFill.Fill(new[] { Rect(40) }, RegionFillStyle.HorizontalHatch, 5, 0.001);
        Assert.True(hatch.Count > plain.Count);                           // rows crossing the island are split

        var inside = RegionFill.Fill(region, RegionFillStyle.InsideOffsets, 2, 0.001);
        Assert.True(inside[0].AroundIsland);
        Assert.Equal(5.0, inside[0].Path.Extents().Max.X - 5, 6);        // island outline first (centre 5, radius 5)
        Assert.All(inside, p => Assert.True(p.AroundIsland));
    }

    [Fact]
    public void Fill_InsideOffsetsWithoutIslands_FallsBackWithWarning()
    {
        var warnings = new List<string>();
        var pieces = RegionFill.Fill(new[] { Rect(20) }, RegionFillStyle.InsideOffsets, 2, 0.001, warnings);
        Assert.Single(warnings);
        Assert.NotEmpty(pieces);
    }

    // ------------------------------------------------------------ generator

    [Fact]
    public void Scenario1_Pocket_FourLevels()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 1.5 });
        TestTools.Use(mop, 0.125);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.02);
        mop.Properties.SetValue(MopProp.TargetDepth, -0.064);
        var levels = Cuts(Run(d, mop)).Select(m => Math.Round(m.End.Z, 9)).Distinct().ToList();
        Assert.Equal(new[] { -0.02, -0.04, -0.06, -0.064 }, levels);
    }

    [Fact]
    public void OutsideOffsets_RingsFromInsideOutEndingAtTheToolRadiusInset()
    {
        var (d, mop) = Setup(Square(50));
        var t = Run(d, mop);
        Assert.Equal(22, Half(Cuts(t)), 3);                              // 25 - tool radius 3
        // Rings step by 0.4 x 6 = 2.4 per side: half widths 22, 19.6, ... down to 0.4.
        var halves = Cuts(t).Select(m => Math.Round(Math.Max(Math.Abs(m.End.X), Math.Abs(m.End.Y)), 3)).Distinct().OrderBy(h => h).ToList();
        Assert.Equal(0.4, halves[0], 3);
        Assert.Equal(10, halves.Count);
        // One plunge for the whole pocket: the rings are linked at depth.
        Assert.Equal(1, t.Moves.Count(m => m.Feed == FeedKind.Plunge));
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void Island_IsLeftStanding()
    {
        var (d, mop) = Setup(Square(50), new CircleEntity { Diameter = 10 });
        var t = Run(d, mop);
        Assert.All(Cuts(t), m => Assert.True(Math.Sqrt(m.End.X * m.End.X + m.End.Y * m.End.Y) >= 8 - 1e-3));
        Assert.Equal(22, Half(Cuts(t)), 3);
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void TooNarrow_WarnsAndMakesNoToolpath()
    {
        var (d, mop) = Setup(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 50, Height = 4 });
        var t = Run(d, mop);
        Assert.Empty(t.Moves);
        Assert.Single(t.Warnings);
    }

    [Fact]
    public void OpenShapesAreIgnoredWithWarning()
    {
        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, 0));
        line.Shape.Points.Add(new PolyPoint(10, 0));
        var (d, mop) = Setup(Square(50), line);
        var t = Run(d, mop);
        Assert.Contains(t.Warnings, w => w.Contains("open shapes"));
        Assert.NotEmpty(t.Moves);
    }

    [Fact]
    public void RoughingClearance_PositiveLeavesStock_NegativeOvercuts()
    {
        var (d, mop) = Setup(Square(50));
        mop.Properties.SetValue(MopProp.RoughingClearance, 1.0);
        Assert.Equal(21, Half(Cuts(Run(d, mop))), 3);
        mop.Properties.SetValue(MopProp.RoughingClearance, -1.0);
        Assert.Equal(23, Half(Cuts(Run(d, mop))), 3);
    }

    [Fact]
    public void FinishStepover_RoughLeavesStockThenWallIsCutLast()
    {
        var (d, mop) = Setup(Square(50));
        mop.Properties.SetValue(MopProp.FinishStepover, 0.2);
        var t = Run(d, mop);
        var cuts = Cuts(t);
        Assert.Equal(22, Half(cuts), 3);                                 // wall pass
        Assert.Equal(22, Half(cuts.TakeLast(8)), 3);                     // and it is the last thing cut
        Assert.Equal(21.8, Half(cuts.Take(cuts.Count - 8)), 3);          // rough stops 0.2 short of the wall
    }

    [Fact]
    public void FinishStepover_AtTargetDepthOnly_WallOnlyInTheLastLevel()
    {
        var (d, mop) = Setup(Square(50));
        mop.Properties.SetValue(MopProp.FinishStepover, 0.2);
        mop.Properties.SetValue(MopProp.FinishStepoverAtTargetDepth, true);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var cuts = Cuts(Run(d, mop));
        Assert.Equal(21.8, Half(cuts.Where(m => Math.Abs(m.End.Z + 0.5) < 1e-9)), 3);
        Assert.Equal(22, Half(cuts.Where(m => Math.Abs(m.End.Z + 1) < 1e-9)), 3);
    }

    [Fact]
    public void Hatch_EndsWithTheBoundaryPass()
    {
        var (d, mop) = Setup(Square(50));
        mop.Properties.SetValue(MopProp.RegionFillStyle, "HorizontalHatch");
        var t = Run(d, mop);
        var cuts = Cuts(t);
        Assert.Contains(cuts.Take(10), m => Math.Abs(m.End.Y - m.End.Y) < 1e-9);
        Assert.Equal(22, Half(cuts.TakeLast(6)), 3);
        Assert.Equal(1, t.Moves.Count(m => m.Feed == FeedKind.Plunge));
    }

    [Fact]
    public void MillingDirection_ClimbIsClockwiseAroundThePocketAndCounterClockwiseAroundIslands()
    {
        var (d, mop) = Setup(Square(8));                                  // one ring of 2 x 2
        double Area(Toolpath t)
        {
            var p = new[] { t.Moves.First(m => m.Feed == FeedKind.Plunge).End }.Concat(Cuts(t).Select(m => m.End)).ToList();
            double twice = 0;
            for (var i = 0; i < p.Count; i++) twice += p[i].X * p[(i + 1) % p.Count].Y - p[(i + 1) % p.Count].X * p[i].Y;
            return twice / 2;
        }
        Assert.True(Area(Run(d, mop)) < 0);
        mop.Properties.SetValue(MopProp.MillingDirection, "Conventional");
        Assert.True(Area(Run(d, mop)) > 0);
    }

    [Fact]
    public void SpiralEntry_RampsDownWithoutVerticalPlungeIntoStock()
    {
        var (d, mop) = Setup(new CircleEntity { Diameter = 30 });
        mop.Properties.SetValue(MopProp.LeadInType, "Spiral");
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var t = Run(d, mop);
        Assert.Contains(t.Moves, m => m.Feed == FeedKind.LeadIn);
        Assert.All(t.Moves.Where(m => m.Feed == FeedKind.Plunge), m => Assert.True(m.End.Z >= -0.5 - 1e-9));
        Assert.Equal(-1, t.Moves.Last(m => m.Feed == FeedKind.Cut).End.Z, 9);
    }

    [Fact]
    public void CutOrdering_TwoPocketsDepthFirstOrByLevel()
    {
        var left = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 20 };
        var right = new RectangleEntity { LowerLeft = new Point3(100, 0, 0), Width = 20, Height = 20 };
        var (d, mop) = Setup(left, right);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var depthFirst = Run(d, mop).Moves.Where(m => m.Feed == FeedKind.Plunge).Select(m => m.End.Z).ToList();
        Assert.Equal(new[] { -0.5, -1, -0.5, -1 }, depthFirst);
        mop.Properties.SetValue(MopProp.CutOrdering, "ByLevel");
        var byLevel = Run(d, mop).Moves.Where(m => m.Feed == FeedKind.Plunge).Select(m => m.End.Z).ToList();
        Assert.Equal(new[] { -0.5, -0.5, -1, -1 }, byLevel);
    }
}

public class DrillEngraveTests
{
    private static MopContext Ctx(Drawing d, Mop mop) =>
        new(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));

    private static (Drawing, Mop) Setup(MopType type, params Entity[] entities)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(type, entities.Select(e => d.AddEntity(e).Id).ToArray());
        return (d, mop);
    }

    private static PointListEntity Points(params (double X, double Y)[] p)
    {
        var e = new PointListEntity();
        e.Points.AddRange(p.Select(q => new Point3(q.X, q.Y, 0)));
        return e;
    }

    [Fact]
    public void CannedCycle_OneDrillMovePerHoleWithPeckAndRetract()
    {
        var (d, mop) = Setup(MopType.Drill, Points((10, 0), (0, 0)));
        mop.Properties.SetValue(MopProp.TargetDepth, -6.0);
        mop.Properties.SetValue(MopProp.PeckDistance, 2.0);
        mop.Properties.SetValue(MopProp.RetractHeight, 1.0);
        mop.StartPoint = new Point3(0, 0, 0);
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        var drills = t.Moves.Where(m => m.Type == MoveType.Drill).ToList();
        Assert.Equal(2, drills.Count);
        Assert.Equal(0, drills[0].End.X);                                   // nearest to the start point first
        Assert.Equal(new DrillCycle(-6, 1, 2, 0), drills[0].Cycle);
        Assert.Equal(5, drills[0].End.Z);                                   // tool ends at the clearance plane
        Assert.Empty(t.Warnings);
    }

    [Fact]
    public void SpiralMill_RadiusIsHalfTheClearanceBetweenHoleAndTool()
    {
        var (d, mop) = Setup(MopType.Drill, new CircleEntity { Center = new Point3(20, 5, 0), Diameter = 10 });
        mop.Properties.SetValue(MopProp.DrillingMethod, "SpiralMill_CW");
        TestTools.Use(mop, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -3.0);
        mop.Properties.SetValue(MopProp.DepthIncrement, 1.0);
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        var arcs = t.Moves.Where(m => m.IsArc).ToList();
        Assert.All(arcs, m => Assert.Equal(MoveType.ArcCw, m.Type));
        Assert.All(arcs, m => Assert.Equal(2, Math.Sqrt(Math.Pow(m.End.X - 20, 2) + Math.Pow(m.End.Y - 5, 2)), 6));
        Assert.Equal(8, arcs.Count);                                        // 3 helical loops + the flat base, 2 arcs each
        Assert.Equal(-3, arcs[^1].End.Z, 9);
        Assert.Equal(5, t.Moves[^1].End.Z);                                 // retracted
    }

    [Fact]
    public void SpiralMill_NoFlatBaseAndLeadOutTowardTheCentre()
    {
        var (d, mop) = Setup(MopType.Drill, new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 10 });
        mop.Properties.SetValue(MopProp.DrillingMethod, "SpiralMill_CCW");
        TestTools.Use(mop, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -2.0);
        mop.Properties.SetValue(MopProp.SpiralFlatBase, false);
        mop.Properties.SetValue(MopProp.DrillLeadOut, true);
        mop.Properties.SetValue(MopProp.DrillLeadOutLength, 1.5);
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Equal(2, t.Moves.Count(m => m.IsArc));                       // one loop only
        Assert.All(t.Moves.Where(m => m.IsArc), m => Assert.Equal(MoveType.ArcCcw, m.Type));
        var lead = t.Moves.Last(m => m.Type == MoveType.Line);
        Assert.Equal(0.5, lead.End.X, 9);
    }

    [Fact]
    public void SpiralMill_ToolLargerThanHole_WarnsAndSkips()
    {
        var (d, mop) = Setup(MopType.Drill, new CircleEntity { Diameter = 4 });
        mop.Properties.SetValue(MopProp.DrillingMethod, "SpiralMill_CW");
        TestTools.Use(mop, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -2.0);
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Empty(t.Moves);
        Assert.Single(t.Warnings);
    }

    [Fact]
    public void CustomScript_ExpandsMacrosPerHole()
    {
        var (d, mop) = Setup(MopType.Drill, Points((1.5, 2.5), (3, 4)));
        mop.Properties.SetValue(MopProp.DrillingMethod, "CustomScript");
        mop.Properties.SetValue(MopProp.CustomScript, "G81 X$x Y$y Z$z R$c F$f|M0");
        mop.Properties.SetValue(MopProp.TargetDepth, -2.0);
        mop.Properties.SetValue(MopProp.PlungeFeedrate, 120.0);
        mop.Properties.SetValue(MopProp.OptimisationMode, "None");
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        var scripts = t.Moves.Where(m => m.Type == MoveType.Script).Select(m => m.Script).ToList();
        Assert.Equal(new[] { "G81 X1.5 Y2.5 Z-2 R5 F120\nM0", "G81 X3 Y4 Z-2 R5 F120\nM0" }, scripts);
    }

    [Fact]
    public void Drill_NothingToDrill_Warns()
    {
        var (d, mop) = Setup(MopType.Drill, new LineEntity());
        var t = DrillGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Empty(t.Moves);
        Assert.NotEmpty(t.Warnings);
    }

    [Fact]
    public void Engrave_FlatLineIsCutAtTargetDepth()
    {
        var line = new LineEntity();
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(10, 0, 0));
        var (d, mop) = Setup(MopType.Engrave, line);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        var t = EngraveGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        var cut = t.Moves.Single(m => m.Feed == FeedKind.Cut);
        Assert.Equal(new Point3(10, 0, -1), cut.End);
    }

    [Fact]
    public void Engrave_DepthIncrementMakesSeveralPasses()
    {
        var line = new LineEntity();
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(10, 0, 0));
        var (d, mop) = Setup(MopType.Engrave, line);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        var t = EngraveGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Equal(new[] { -0.5, -1.0 }, t.Moves.Where(m => m.Feed == FeedKind.Cut).Select(m => m.End.Z).ToArray());
    }

    [Fact]
    public void Engrave_3DLineFollowsItsOwnZ()
    {
        var line = new LineEntity();
        line.Points.Add(new Point3(0, 0, -0.5));
        line.Points.Add(new Point3(10, 0, -2));
        var (d, mop) = Setup(MopType.Engrave, line);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        var t = EngraveGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Equal(-0.5, t.Moves.First(m => m.Feed == FeedKind.Plunge).End.Z);
        Assert.Equal(-2, t.Moves.Last(m => m.Feed == FeedKind.Cut).End.Z);
    }

    [Fact]
    public void Engrave_ClosedShapeKeepsItsStartAndArcs()
    {
        var circle = new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 10 };
        var (d, mop) = Setup(MopType.Engrave, circle);
        mop.Properties.SetValue(MopProp.TargetDepth, -0.5);
        var t = EngraveGenerator.Generate(d, Ctx(d, mop), TestTools.Of(mop));
        Assert.Equal(new Point3(5, 0, -0.5), t.Moves.First(m => m.Feed == FeedKind.Plunge).End);
        Assert.Equal(2, t.Moves.Count(m => m.IsArc));
    }
}
