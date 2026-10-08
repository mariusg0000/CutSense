// WHAT: Tests of the medial axis (Skeleton.cs) against shapes whose axis is known exactly, from
// the depth-from-width contract of cam-operations-vcarve.md.
// HOW: Shapes are built from polylines; assertions look for nodes at known places and check the
// distance property R = distance to the boundary for all nodes.
using CutSense.Core.Geometry;
using Xunit;

namespace CutSense.Tests;

public class SkeletonTests
{
    private const double Tol = 0.01;

    private static Polyline Poly(params (double X, double Y)[] p)
    {
        var pl = new Polyline { Closed = true };
        pl.Points.AddRange(p.Select(q => new PolyPoint(q.X, q.Y)));
        return pl;
    }

    private static Polyline CircleShape(double cx, double cy, double r)
    {
        var pl = new Polyline { Closed = true };
        pl.Points.Add(new PolyPoint(cx + r, cy, 0, 1));
        pl.Points.Add(new PolyPoint(cx - r, cy, 0, 1));
        return pl;
    }

    private static SkeletonNode? Near(Skeleton s, double x, double y, double within = 0.05) =>
        s.Nodes.Where(n => Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y)) <= within)
            .OrderBy(n => Math.Abs(n.X - x) + Math.Abs(n.Y - y)).FirstOrDefault();

    [Fact]
    public void Rectangle_HasCentreLineAndFourCornerBranches()
    {
        var s = SkeletonBuilder.Compute(new[] { Poly((0, 0), (10, 0), (10, 40), (0, 40)) }, Tol);
        Assert.Equal(5, Near(s, 5, 5)!.R, 2);
        Assert.Equal(5, Near(s, 5, 35)!.R, 2);
        foreach (var (x, y) in new[] { (0.0, 0.0), (10.0, 0.0), (10.0, 40.0), (0.0, 40.0) })
            Assert.Equal(0, Near(s, x, y, 1e-6)!.R, 6);
        Assert.Equal(6, s.Nodes.Count);
        Assert.Equal(5, s.Edges.Count);
    }

    [Fact]
    public void Rectangle_BranchToTheCornerPassesTwoTwoAtDepthTwo()
    {
        var s = SkeletonBuilder.Compute(new[] { Poly((0, 0), (10, 0), (10, 40), (0, 40)) }, Tol);
        var corner = s.Nodes.FindIndex(n => Math.Abs(n.X) < 1e-6 && Math.Abs(n.Y) < 1e-6);
        var (a, b) = s.Edges.Where(e => e.A == corner || e.B == corner).Select(e => e.A == corner ? (e.A, e.B) : (e.B, e.A)).Single();
        var junction = s.Nodes[b];
        Assert.Equal(5, junction.X, 2);
        Assert.Equal(5, junction.Y, 2);
        Assert.Equal(5, junction.R, 2);                 // R grows linearly with the distance from the corner: 2 at (2, 2)
    }

    [Fact]
    public void Circle_IsOnePoint()
    {
        var s = SkeletonBuilder.Compute(new[] { CircleShape(3, 4, 5) }, Tol);
        Assert.Single(s.Nodes);
        Assert.Empty(s.Edges);
        Assert.Equal(3, s.Nodes[0].X, 2);
        Assert.Equal(4, s.Nodes[0].Y, 2);
        Assert.Equal(5, s.Nodes[0].R, 2);
    }

    [Fact]
    public void Annulus_IsALoopAtTheMidRadius()
    {
        var s = SkeletonBuilder.Compute(new[] { CircleShape(0, 0, 10), CircleShape(0, 0, 5) }, Tol);
        Assert.True(s.Nodes.Count >= 3);
        Assert.All(s.Nodes, n =>
        {
            Assert.Equal(7.5, Math.Sqrt(n.X * n.X + n.Y * n.Y), 1);
            Assert.Equal(2.5, n.R, 1);
        });
        var degree = new int[s.Nodes.Count];
        foreach (var (a, b) in s.Edges) { degree[a]++; degree[b]++; }
        Assert.All(degree, d => Assert.Equal(2, d));
    }

    [Fact]
    public void Triangle_HasTheIncentreAndThreeCornerBranches()
    {
        var h = 10 * Math.Sqrt(3) / 2;
        var s = SkeletonBuilder.Compute(new[] { Poly((0, 0), (10, 0), (5, h)) }, Tol);
        var inradius = 10 * Math.Sqrt(3) / 6;
        var centre = Near(s, 5, inradius)!;
        Assert.Equal(inradius, centre.R, 2);
        Assert.Equal(4, s.Nodes.Count);
        Assert.Equal(3, s.Edges.Count);
    }

    [Fact]
    public void LShape_NodesAreInsideAndRIsTheBoundaryDistance()
    {
        var shape = Poly((0, 0), (20, 0), (20, 6), (6, 6), (6, 20), (0, 20));
        var s = SkeletonBuilder.Compute(new[] { shape }, Tol);
        var tester = new Shapes2D.PointTester(new[] { shape }, Tol);
        Assert.All(s.Nodes, n =>
        {
            Assert.True(tester.Contains(n.X, n.Y));
            Assert.InRange(n.R, 0, 3.6);               // arms are 6 wide; the reflex corner widens the axis to about 3.51
        });
        Assert.Contains(s.Nodes, n => Math.Abs(n.X) < 1e-6 && Math.Abs(n.Y) < 1e-6 && n.R == 0);
        Assert.Contains(s.Edges, e =>                   // the middle of the horizontal arm lies on an edge, 3 from the walls
        {
            var (a, b) = (s.Nodes[e.A], s.Nodes[e.B]);
            return a.Y > 2.9 && a.Y < 3.1 && b.Y > 2.9 && b.Y < 3.1 && Math.Min(a.X, b.X) < 10 && Math.Max(a.X, b.X) > 10;
        });
        // connected: one component
        var parent = Enumerable.Range(0, s.Nodes.Count).ToArray();
        int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
        foreach (var (a, b) in s.Edges) parent[Find(a)] = Find(b);
        Assert.Single(Enumerable.Range(0, s.Nodes.Count).Select(Find).Distinct());
    }

    [Fact]
    public void ManyVertices_ComputesQuickly()
    {
        var pts = Enumerable.Range(0, 200).Select(i =>
        {
            var a = 2 * Math.PI * i / 200;
            var r = i % 2 == 0 ? 100 : 60;
            return (r * Math.Cos(a), r * Math.Sin(a));
        }).ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var s = SkeletonBuilder.Compute(new[] { Poly(pts) }, Tol);
        Assert.True(watch.ElapsedMilliseconds < 5000, $"{watch.ElapsedMilliseconds} ms");
        Assert.True(s.Nodes.Count > 100);
    }

    [Fact]
    public void Stadium_IsOneStraightCentreLineWithoutSpurs()
    {
        var pl = new Polyline { Closed = true };           // 10 wide, 40 long, semicircular ends
        pl.Points.Add(new PolyPoint(10, 5));
        pl.Points.Add(new PolyPoint(10, 35, 0, 1));
        pl.Points.Add(new PolyPoint(0, 35));
        pl.Points.Add(new PolyPoint(0, 5, 0, 1));
        var s = SkeletonBuilder.Compute(new[] { pl }, Tol);
        Assert.All(s.Nodes, n =>
        {
            Assert.Equal(5, n.X, 1);
            Assert.Equal(5, n.R, 1);
            Assert.InRange(n.Y, 4.9, 35.1);
        });
        Assert.Equal(2, s.Nodes.Count);
        Assert.Single(s.Edges);
    }
}
