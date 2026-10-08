// WHAT: Tests of the 2D shape operations (T4) derived from the acceptance criteria of
// cad-editing.md (offset, open offset, booleans, join, explode, convert, arc fit, reverse).
// HOW: Results are checked by area, extents and segment kinds; Clipper work is within 1e-6.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class Shapes2DTests
{
    private const double Tol = 0.01;

    private static Polyline Square(double x, double y, double size, bool ccw = true)
    {
        var pl = new Polyline { Closed = true };
        pl.Points.Add(new PolyPoint(x, y));
        pl.Points.Add(new PolyPoint(x + (ccw ? size : 0), y + (ccw ? 0 : size)));
        pl.Points.Add(new PolyPoint(x + size, y + size));
        pl.Points.Add(new PolyPoint(x + (ccw ? 0 : size), y + (ccw ? size : 0)));
        return pl;
    }

    private static Polyline CircleShape(double cx, double cy, double r) =>
        EntityConvert.ToPolylines(new CircleEntity { Center = new Point3(cx, cy, 0), Diameter = 2 * r })[0];

    private static Polyline Open(params (double x, double y)[] pts)
    {
        var pl = new Polyline();
        foreach (var (x, y) in pts) pl.Points.Add(new PolyPoint(x, y));
        return pl;
    }

    [Fact]
    public void Offset_SquarePlusAndMinusOne()
    {
        var outward = Assert.Single(Shapes2D.Offset(new[] { Square(0, 0, 10) }, 1, Tol));
        var box = outward.Extents();
        Assert.Equal(12, box.Width, 1e-6);
        Assert.Equal(12, box.Height, 1e-6);
        Assert.Equal(100 + 40 + Math.PI, Shapes2D.SignedArea(outward), 0.01); // rounded corners
        Assert.Contains(outward.Points, p => p.Bulge != 0); // corners refit to arcs

        var mitre = Assert.Single(Shapes2D.Offset(new[] { Square(0, 0, 10) }, 1, Tol, JoinKind.Mitre));
        Assert.Equal(144, Shapes2D.SignedArea(mitre), 1e-6);

        var inward = Assert.Single(Shapes2D.Offset(new[] { Square(0, 0, 10) }, -1, Tol));
        Assert.Equal(8, inward.Extents().Width, 1e-6);
        Assert.Equal(64, Shapes2D.SignedArea(inward), 1e-6);
    }

    [Fact]
    public void Offset_DoesNotDependOnDrawingDirection()
    {
        var cw = Assert.Single(Shapes2D.Offset(new[] { Square(0, 0, 10, ccw: false) }, 1, Tol, JoinKind.Mitre));
        Assert.Equal(144, Math.Abs(Shapes2D.SignedArea(cw)), 1e-6);
    }

    [Fact]
    public void Offset_ShapeWithHole_ShrinksTheHoleWhenGrowing()
    {
        var result = Shapes2D.Offset(new[] { Square(0, 0, 20), Square(5, 5, 10) }, 1, Tol, JoinKind.Mitre);
        Assert.Equal(2, result.Count);
        Assert.Equal(22 * 22 - 8 * 8, result.Sum(Shapes2D.SignedArea), 1e-6);
    }

    [Fact]
    public void OpenOffset_LineGivesStadium()
    {
        var shape = Assert.Single(Shapes2D.OpenOffset(Open((0, 0), (20, 0)), 2, Tol));
        var box = shape.Extents();
        Assert.True(shape.Closed);
        Assert.Equal(24, box.Width, 1e-6); // L + 2d
        Assert.Equal(4, box.Height, 1e-6); // 2d
        Assert.Equal(20 * 4 + Math.PI * 4, Shapes2D.SignedArea(shape), 0.01);
    }

    [Fact]
    public void Booleans_UnionAndIntersectionOfOverlappingCircles()
    {
        var a = CircleShape(0, 0, 10);
        var b = CircleShape(10, 0, 10);
        var union = Assert.Single(Shapes2D.Union(new[] { a, b }, Tol));
        Assert.True(union.Closed);
        Assert.Equal(30, union.Extents().Width, 0.01);

        var lens = Assert.Single(Shapes2D.Intersection(new[] { a }, new[] { b }, Tol));
        var d = 10.0;
        var r = 10.0;
        var expected = 2 * r * r * Math.Acos(d / (2 * r)) - d / 2 * Math.Sqrt(4 * r * r - d * d);
        Assert.Equal(expected, Shapes2D.SignedArea(lens), 0.1);
        Assert.Equal(10, lens.Extents().Width, 0.01);
    }

    [Fact]
    public void Booleans_UnionIgnoresDrawingDirection_DifferenceAndXor()
    {
        var union = Assert.Single(Shapes2D.Union(new[] { Square(0, 0, 10), Square(5, 5, 10, ccw: false) }, Tol));
        Assert.Equal(175, Shapes2D.SignedArea(union), 1e-6);
        var diff = Assert.Single(Shapes2D.Difference(new[] { Square(0, 0, 10) }, new[] { Square(5, 0, 10) }, Tol));
        Assert.Equal(50, Shapes2D.SignedArea(diff), 1e-6);
        var xor = Shapes2D.Xor(new[] { Square(0, 0, 10) }, new[] { Square(5, 0, 10) }, Tol);
        Assert.Equal(100, xor.Sum(p => Math.Abs(Shapes2D.SignedArea(p))), 1e-6);
    }

    [Fact]
    public void Nest_OuterHoleIslandGroups()
    {
        var shapes = new[] { Square(0, 0, 100), Square(10, 10, 80), Square(20, 20, 20), Square(200, 0, 10) };
        var groups = Shapes2D.Nest(shapes, Tol);
        Assert.Equal(3, groups.Count); // outer + hole, island (own group), separate square
        Assert.Same(shapes[0], groups[0].Outer);
        Assert.Same(shapes[1], Assert.Single(groups[0].Holes));
        Assert.Same(shapes[2], groups[1].Outer);
        Assert.Empty(groups[2].Holes);
    }

    [Fact]
    public void Join_FourLinesBecomeOneClosedPolyline_FarEndsStaySeparate()
    {
        var pieces = new[]
        {
            Open((0, 0), (10, 0)), Open((10, 0.005), (10, 10)), Open((0, 10), (10, 10)), Open((0, 0), (0, 10)),
        };
        var joined = Assert.Single(Shapes2D.Join(pieces, 0.01));
        Assert.True(joined.Closed);
        Assert.Equal(4, joined.Points.Count);
        var open = Assert.Single(Shapes2D.Join(pieces, 0.001)); // gap of 0.005 stays: one open chain
        Assert.False(open.Closed);
        Assert.Equal(5, open.Points.Count);
        Assert.Equal(2, Shapes2D.Join(new[] { Open((0, 0), (1, 0)), Open((5, 5), (6, 5)) }, 0.01).Count);
    }

    [Fact]
    public void Join_KeepsArcBulgesWhenReversingPieces()
    {
        var arc = EntityConvert.ToPolylines(new ArcEntity { Center = Point3.Origin, Radius = 5, Start = 0, Sweep = 90 })[0];
        var line = Open((0, 5), (-10, 5)); // starts at the arc end (0,5)
        var back = Open((-10, 5), (-10, -5)); // chain continues from the line end
        var joined = Assert.Single(Shapes2D.Join(new[] { back, arc, line }, 0.01));
        Assert.False(joined.Closed);
        Assert.Equal(4, joined.Points.Count);
        Assert.Equal(Math.PI / 2 * 5 + 10 + 10, joined.Length, 1e-9);
    }

    [Fact]
    public void ReverseCleanSetStart()
    {
        var pl = new Polyline();
        pl.Points.Add(new PolyPoint(0, 0, 0, 0.5));
        pl.Points.Add(new PolyPoint(10, 0));
        pl.Points.Add(new PolyPoint(10, 10));
        var rev = Shapes2D.Reverse(pl);
        Assert.Equal(new Point3(10, 10, 0), rev.Points[0].Position);
        Assert.Equal(0, rev.Points[0].Bulge);
        Assert.Equal(-0.5, rev.Points[1].Bulge);
        Assert.Equal(pl.Length, rev.Length, 1e-9);

        var square = Square(0, 0, 10);
        var rs = Shapes2D.Reverse(square);
        Assert.Equal(-Shapes2D.SignedArea(square), Shapes2D.SignedArea(rs), 1e-9);
        var start = Shapes2D.SetStart(square, 2);
        Assert.Equal(new Point3(10, 10, 0), start.Points[0].Position);

        var dup = Open((0, 0), (0, 0.001), (5, 0));
        Assert.Equal(2, Shapes2D.Clean(dup, 0.01).Points.Count);
    }

    [Fact]
    public void ArcFit_SampledCircleBecomesFewArcs_SquareStaysSquare()
    {
        var sampled = new Polyline { Closed = true };
        for (var i = 0; i < 72; i++)
        {
            var a = i * 5 * Math.PI / 180;
            sampled.Points.Add(new PolyPoint(10 * Math.Cos(a), 10 * Math.Sin(a)));
        }
        var fitted = Shapes2D.ArcFit(sampled, 0.01);
        Assert.InRange(fitted.Points.Count, 2, 6);
        Assert.All(fitted.Segments, s => Assert.True(s.IsArc));
        Assert.Equal(Math.PI * 100, Shapes2D.SignedArea(fitted), 0.5);
        foreach (var s in fitted.Segments)
            Assert.Equal(10, s.ToArc().Radius, 0.01);

        var square = Shapes2D.ArcFit(Square(0, 0, 10), 0.01);
        Assert.Equal(4, square.Points.Count);
        Assert.All(square.Points, p => Assert.Equal(0, p.Bulge));
    }

    [Fact]
    public void Convert_CircleIsClosedPolylineOfArcs()
    {
        var shape = CircleShape(1, 2, 5);
        Assert.True(shape.Closed);
        Assert.All(shape.Segments, s => Assert.True(s.IsArc));
        Assert.Equal(Math.PI * 25, Shapes2D.SignedArea(shape), 1e-9);
        var box = shape.Extents();
        Assert.Equal(-4, box.Min.X, 1e-9);
        Assert.Equal(7, box.Max.Y, 1e-9);
    }

    [Fact]
    public void Convert_ArcAndTransform()
    {
        var arc = new ArcEntity { Center = Point3.Origin, Radius = 10, Start = 0, Sweep = 90 };
        var pl = EntityConvert.ToPolylines(arc)[0];
        Assert.Equal(Math.Tan(Math.PI / 8), pl.Points[0].Bulge, 1e-12);

        arc.Transform = Matrix4.Translation(5, 0, 0) * Matrix4.RotationZ(90);
        var moved = EntityConvert.ToPolylines(arc)[0];
        Assert.Equal(5, moved.Points[0].X, 1e-9); // start (10,0) rotated to (0,10) then moved
        Assert.Equal(10, moved.Points[0].Y, 1e-9);
        Assert.Equal(pl.Points[0].Bulge, moved.Points[0].Bulge, 1e-12);

        arc.Transform = Matrix4.Scale(-1, 1, 1);
        Assert.Equal(-pl.Points[0].Bulge, EntityConvert.ToPolylines(arc)[0].Points[0].Bulge, 1e-12);

        arc.Transform = Matrix4.Scale(2, 1, 1);
        var squashed = EntityConvert.ToPolylines(arc)[0];
        Assert.All(squashed.Points, p => Assert.Equal(0, p.Bulge));
        Assert.Equal(20, squashed.Extents().Max.X, 1e-9);
    }

    [Fact]
    public void Explode_RectanglePolylineGivesFourLines_PointListsAndRegions()
    {
        var pe = new PolylineEntity();
        pe.Shape.Closed = true;
        pe.Shape.Points.AddRange(Square(0, 0, 10).Points);
        var parts = EntityConvert.Explode(pe);
        Assert.Equal(4, parts.Count);
        Assert.All(parts, p => Assert.IsType<LineEntity>(p));
        Assert.Equal(new Point3(10, 0, 0), ((LineEntity)parts[0]).Points[1]);

        var round = new PolylineEntity();
        round.Shape.Closed = true;
        round.Shape.Points.AddRange(CircleShape(0, 0, 5).Points);
        var arcs = EntityConvert.Explode(round);
        Assert.All(arcs, p => Assert.IsType<ArcEntity>(p));
        Assert.Equal(5, ((ArcEntity)arcs[0]).Radius, 1e-9);

        var points = new PointListEntity();
        points.Points.Add(new Point3(1, 1, 0));
        points.Points.Add(new Point3(2, 2, 0));
        Assert.Equal(2, EntityConvert.Explode(points).Count);

        var region = new RegionEntity { Outer = Square(0, 0, 10) };
        region.Holes.Add(Square(2, 2, 3));
        Assert.Equal(2, EntityConvert.Explode(region).Count);
    }

    [Fact]
    public void ToRegions_OuterWithInnerShapeBecomesRegionWithHole()
    {
        var outer = new RectangleEntity { Width = 50, Height = 50 };
        var hole = new CircleEntity { Center = new Point3(25, 25, 0), Diameter = 10 };
        var regions = EntityConvert.ToRegions(new Entity[] { hole, outer });
        var region = Assert.Single(regions);
        Assert.Single(region.Holes);
        Assert.Equal(2500, Shapes2D.SignedArea(region.Outer), 1e-9);
    }
}
