// WHAT: Medial axis (skeleton) of a region of closed shapes with holes (even-odd nesting): a graph
// of nodes (X, Y, R = distance to the nearest boundary) joined by straight edges. Used by V-Carve:
// the cutter tip follows the axis at depth R / tan(A/2).
// HOW: The boundary is sampled densely (spacing 10 x tolerance, finer on tight arcs), the Delaunay
// triangulation of the samples gives the Voronoi diagram, and its edges that lie inside the region
// and separate non-neighbouring samples approximate the axis (the classic sampled medial axis).
// Chains between junctions and ends are simplified within `tolerance` in (X, Y, R) and the kept
// nodes get their exact boundary distance. Branches that end at a sharp convex corner are extended
// to the corner (R = 0), which the sampling would stop about one spacing short of. A region whose
// axis is a single point (a circle) yields one node and no edge.
using DelaunatorSharp;

namespace CutSense.Core.Geometry;

public sealed record SkeletonNode(double X, double Y, double R);

public sealed class Skeleton
{
    public List<SkeletonNode> Nodes { get; } = new();
    public List<(int A, int B)> Edges { get; } = new();
}

public static class SkeletonBuilder
{
    private const int MaxSamples = 400000;

    private sealed record Sample(double X, double Y, int Ring, int Index, bool Corner);

    public static Skeleton Compute(IReadOnlyList<Polyline> region, double tolerance)
    {
        var result = new Skeleton();
        var rings = Shapes2D.Nest(region, tolerance).SelectMany(g => g.Holes.Prepend(g.Outer)).ToList();
        if (rings.Count == 0) return result;

        var perimeter = rings.Sum(r => r.Length);
        var spacing = Math.Max(10 * tolerance, perimeter / MaxSamples);
        var samples = new List<Sample>();
        var counts = new List<int>();
        for (var r = 0; r < rings.Count; r++) counts.Add(SampleRing(rings[r], r, spacing, tolerance, samples));
        if (samples.Count < 3) return result;

        var tester = new Shapes2D.PointTester(rings, tolerance);
        var delaunay = new Delaunator(samples.Select(s => (IPoint)new DelaunatorSharp.Point(s.X, s.Y)).ToArray());
        var triangles = delaunay.Triangles;
        var half = delaunay.Halfedges;

        var centers = new (double X, double Y, bool Inside)[triangles.Length / 3];
        for (var t = 0; t < centers.Length; t++)
        {
            var (a, b, c) = (samples[triangles[3 * t]], samples[triangles[3 * t + 1]], samples[triangles[3 * t + 2]]);
            var o = Circumcenter(a, b, c);
            centers[t] = (o.X, o.Y, !double.IsNaN(o.X) && tester.Contains(o.X, o.Y));
        }

        var nodes = new NodeIndex(tolerance / 2);
        var edges = new HashSet<(int, int)>();
        var cornerTips = new List<(int Node, double X, double Y)>();
        for (var e = 0; e < triangles.Length; e++)
        {
            var (t1, t2) = (e / 3, half[e] < 0 ? -1 : half[e] / 3);
            var (a, b) = (samples[triangles[e]], samples[triangles[e % 3 == 2 ? e - 2 : e + 1]]);
            if (!centers[t1].Inside) continue;
            if (IsNeighbour(a, b, counts)) continue;
            if (t2 < 0 || !centers[t2].Inside) continue;
            if (t1 > t2) continue;
            var n1 = nodes.Add(centers[t1].X, centers[t1].Y);
            var n2 = nodes.Add(centers[t2].X, centers[t2].Y);
            if (n1 != n2) edges.Add((Math.Min(n1, n2), Math.Max(n1, n2)));
        }
        // Corner snapping: three consecutive samples with a corner in the middle and an inside circumcentre.
        for (var t = 0; t < centers.Length; t++)
        {
            if (!centers[t].Inside) continue;
            var s = new[] { samples[triangles[3 * t]], samples[triangles[3 * t + 1]], samples[triangles[3 * t + 2]] };
            for (var k = 0; k < 3; k++)
            {
                var (mid, p, q) = (s[k], s[(k + 1) % 3], s[(k + 2) % 3]);
                if (mid.Corner && IsNeighbour(mid, p, counts) && IsNeighbour(mid, q, counts))
                    cornerTips.Add((nodes.Add(centers[t].X, centers[t].Y), mid.X, mid.Y));
            }
        }
        var points = nodes.Points;
        var radius = points.Select(p => DistanceToRings(rings, p.X, p.Y, tolerance)).ToList();
        foreach (var (node, x, y) in cornerTips)
        {
            var corner = nodes.Add(x, y);
            if (corner >= radius.Count) radius.Add(0);
            else radius[corner] = 0;
            if (corner != node) edges.Add((Math.Min(node, corner), Math.Max(node, corner)));
        }
        points = nodes.Points;
        while (radius.Count < points.Count) radius.Add(0);

        Simplify(points, radius, edges, rings, tolerance, result);
        return result;
    }

    // ------------------------------------------------------------------ sampling

    private static int SampleRing(Polyline ring, int index, double spacing, double tolerance, List<Sample> samples)
    {
        var start = samples.Count;
        var segments = ring.Segments.ToList();
        for (var i = 0; i < segments.Count; i++)
        {
            var s = segments[i];
            var previous = segments[(i + segments.Count - 1) % segments.Count];
            var corner = AngleBetween(previous.EndTangent, s.StartTangent) > 1.0;
            var steps = Math.Max(1, (int)Math.Ceiling(s.Length / spacing));
            if (s.IsArc)
            {
                var arc = s.ToArc();
                var maxStep = arc.Radius > tolerance ? 2 * Math.Acos(1 - tolerance / arc.Radius) : Math.PI / 2;
                steps = Math.Max(steps, (int)Math.Ceiling(Math.Abs(arc.SweepDegrees) * Math.PI / 180 / maxStep));
            }
            for (var k = 0; k < steps; k++)
            {
                var p = s.IsArc
                    ? s.ToArc().PointAt(s.ToArc().StartDegrees + s.ToArc().SweepDegrees * k / steps)
                    : Lerp(s.Start, s.End, (double)k / steps);
                samples.Add(new Sample(p.X, p.Y, index, samples.Count - start, k == 0 && corner));
            }
        }
        return samples.Count - start;
    }

    private static Point3 Lerp(Point3 a, Point3 b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, 0);

    private static double AngleBetween((double X, double Y) a, (double X, double Y) b) =>
        Math.Atan2(Math.Abs(a.X * b.Y - a.Y * b.X), a.X * b.X + a.Y * b.Y) * 180 / Math.PI;

    /// <summary>Samples next to each other on the same ring (their Voronoi edge is not a medial axis edge).</summary>
    private static bool IsNeighbour(Sample a, Sample b, List<int> counts)
    {
        if (a.Ring != b.Ring) return false;
        var d = Math.Abs(a.Index - b.Index);
        return d == 1 || d == counts[a.Ring] - 1;
    }

    private static (double X, double Y) Circumcenter(Sample a, Sample b, Sample c)
    {
        var (bx, by, cx, cy) = (b.X - a.X, b.Y - a.Y, c.X - a.X, c.Y - a.Y);
        var d = 2 * (bx * cy - by * cx);
        if (Math.Abs(d) < 1e-18) return (double.NaN, double.NaN);
        var (b2, c2) = (bx * bx + by * by, cx * cx + cy * cy);
        return (a.X + (cy * b2 - by * c2) / d, a.Y + (bx * c2 - cx * b2) / d);
    }

    private static double DistanceToRings(List<Polyline> rings, double x, double y, double tolerance)
    {
        var best = double.MaxValue;
        foreach (var ring in rings)
            foreach (var s in ring.Segments)
                best = Math.Min(best, s.IsArc ? ArcDistance(s, x, y) : SegmentDistance(s.Start, s.End, x, y));
        return best;
    }

    private static double ArcDistance(Segment s, double x, double y)
    {
        var arc = s.ToArc();
        var angle = Math.Atan2(y - arc.Center.Y, x - arc.Center.X) * 180 / Math.PI;
        var sweep = arc.SweepDegrees;
        var from = (angle - arc.StartDegrees) * Math.Sign(sweep);
        from = ((from % 360) + 360) % 360;
        if (from <= Math.Abs(sweep))
            return Math.Abs(Math.Sqrt((x - arc.Center.X) * (x - arc.Center.X) + (y - arc.Center.Y) * (y - arc.Center.Y)) - arc.Radius);
        return Math.Min(Math.Sqrt(Math.Pow(x - s.Start.X, 2) + Math.Pow(y - s.Start.Y, 2)),
            Math.Sqrt(Math.Pow(x - s.End.X, 2) + Math.Pow(y - s.End.Y, 2)));
    }

    private static double SegmentDistance(Point3 a, Point3 b, double x, double y)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var len2 = dx * dx + dy * dy;
        var t = len2 < 1e-24 ? 0 : Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / len2, 0, 1);
        return Math.Sqrt(Math.Pow(x - (a.X + t * dx), 2) + Math.Pow(y - (a.Y + t * dy), 2));
    }

    // ------------------------------------------------------------------ nodes

    /// <summary>Points merged when closer than `cell` (grid hashing with neighbour lookup).</summary>
    private sealed class NodeIndex
    {
        private readonly double _cell;
        private readonly Dictionary<(long, long), List<int>> _grid = new();
        public List<(double X, double Y)> Points { get; } = new();

        public NodeIndex(double cell) => _cell = Math.Max(cell, 1e-9);

        public int Add(double x, double y)
        {
            var (cx, cy) = ((long)Math.Floor(x / _cell), (long)Math.Floor(y / _cell));
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                    if (_grid.TryGetValue((cx + i, cy + j), out var list))
                        foreach (var n in list)
                            if (Math.Abs(Points[n].X - x) <= _cell && Math.Abs(Points[n].Y - y) <= _cell) return n;
            Points.Add((x, y));
            if (!_grid.TryGetValue((cx, cy), out var cellList)) _grid[(cx, cy)] = cellList = new List<int>();
            cellList.Add(Points.Count - 1);
            return Points.Count - 1;
        }
    }

    // ------------------------------------------------------------------ simplification

    private static void Simplify(List<(double X, double Y)> points, List<double> radius, HashSet<(int, int)> edges,
        List<Polyline> rings, double tolerance, Skeleton result)
    {
        var adjacent = new Dictionary<int, List<int>>();
        foreach (var (a, b) in edges)
        {
            if (!adjacent.TryGetValue(a, out var la)) adjacent[a] = la = new List<int>();
            if (!adjacent.TryGetValue(b, out var lb)) adjacent[b] = lb = new List<int>();
            la.Add(b);
            lb.Add(a);
        }
        if (adjacent.Count == 0)
        {
            // No edges: the axis is a point (circle) when the sampling produced inside circumcentres.
            if (points.Count > 0)
            {
                var centre = (X: points.Average(p => p.X), Y: points.Average(p => p.Y));
                result.Nodes.Add(new SkeletonNode(centre.X, centre.Y, DistanceToRings(rings, centre.X, centre.Y, tolerance)));
            }
            return;
        }

        var kept = new Dictionary<int, int>();
        int Keep(int node)
        {
            if (kept.TryGetValue(node, out var id)) return id;
            var (x, y) = points[node];
            var r = radius[node] == 0 ? 0 : DistanceToRings(rings, x, y, tolerance);
            result.Nodes.Add(new SkeletonNode(x, y, r));
            return kept[node] = result.Nodes.Count - 1;
        }

        var visited = new HashSet<(int, int)>();
        var starts = adjacent.Keys.Where(n => adjacent[n].Count != 2).ToList();
        starts.AddRange(adjacent.Keys.Where(n => adjacent[n].Count == 2));          // loops without a junction
        foreach (var start in starts)
        {
            foreach (var first in adjacent[start])
            {
                if (visited.Contains(Key(start, first))) continue;
                var chain = new List<int> { start };
                int previous = start, current = first;
                visited.Add(Key(previous, current));
                while (true)
                {
                    chain.Add(current);
                    if (adjacent[current].Count != 2 || current == start) break;
                    var next = adjacent[current].First(n => n != previous);
                    if (visited.Contains(Key(current, next))) break;
                    visited.Add(Key(current, next));
                    (previous, current) = (current, next);
                }
                EmitChain(chain, points, radius, tolerance, Keep, result);
            }
        }
    }

    private static (int, int) Key(int a, int b) => (Math.Min(a, b), Math.Max(a, b));

    private static void EmitChain(List<int> chain, List<(double X, double Y)> points, List<double> radius, double tolerance,
        Func<int, int> keep, Skeleton result)
    {
        var flags = new bool[chain.Count];
        flags[0] = flags[^1] = true;
        Reduce(chain, points, radius, 0, chain.Count - 1, tolerance, flags);
        var last = -1;
        for (var i = 0; i < chain.Count; i++)
        {
            if (!flags[i]) continue;
            var id = keep(chain[i]);
            if (last >= 0 && last != id) result.Edges.Add((last, id));
            last = id;
        }
    }

    /// <summary>Douglas-Peucker in (X, Y, R): marks the nodes that must stay.</summary>
    private static void Reduce(List<int> chain, List<(double X, double Y)> points, List<double> radius, int from, int to,
        double tolerance, bool[] flags)
    {
        if (to <= from + 1) return;
        var (a, b) = (chain[from], chain[to]);
        double[] A() => new[] { points[a].X, points[a].Y, radius[a] };
        double[] B() => new[] { points[b].X, points[b].Y, radius[b] };
        var (pa, pb) = (A(), B());
        var worst = -1;
        var worstDistance = tolerance;
        for (var i = from + 1; i < to; i++)
        {
            var c = chain[i];
            var d = LineDistance(new[] { points[c].X, points[c].Y, radius[c] }, pa, pb);
            if (d > worstDistance) (worst, worstDistance) = (i, d);
        }
        if (worst < 0) return;
        flags[worst] = true;
        Reduce(chain, points, radius, from, worst, tolerance, flags);
        Reduce(chain, points, radius, worst, to, tolerance, flags);
    }

    private static double LineDistance(double[] p, double[] a, double[] b)
    {
        double dot = 0, len2 = 0;
        for (var i = 0; i < 3; i++)
        {
            dot += (p[i] - a[i]) * (b[i] - a[i]);
            len2 += (b[i] - a[i]) * (b[i] - a[i]);
        }
        var t = len2 < 1e-24 ? 0 : Math.Clamp(dot / len2, 0, 1);
        double d2 = 0;
        for (var i = 0; i < 3; i++) d2 += Math.Pow(p[i] - (a[i] + t * (b[i] - a[i])), 2);
        return Math.Sqrt(d2);
    }
}
