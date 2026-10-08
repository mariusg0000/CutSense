// WHAT: Tests of the geometry primitives, derived from the acceptance criteria and conventions of
// product-overview.md, cad-entities.md (Polyline, Arc, Circle) and utilities-tools.md (extremas).
using CutSense.Core.Geometry;

namespace CutSense.Tests;

public class GeometryTests
{
    private const double Eps = 1e-9;

    private static void AssertPoint(double x, double y, double z, Point3 p)
    {
        Assert.Equal(x, p.X, 9);
        Assert.Equal(y, p.Y, 9);
        Assert.Equal(z, p.Z, 9);
    }

    [Fact]
    public void Arc_Start0_Sweep90_Radius10_RunsFrom10_0_To0_10()
    {
        var arc = new Arc(Point3.Origin, 10, 0, 90);
        AssertPoint(10, 0, 0, arc.StartPoint);
        AssertPoint(0, 10, 0, arc.EndPoint);
    }

    [Fact]
    public void Arc_NegativeSweep_RunsClockwise()
    {
        var arc = new Arc(Point3.Origin, 10, 0, -90);
        AssertPoint(0, -10, 0, arc.EndPoint);
    }

    [Fact]
    public void Bulge_IsTanOfQuarterSweep()
    {
        Assert.Equal(1.0, new Arc(Point3.Origin, 1, 0, 180).Bulge, 9);
        Assert.Equal(Math.Tan(Math.PI / 8), new Arc(Point3.Origin, 1, 0, 90).Bulge, 9);
        Assert.Equal(-1.0, new Arc(Point3.Origin, 1, 0, -180).Bulge, 9);
    }

    [Fact]
    public void Bulge1_IsHalfCircle_CounterClockwiseBelowTheChord()
    {
        var arc = Arc.FromBulge(new Point3(0, 0, 0), new Point3(10, 0, 0), 1);
        AssertPoint(5, 0, 0, arc.Center);
        Assert.Equal(5.0, arc.Radius, 9);
        Assert.Equal(180.0, arc.SweepDegrees, 9);
        AssertPoint(5, -5, 0, arc.PointAt(arc.StartDegrees + 90));
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(-0.5)]
    [InlineData(2.0)]
    [InlineData(-0.1)]
    public void FromBulge_RoundTripsEndPointsAndBulge(double bulge)
    {
        var p1 = new Point3(1, 2, 0);
        var p2 = new Point3(7, -3, 0);
        var arc = Arc.FromBulge(p1, p2, bulge);
        Assert.Equal(0, arc.StartPoint.DistanceTo(p1), 9);
        Assert.Equal(0, arc.EndPoint.DistanceTo(p2), 9);
        Assert.Equal(bulge, arc.Bulge, 9);
    }

    [Fact]
    public void Circle_AsFullSweepArc_HasExtremasPlusMinusRadius()
    {
        // utilities-tools acceptance: circle r=10 at the origin
        var box = new Arc(Point3.Origin, 10, 0, 360).Extents();
        AssertPoint(-10, -10, 0, box.Min);
        AssertPoint(10, 10, 0, box.Max);
        Assert.Equal(20, box.Width, 9);
        Assert.Equal(20, box.Height, 9);
        Assert.Equal(0, box.Depth, 9);
    }

    [Fact]
    public void Arc_Extents_IncludeOnlyAxisExtremesInsideTheSweep()
    {
        var box = new Arc(Point3.Origin, 10, 10, 90).Extents(); // 10..100 degrees
        Assert.Equal(10.0, box.Max.Y, 9);                         // 90 degrees is inside
        Assert.Equal(10 * Math.Cos(100 * Math.PI / 180), box.Min.X, 9);
        Assert.Equal(10 * Math.Sin(10 * Math.PI / 180), box.Min.Y, 9);
    }

    [Fact]
    public void Polyline_Extents_IncludeArcBulge()
    {
        var pl = new Polyline();
        pl.Points.Add(new PolyPoint(0, 0, 0, 1));
        pl.Points.Add(new PolyPoint(10, 0));
        var box = pl.Extents();
        Assert.Equal(-5.0, box.Min.Y, 9);
        Assert.Equal(10.0, box.Max.X, 9);
    }

    [Fact]
    public void Polyline_ClosedFlagAddsTheClosingSegment_EqualEndPointsDoNot()
    {
        var pl = new Polyline();
        pl.Points.Add(new PolyPoint(0, 0));
        pl.Points.Add(new PolyPoint(10, 0));
        pl.Points.Add(new PolyPoint(10, 10));
        Assert.Equal(2, pl.SegmentCount);
        pl.Closed = true;
        Assert.Equal(3, pl.SegmentCount);
        Assert.Equal(20 + Math.Sqrt(200), pl.Length, 9);

        var same = new Polyline();
        same.Points.Add(new PolyPoint(0, 0));
        same.Points.Add(new PolyPoint(5, 5));
        same.Points.Add(new PolyPoint(0, 0));
        Assert.Equal(2, same.SegmentCount);
    }

    [Fact]
    public void Flatten_StaysWithinTolerance()
    {
        var arc = new Arc(Point3.Origin, 10, 0, 270);
        var pts = arc.Flatten(0.01);
        Assert.True(pts.Count > 3);
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var mid = new Point3((pts[i].X + pts[i + 1].X) / 2, (pts[i].Y + pts[i + 1].Y) / 2, 0);
            Assert.True(10 - mid.DistanceTo(Point3.Origin) <= 0.01 + Eps);
        }
        AssertPoint(arc.StartPoint.X, arc.StartPoint.Y, 0, pts[0]);
        AssertPoint(arc.EndPoint.X, arc.EndPoint.Y, 0, pts[^1]);
    }

    [Fact]
    public void Matrix_RotationsFollowTheRightHandRule()
    {
        AssertPoint(0, 1, 0, Matrix4.RotationZ(90).Transform(new Point3(1, 0, 0)));
        AssertPoint(0, 0, 1, Matrix4.RotationX(90).Transform(new Point3(0, 1, 0)));
        AssertPoint(1, 0, 0, Matrix4.RotationY(90).Transform(new Point3(0, 0, 1)));
    }

    [Fact]
    public void Matrix_ProductAppliesTheRightOperandFirst()
    {
        var m = Matrix4.Translation(10, 0, 0) * Matrix4.RotationZ(90);
        AssertPoint(10, 1, 0, m.Transform(new Point3(1, 0, 0)));
    }

    [Fact]
    public void Matrix_IdentityAndScaleBehave()
    {
        Assert.True(Matrix4.Identity.IsIdentity);
        Assert.False(Matrix4.Translation(1, 0, 0).IsIdentity);
        AssertPoint(2, 6, -4, Matrix4.Scale(2, 3, -1).Transform(new Point3(1, 2, 4)));
        Assert.Equal(Matrix4.Translation(1, 2, 3), Matrix4.Translation(1, 2, 3));
    }

    [Fact]
    public void Box_EmptyUnionAndFromPoints()
    {
        Assert.True(Box3.Empty.IsEmpty);
        var box = Box3.FromPoints(new[] { new Point3(-60, -50, 0), new Point3(60, 50, 15) });
        Assert.Equal(120, box.Width, 9);
        Assert.Equal(100, box.Height, 9);
        Assert.Equal(15, box.Depth, 9);
        Assert.Equal(box, box.Union(Box3.Empty));
    }
}

public class PolylineSplitTests
{
    private static Polyline Square(double s)
    {
        var p = new Polyline { Closed = true };
        p.Points.Add(new PolyPoint(0, 0));
        p.Points.Add(new PolyPoint(s, 0));
        p.Points.Add(new PolyPoint(s, s));
        p.Points.Add(new PolyPoint(0, s));
        return p;
    }

    [Fact]
    public void SplitAt_ClosedSquare_LengthsAddUp()
    {
        var (head, tail) = Square(10).SplitAt(15);
        Assert.Equal(15, head.Length, 9);
        Assert.Equal(25, tail.Length, 9);
        Assert.Equal(10, head.Points[^1].X, 9);
        Assert.Equal(5, head.Points[^1].Y, 9);
        Assert.Equal(head.Points[^1].Position, tail.Points[0].Position);
        Assert.Equal(new Point3(0, 0, 0), tail.Points[^1].Position);
    }

    [Fact]
    public void SplitAt_Arc_KeepsSweepAndRadius()
    {
        var half = new Polyline();
        half.Points.Add(new PolyPoint(10, 0, 0, 1));   // bulge 1 = half circle ccw
        half.Points.Add(new PolyPoint(-10, 0));
        var (head, tail) = half.SplitAt(Math.PI * 10 / 4);
        Assert.Equal(Math.PI * 10 / 4, head.Length, 9);
        Assert.Equal(Math.PI * 10 * 3 / 4, tail.Length, 9);
        Assert.Equal(Math.Sqrt(50), head.Points[^1].X, 6);
        Assert.Equal(Math.Sqrt(50), head.Points[^1].Y, 6);
    }

    [Fact]
    public void SplitAt_BeyondEnd_GivesWholeHeadAndPointTail()
    {
        var (head, tail) = Square(10).SplitAt(100);
        Assert.Equal(40, head.Length, 9);
        Assert.Single(tail.Points);
    }
}
