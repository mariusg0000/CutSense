// WHAT: Acceptance tests of the edit commands (cad-editing.md): transforms, copies, shape operations,
// polyline edits and measuring, run against a Workspace including undo.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class EditCommandTests
{
    private static Workspace NewWs()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        return ws;
    }

    private static LineEntity Line(Workspace ws, double x1, double y1, double x2, double y2)
    {
        var l = new LineEntity();
        l.Points.Add(new Point3(x1, y1, 0));
        l.Points.Add(new Point3(x2, y2, 0));
        ws.AddEntity(l);
        return l;
    }

    private static PolylineEntity Poly(Workspace ws, bool closed, params (double X, double Y)[] pts)
    {
        var p = new PolylineEntity();
        p.Shape.Closed = closed;
        foreach (var (x, y) in pts) p.Shape.Points.Add(new PolyPoint(x, y));
        ws.AddEntity(p);
        return p;
    }

    private static CircleEntity Circle(Workspace ws, double x, double y, double d)
    {
        var c = new CircleEntity { Center = new Point3(x, y, 0), Diameter = d };
        ws.AddEntity(c);
        return c;
    }

    private static IEnumerable<Entity> All(Workspace ws) => ws.Drawing.AllEntities;

    [Fact]
    public void Move_KeepsIdAndUndoRestores()
    {
        var ws = NewWs();
        var c = Circle(ws, 0, 0, 10);
        EditCommands.Move(ws, new[] { (Entity)c }, 5, 3);
        var moved = (CircleEntity)ws.Drawing.FindEntity(c.Id)!;
        Assert.Equal(5, moved.Center.X);
        Assert.Equal(3, moved.Center.Y);
        ws.UndoLast();
        Assert.Same(c, ws.Drawing.FindEntity(c.Id));
        Assert.Equal(0, c.Center.X);
    }

    [Fact]
    public void MoveWithoutAutoApply_LeavesMatrix()
    {
        var ws = NewWs();
        ws.AutoApplyTransformations = false;
        var c = Circle(ws, 0, 0, 10);
        EditCommands.Move(ws, new[] { (Entity)c }, 5, 0);
        var e = ws.Drawing.FindEntity(c.Id)!;
        Assert.False(e.Transform.IsIdentity);
        EditCommands.ApplyTransformations(ws, new[] { e });
        var baked = (CircleEntity)ws.Drawing.FindEntity(c.Id)!;
        Assert.Equal(5, baked.Center.X);
        Assert.True(baked.Transform.IsIdentity);
    }

    [Fact]
    public void MoveByTwoPoints_PutsPointTwoOnTheTargetLine()
    {
        var ws = NewWs();
        var l = Line(ws, 0, 0, 10, 0);
        EditCommands.MoveByPoints(ws, new[] { (Entity)l }, new[] { new Point3(0, 0, 0), new Point3(10, 0, 0) },
            new[] { new Point3(5, 5, 0), new Point3(5, 20, 0) });
        var r = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(5, r.Points[0].X, 6);
        Assert.Equal(5, r.Points[0].Y, 6);
        Assert.Equal(5, r.Points[1].X, 6);
        Assert.Equal(15, r.Points[1].Y, 6);
    }

    [Fact]
    public void Rotate90AboutStart_GivesLineAlongY()
    {
        var ws = NewWs();
        var l = Line(ws, 0, 0, 10, 0);
        EditCommands.Rotate(ws, new[] { (Entity)l }, new Point3(0, 0, 0), 90);
        var r = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(0, r.Points[1].X, 9);
        Assert.Equal(10, r.Points[1].Y, 9);
    }

    [Fact]
    public void Resize_ScalesSelectedAxesOnly()
    {
        var ws = NewWs();
        var l = Line(ws, 0, 0, 100, 0);
        l.Points[1] = new Point3(100, 0, 4);
        EditCommands.Resize(ws, new[] { (Entity)l }, 0.254, 1, 1);
        var r = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(25.4, r.Points[1].X, 9);
        Assert.Equal(4, r.Points[1].Z, 9);
    }

    [Fact]
    public void Align_MinXAndMinY_PutsLowerLeftOnTarget()
    {
        var ws = NewWs();
        var p = Poly(ws, true, (3, 4), (8, 4), (8, 9), (3, 9));
        EditCommands.Align(ws, new[] { (Entity)p }, (AlignPoint.Min, 10), (AlignPoint.Min, 10), (AlignPoint.None, 0));
        var box = ws.Drawing.FindEntity(p.Id)!.Extents();
        Assert.Equal(10, box.Min.X, 9);
        Assert.Equal(10, box.Min.Y, 9);
    }

    [Fact]
    public void Mirror_AboutYAxis_MapsPoint()
    {
        var ws = NewWs();
        var l = Line(ws, 5, 3, 6, 3);
        EditCommands.Mirror(ws, new[] { (Entity)l }, new Point3(0, 0, 0), new Point3(0, 10, 0));
        var copy = (LineEntity)All(ws).Last();
        Assert.Equal(-5, copy.Points[0].X, 9);
        Assert.Equal(3, copy.Points[0].Y, 9);
        Assert.Equal(2, All(ws).Count());
    }

    [Fact]
    public void ArrayCopy_PlacesCopiesAtMultiplesOfOffset()
    {
        var ws = NewWs();
        var c = Circle(ws, 0, 0, 4);
        EditCommands.ArrayCopy(ws, new[] { (Entity)c }, 3, new Point3(10, 0, 0));
        Assert.Equal(new[] { 0.0, 10, 20, 30 }, All(ws).Cast<CircleEntity>().Select(x => x.Center.X).ToArray());
    }

    [Fact]
    public void ArrayCopy_WithScale_ShrinksEachCopy()
    {
        var ws = NewWs();
        var c = Circle(ws, 0, 0, 10);
        EditCommands.ArrayCopy(ws, new[] { (Entity)c }, 2, new Point3(0, 1, 0), 0.9);
        var d = All(ws).Cast<CircleEntity>().Select(x => Math.Round(x.Diameter, 6)).ToArray();
        Assert.Equal(new[] { 10.0, 9, 8 }, d);
    }

    [Fact]
    public void PolarArray_ElevenCopies_PlacesTwelfthAt330Degrees()
    {
        var ws = NewWs();
        var c = Circle(ws, 10, 0, 1);
        EditCommands.PolarArray(ws, new[] { (Entity)c }, new Point3(0, 0, 0), 11, new Point3(0, 0, 30));
        var last = (CircleEntity)All(ws).Last();
        Assert.Equal(12, All(ws).Count());
        Assert.Equal(10 * Math.Cos(330 * Math.PI / 180), last.Center.X, 6);
        Assert.Equal(10 * Math.Sin(330 * Math.PI / 180), last.Center.Y, 6);
    }

    [Fact]
    public void Center_ByExtents_And_ByPoints()
    {
        var ws = NewWs();
        var p = Poly(ws, false, (0, 0), (10, 0), (10, 2), (12, 2));
        EditCommands.Center(ws, new[] { (Entity)p }, ofPoints: false);
        var box = ws.Drawing.FindEntity(p.Id)!.Extents();
        Assert.Equal(-box.Max.X, box.Min.X, 9);
        Assert.Equal(-box.Max.Y, box.Min.Y, 9);
        EditCommands.Center(ws, new[] { ws.Drawing.FindEntity(p.Id)! }, ofPoints: true);
        var pts = ((PolylineEntity)ws.Drawing.FindEntity(p.Id)!).Shape.Points;
        Assert.Equal(0, pts.Average(q => q.X), 9);
        Assert.Equal(0, pts.Average(q => q.Y), 9);
    }

    [Fact]
    public void Explode_SquareGivesFourLines()
    {
        var ws = NewWs();
        var p = Poly(ws, true, (0, 0), (10, 0), (10, 10), (0, 10));
        EditCommands.Explode(ws, new[] { (Entity)p });
        Assert.Equal(4, All(ws).OfType<LineEntity>().Count());
        Assert.Equal(4, All(ws).Count());
        ws.UndoLast();
        Assert.Same(p, All(ws).Single());
    }

    [Fact]
    public void Join_FourLinesWithinToleranceMakeOneClosedPolyline()
    {
        var ws = NewWs();
        var lines = new Entity[]
        {
            Line(ws, 0, 0, 10, 0), Line(ws, 10.01, 0, 10, 10), Line(ws, 10, 10.01, 0, 10), Line(ws, 0, 10, 0, 0.005),
        };
        EditCommands.Join(ws, lines, 0.05);
        var only = (PolylineEntity)All(ws).Single();
        Assert.True(only.Shape.Closed);
    }

    [Fact]
    public void Join_BeyondToleranceStaysSeparate()
    {
        var ws = NewWs();
        var lines = new Entity[] { Line(ws, 0, 0, 10, 0), Line(ws, 10.5, 0, 10, 10) };
        EditCommands.Join(ws, lines, 0.05);
        Assert.Equal(2, All(ws).Count());
    }

    [Fact]
    public void Offset_SquareOutAndIn()
    {
        var ws = NewWs();
        var p = Poly(ws, true, (0, 0), (10, 0), (10, 10), (0, 10));
        EditCommands.Offset(ws, new[] { (Entity)p }, -1);
        var inner = ws.Drawing.AllEntities.Last().Extents();
        Assert.Equal(8, inner.Width, 4);
        EditCommands.Offset(ws, new[] { (Entity)p }, 1);
        var outer = ws.Drawing.AllEntities.Last().Extents();
        Assert.Equal(12, outer.Width, 4);
    }

    [Fact]
    public void OpenOffset_LineMakesStadium()
    {
        var ws = NewWs();
        var l = Line(ws, 0, 0, 20, 0);
        EditCommands.OpenOffset(ws, new[] { (Entity)l }, 2);
        var box = ws.Drawing.AllEntities.Last().Extents();
        Assert.Equal(24, box.Width, 2);
        Assert.Equal(4, box.Height, 2);
    }

    [Fact]
    public void Union_And_Intersection_OfOverlappingCircles()
    {
        var ws = NewWs();
        var a = Circle(ws, 0, 0, 10);
        var b = Circle(ws, 6, 0, 10);
        EditCommands.Intersect(ws, new Entity[] { a, b });
        var lens = (PolylineEntity)All(ws).Single();
        Assert.True(lens.Shape.Closed);
        Assert.Equal(4, lens.Extents().Width, 1);
        ws.UndoLast();
        EditCommands.Union(ws, new Entity[] { a, b });
        var union = (PolylineEntity)All(ws).Single();
        Assert.Equal(16, union.Extents().Width, 1);
    }

    [Fact]
    public void Subtract_RemovesSecondFromFirst()
    {
        var ws = NewWs();
        var a = Poly(ws, true, (0, 0), (10, 0), (10, 10), (0, 10));
        var b = Poly(ws, true, (5, -1), (11, -1), (11, 11), (5, 11));
        EditCommands.Subtract(ws, new Entity[] { a, b });
        Assert.Equal(5, All(ws).Single().Extents().Width, 4);
    }

    [Fact]
    public void Fillet_RightAngleGivesTangentArc()
    {
        var ws = NewWs();
        var p = Poly(ws, false, (0, 10), (0, 0), (10, 0));
        Assert.True(EditCommands.Fillet(ws, new[] { (Entity)p }, 2));
        var shape = ((PolylineEntity)ws.Drawing.FindEntity(p.Id)!).Shape;
        Assert.Equal(4, shape.Points.Count);
        var arc = shape.GetSegment(1).ToArc();
        Assert.Equal(2, arc.Radius, 9);
        Assert.Equal(2, arc.Center.X, 9);
        Assert.Equal(2, arc.Center.Y, 9);
    }

    [Fact]
    public void BreakAtIntersections_CrossingLinesGiveFourPieces_AndOnePoint()
    {
        var ws = NewWs();
        var a = Line(ws, -5, 0, 5, 0);
        var b = Line(ws, 0, -5, 0, 5);
        EditCommands.IntersectionPoints(ws, new Entity[] { a, b });
        var points = All(ws).OfType<PointListEntity>().Single();
        Assert.Single(points.Points);
        ws.UndoLast();
        EditCommands.BreakAtIntersections(ws, new Entity[] { a, b });
        Assert.Equal(4, All(ws).Count());
        Assert.All(All(ws).Cast<PolylineEntity>(), p => Assert.Equal(5, p.Shape.Length, 6));
    }

    [Fact]
    public void BreakAtIntersections_LineThroughCircle()
    {
        var ws = NewWs();
        var c = Circle(ws, 0, 0, 10);
        var l = Line(ws, -10, 0, 10, 0);
        EditCommands.BreakAtIntersections(ws, new Entity[] { c, l });
        // circle -> 2 arcs, line -> 3 pieces
        Assert.Equal(5, All(ws).Count());
    }

    [Fact]
    public void Trim_DeletesPartsInsideCutter()
    {
        var ws = NewWs();
        var box = Poly(ws, true, (0, 0), (10, 0), (10, 10), (0, 10));
        var line = Line(ws, -5, 5, 15, 5);
        EditCommands.Trim(ws, new Entity[] { line }, new Entity[] { box }, deleteInside: true);
        var pieces = All(ws).OfType<PolylineEntity>().Where(p => p != box).ToList();
        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, p => Assert.Equal(5, p.Shape.Length, 6));
    }

    [Fact]
    public void ToPolylines_Circle_And_ToRegion()
    {
        var ws = NewWs();
        var outer = Circle(ws, 0, 0, 20);
        var hole = Circle(ws, 0, 0, 10);
        EditCommands.ToRegion(ws, new Entity[] { outer, hole });
        var region = (RegionEntity)All(ws).Single();
        Assert.Single(region.Holes);
        ws.UndoLast();
        EditCommands.ToPolylines(ws, new Entity[] { outer });
        Assert.True(((PolylineEntity)All(ws).Last()).Shape.Closed);
    }

    [Fact]
    public void Reverse_Clean_SetStart_ArcFit()
    {
        var ws = NewWs();
        var p = Poly(ws, true, (0, 0), (10, 0), (10, 0), (10, 10), (0, 10));
        EditCommands.Clean(ws, new[] { (Entity)p });
        Assert.Equal(4, ((PolylineEntity)ws.Drawing.FindEntity(p.Id)!).Shape.Points.Count);
        EditCommands.SetStartPoint(ws, new[] { ws.Drawing.FindEntity(p.Id)! }, new Point3(10, 10, 0));
        Assert.Equal(10, ((PolylineEntity)ws.Drawing.FindEntity(p.Id)!).Shape.Points[0].X);
        EditCommands.Reverse(ws, new[] { ws.Drawing.FindEntity(p.Id)! });
        Assert.True(Shapes2D.SignedArea(((PolylineEntity)ws.Drawing.FindEntity(p.Id)!).Shape) < 0);

        var circle = new PolylineEntity();
        circle.Shape.Closed = true;
        for (var i = 0; i < 72; i++) circle.Shape.Points.Add(new PolyPoint(10 * Math.Cos(i * Math.PI / 36), 10 * Math.Sin(i * Math.PI / 36)));
        ws.AddEntity(circle);
        EditCommands.ArcFit(ws, new[] { (Entity)circle }, 0.01);
        Assert.True(((PolylineEntity)ws.Drawing.FindEntity(circle.Id)!).Shape.Points.Count < 10);
    }

    [Fact]
    public void BreakAtPoints_SplitsPolylineAtListedPoint()
    {
        var ws = NewWs();
        var p = Poly(ws, false, (0, 0), (10, 0));
        var points = new PointListEntity();
        points.Points.Add(new Point3(4, 0, 0));
        ws.AddEntity(points);
        EditCommands.BreakAtPoints(ws, new Entity[] { p, points });
        Assert.Equal(2, All(ws).OfType<PolylineEntity>().Count());
    }

    [Fact]
    public void RemoveOverlaps_FoldsBacktrack()
    {
        var shape = new Polyline();
        foreach (var (x, y) in new[] { (0.0, 0.0), (10, 0), (4, 0), (4, 5) }) shape.Points.Add(new PolyPoint(x, y));
        var result = EditCommands.RemoveBacktracks(shape, 0.001);
        Assert.Equal(new[] { (0.0, 0.0), (4, 0), (4, 5) }, result.Points.Select(p => (p.X, p.Y)).ToArray());
    }

    [Fact]
    public void Measure_And_Clipboard()
    {
        var ws = NewWs();
        ws.DiagnosticLevel = 2;
        Assert.Contains("Distance 5", EditCommands.Measure(ws, new Point3(0, 0, 0), new Point3(3, 4, 0)));
        var c = Circle(ws, 1, 2, 4);
        var text = EditCommands.CopyText(new Entity[] { c });
        Assert.True(EditCommands.Paste(ws, text));
        Assert.Equal(2, All(ws).Count());
        Assert.NotEqual(c.Id, All(ws).Last().Id);
        Assert.False(EditCommands.Paste(ws, "not a drawing"));
    }
}
