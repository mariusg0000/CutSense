// WHAT: 2D shape operations on polylines with bulge arcs: offset (closed and open), polygon
// booleans, nesting into outer/hole groups, join, reverse, clean, set start and arc fitting
// (cad-editing.md). Works in the XY plane; Z of results is the Z of the first input point.
// HOW: Clipper2 does the polygon work on flattened outlines (precision 1e-6 drawing units); results
// are re-fitted to arcs with ArcFit so toolpaths keep arcs. Closed shapes are normalised to
// counter-clockwise before Clipper sees them, so a positive offset always grows a shape and union
// uses the non-zero fill rule regardless of the drawing direction of the inputs. Results use
// Clipper's convention: outer paths counter-clockwise, holes clockwise.
using Clipper2Lib;

namespace CutSense.Core.Geometry;

public enum JoinKind { Round, Mitre }

public static class Shapes2D
{
    private const int Precision = 6;

    // ---------------------------------------------------------------- basics

    /// <summary>Area with exact circular segments; positive for counter-clockwise closed polylines.</summary>
    public static double SignedArea(Polyline p)
    {
        double twice = 0, segments = 0;
        foreach (var s in p.Segments)
        {
            twice += s.Start.X * s.End.Y - s.End.X * s.Start.Y;
            if (!s.IsArc) continue;
            var theta = 4 * Math.Atan(s.Bulge);
            var r = s.Start.DistanceTo(s.End) / (2 * Math.Sin(theta / 2));
            segments += r * r / 2 * (theta - Math.Sin(theta));
        }
        return twice / 2 + segments;
    }

    public static Polyline Reverse(Polyline p)
    {
        var n = p.Points.Count;
        var result = new Polyline { Closed = p.Closed };
        for (var k = 0; k < n; k++)
        {
            var q = p.Points[n - 1 - k];
            var bulge = k < n - 1 || p.Closed ? -p.Points[(n - 2 - k + n) % n].Bulge : 0;
            result.Points.Add(q with { Bulge = bulge });
        }
        return result;
    }

    /// <summary>Removes consecutive points closer than `tolerance` (also last to first when closed).</summary>
    public static Polyline Clean(Polyline p, double tolerance)
    {
        var result = new Polyline { Closed = p.Closed };
        foreach (var pt in p.Points)
        {
            if (result.Points.Count > 0 && result.Points[^1].Position.DistanceTo(pt.Position) <= tolerance)
                continue;
            result.Points.Add(pt);
        }
        if (p.Closed && result.Points.Count > 1 && result.Points[^1].Position.DistanceTo(result.Points[0].Position) <= tolerance)
            result.Points.RemoveAt(result.Points.Count - 1);
        return result;
    }

    /// <summary>Rotates a closed polyline so that the point at `index` becomes the first point.</summary>
    public static Polyline SetStart(Polyline p, int index)
    {
        if (!p.Closed) throw new ArgumentException("Only a closed polyline has a movable start point.");
        var result = new Polyline { Closed = true };
        for (var i = 0; i < p.Points.Count; i++) result.Points.Add(p.Points[(index + i) % p.Points.Count]);
        return result;
    }

    // ---------------------------------------------------------------- offset

    /// <summary>
    /// Offsets closed shapes by `distance` (positive outward, negative inward). The shapes are
    /// combined with the even-odd rule, so a shape inside another is a hole.
    /// </summary>
    public static List<Polyline> Offset(IEnumerable<Polyline> closedShapes, double distance, double tolerance,
        JoinKind join = JoinKind.Round)
    {
        var shapes = closedShapes.ToList();
        var normalised = Clipper.BooleanOp(ClipType.Union, ToPaths(shapes, tolerance), null, FillRule.EvenOdd, Precision);
        var grown = Clipper.InflatePaths(normalised, distance, join == JoinKind.Round ? JoinType.Round : JoinType.Miter,
            EndType.Polygon, 2.0, Precision, tolerance);
        return FromPaths(grown, shapes, tolerance);
    }

    /// <summary>Closed outline enclosing an open polyline at `distance`, with round ends (slot shape).</summary>
    public static List<Polyline> OpenOffset(Polyline open, double distance, double tolerance)
    {
        var path = FlattenXY(open, tolerance);
        var grown = Clipper.InflatePaths(new PathsD { path }, distance, JoinType.Round, EndType.Round, 2.0, Precision, tolerance);
        return FromPaths(grown, new[] { open }, tolerance);
    }

    /// <summary>
    /// One-sided offset of an open polyline: `distance` is positive to the left of the travel direction
    /// and negative to the right. Built from the flat-ended outline Clipper makes around the path, so
    /// a path that crosses itself is not supported.
    /// </summary>
    public static List<Polyline> SideOffset(Polyline open, double distance, double tolerance)
    {
        var path = FlattenXY(open, tolerance);
        var result = new List<Polyline>();
        if (path.Count < 2 || distance == 0) return result;
        var d = Math.Abs(distance);
        var grown = Clipper.InflatePaths(new PathsD { path }, d, JoinType.Round, EndType.Butt, 2.0, Precision, tolerance);
        if (grown.Count == 0) return result;
        var outline = grown.OrderByDescending(p => Math.Abs(Clipper.Area(p))).First();
        if (!Clipper.IsPositive(outline)) outline.Reverse();

        var left = distance > 0;
        PointD Corner(PointD at, PointD from, PointD to)
        {
            var (dx, dy) = (to.x - from.x, to.y - from.y);
            var len = Math.Sqrt(dx * dx + dy * dy);
            var sign = left ? 1 : -1;
            return new PointD(at.x - sign * d * dy / len, at.y + sign * d * dx / len);
        }
        var startCorner = Corner(path[0], path[0], path[1]);
        var endCorner = Corner(path[^1], path[^2], path[^1]);
        var iStart = Nearest(outline, startCorner);
        var iEnd = Nearest(outline, endCorner);

        // Counter-clockwise outline: the right side runs start to end, the left side end to start.
        var from = left ? iEnd : iStart;
        var to = left ? iStart : iEnd;
        var chain = new Polyline();
        var z = open.Points[0].Z;
        for (var i = from; ; i = (i + 1) % outline.Count)
        {
            chain.Points.Add(new PolyPoint(outline[i].x, outline[i].y, z));
            if (i == to) break;
        }
        result.Add(ArcFit(left ? Reverse(chain) : chain, tolerance));
        return result;
    }

    private static int Nearest(PathD path, PointD p)
    {
        var best = 0;
        var bestDistance = double.MaxValue;
        for (var i = 0; i < path.Count; i++)
        {
            var dist = (path[i].x - p.x) * (path[i].x - p.x) + (path[i].y - p.y) * (path[i].y - p.y);
            if (dist < bestDistance) (best, bestDistance) = (i, dist);
        }
        return best;
    }

    // -------------------------------------------------------------- booleans

    public static List<Polyline> Union(IEnumerable<Polyline> subjects, double tolerance) =>
        Boolean(ClipType.Union, subjects, Array.Empty<Polyline>(), tolerance);

    public static List<Polyline> Difference(IEnumerable<Polyline> subjects, IEnumerable<Polyline> clips, double tolerance) =>
        Boolean(ClipType.Difference, subjects, clips, tolerance);

    public static List<Polyline> Intersection(IEnumerable<Polyline> subjects, IEnumerable<Polyline> clips, double tolerance) =>
        Boolean(ClipType.Intersection, subjects, clips, tolerance);

    public static List<Polyline> Xor(IEnumerable<Polyline> subjects, IEnumerable<Polyline> clips, double tolerance) =>
        Boolean(ClipType.Xor, subjects, clips, tolerance);

    private static List<Polyline> Boolean(ClipType type, IEnumerable<Polyline> subjects, IEnumerable<Polyline> clips, double tolerance)
    {
        var s = subjects.ToList();
        var c = clips.ToList();
        var result = Clipper.BooleanOp(type, ToPaths(s, tolerance, counterClockwise: true), ToPaths(c, tolerance, counterClockwise: true),
            FillRule.NonZero, Precision);
        return FromPaths(result, s.Concat(c), tolerance);
    }

    /// <summary>
    /// Union of regions: the shapes are nested (even-odd) into outer boundaries with holes, and
    /// overlapping regions then merge. Unlike Union, holes survive; outers come back counter-clockwise
    /// and holes clockwise.
    /// </summary>
    public static List<Polyline> UnionRegions(IReadOnlyList<Polyline> shapes, double tolerance) =>
        RegionBoolean(ClipType.Union, shapes, Array.Empty<Polyline>(), tolerance);

    /// <summary>Region `a` restricted to region `b` (both nested as in UnionRegions); holes survive.</summary>
    public static List<Polyline> IntersectRegions(IReadOnlyList<Polyline> a, IReadOnlyList<Polyline> b, double tolerance) =>
        RegionBoolean(ClipType.Intersection, a, b, tolerance);

    /// <summary>Region `a` without region `b` (both nested as in UnionRegions); holes survive.</summary>
    public static List<Polyline> DifferenceRegions(IReadOnlyList<Polyline> a, IReadOnlyList<Polyline> b, double tolerance) =>
        RegionBoolean(ClipType.Difference, a, b, tolerance);

    private static List<Polyline> RegionBoolean(ClipType type, IReadOnlyList<Polyline> subjects, IReadOnlyList<Polyline> clips, double tolerance)
    {
        PathsD Oriented(IReadOnlyList<Polyline> shapes)
        {
            var paths = new PathsD();
            foreach (var (outer, holes) in Nest(shapes, tolerance))
            {
                var o = FlattenXY(outer, tolerance);
                if (!Clipper.IsPositive(o)) o.Reverse();
                paths.Add(o);
                foreach (var hole in holes)
                {
                    var h = FlattenXY(hole, tolerance);
                    if (Clipper.IsPositive(h)) h.Reverse();
                    paths.Add(h);
                }
            }
            return paths;
        }
        var result = Clipper.BooleanOp(type, Oriented(subjects), Oriented(clips), FillRule.NonZero, Precision);
        return FromPaths(result, subjects.Concat(clips), tolerance);
    }

    // --------------------------------------------------------------- nesting

    /// <summary>
    /// Groups non-crossing closed shapes by containment (even-odd): a shape at even depth is an
    /// outer boundary, a shape directly inside it at odd depth is its hole; deeper shapes start new groups.
    /// </summary>
    public static List<(Polyline Outer, List<Polyline> Holes)> Nest(IReadOnlyList<Polyline> closedShapes, double tolerance)
    {
        var paths = closedShapes.Select(s => FlattenXY(s, tolerance)).ToList();
        var parent = new int[paths.Count];
        var depth = new int[paths.Count];
        for (var i = 0; i < paths.Count; i++)
        {
            parent[i] = -1;
            for (var j = 0; j < paths.Count; j++)
            {
                if (i == j || Clipper.PointInPolygon(paths[i][0], paths[j], Precision) != PointInPolygonResult.IsInside) continue;
                depth[i]++;
                if (parent[i] < 0 || Math.Abs(Clipper.Area(paths[j])) < Math.Abs(Clipper.Area(paths[parent[i]]))) parent[i] = j;
            }
        }
        var groups = new List<(Polyline, List<Polyline>)>();
        var groupOf = new Dictionary<int, int>();
        for (var i = 0; i < paths.Count; i++)
        {
            if (depth[i] % 2 != 0) continue;
            groupOf[i] = groups.Count;
            groups.Add((closedShapes[i], new List<Polyline>()));
        }
        for (var i = 0; i < paths.Count; i++)
            if (depth[i] % 2 != 0) groups[groupOf[parent[i]]].Item2.Add(closedShapes[i]);
        return groups;
    }

    // ------------------------------------------------------------ line clipping

    /// <summary>
    /// The parts of `lines` (closed outlines are taken as lines) that lie inside `region` (even-odd).
    /// A line that stays inside as a whole and returns to its start comes back closed.
    /// </summary>
    public static List<Polyline> ClipLines(IEnumerable<Polyline> lines, IEnumerable<Polyline> region, double tolerance)
    {
        var sources = lines.ToList();
        var subjects = new PathsD();
        foreach (var l in sources)
        {
            var path = FlattenXY(l, tolerance);
            if (l.Closed && path.Count > 0) path.Add(path[0]);
            subjects.Add(path);
        }
        var clipper = new ClipperD(Precision);
        clipper.AddOpenSubject(subjects);
        clipper.AddClip(ToPaths(region, tolerance));
        var closed = new PathsD();
        var open = new PathsD();
        clipper.Execute(ClipType.Intersection, FillRule.EvenOdd, closed, open);
        var z = sources.SelectMany(s => s.Points).Select(p => p.Z).FirstOrDefault();
        var result = new List<Polyline>();
        foreach (var path in open)
        {
            if (path.Count < 2) continue;
            var pl = new Polyline();
            foreach (var pt in path) pl.Points.Add(new PolyPoint(pt.x, pt.y, z));
            var (first, last) = (pl.Points[0], pl.Points[^1]);
            if (pl.Points.Count > 2 && Math.Abs(first.X - last.X) < tolerance / 10 && Math.Abs(first.Y - last.Y) < tolerance / 10)
            {
                pl.Points.RemoveAt(pl.Points.Count - 1);
                pl.Closed = true;
            }
            result.Add(ArcFit(pl, tolerance));
        }
        return result;
    }

    /// <summary>Even-odd point-in-region test with the region flattened once; points on the boundary count as inside.</summary>
    public sealed class PointTester
    {
        private readonly PathsD _paths;

        public PointTester(IEnumerable<Polyline> region, double tolerance) =>
            _paths = ToPaths(region, tolerance);

        public bool Contains(double x, double y)
        {
            var inside = false;
            foreach (var path in _paths)
            {
                var r = Clipper.PointInPolygon(new PointD(x, y), path, Precision);
                if (r == PointInPolygonResult.IsOn) return true;
                if (r == PointInPolygonResult.IsInside) inside = !inside;
            }
            return inside;
        }

        /// <summary>True when the straight segment stays inside the region (checked at `samples` + 1 points).</summary>
        public bool ContainsSegment(Point3 a, Point3 b, int samples = 8) =>
            Enumerable.Range(0, samples + 1).All(i => Contains(a.X + (b.X - a.X) * i / samples, a.Y + (b.Y - a.Y) * i / samples));
    }

    // ------------------------------------------------------------------ join

    /// <summary>
    /// Chains open polylines whose end points are within `tolerance` into longer polylines; a chain
    /// that returns to its start becomes closed. Closed inputs are returned unchanged.
    /// </summary>
    public static List<Polyline> Join(IEnumerable<Polyline> pieces, double tolerance)
    {
        var result = new List<Polyline>();
        var open = new List<Polyline>();
        foreach (var p in pieces)
            if (p.Closed || p.Points.Count < 2) result.Add(p);
            else open.Add(p);

        while (open.Count > 0)
        {
            var chain = Clone(open[0]);
            open.RemoveAt(0);
            while (Extend(chain, open, tolerance)) { }
            chain = Reverse(chain);
            while (Extend(chain, open, tolerance)) { }
            if (chain.Points.Count > 2 && Near(chain.Points[0], chain.Points[^1], tolerance))
            {
                chain.Points.RemoveAt(chain.Points.Count - 1);
                chain.Closed = true;
            }
            result.Add(chain);
        }
        return result;
    }

    /// <summary>Appends the first pool piece that touches the chain's last point; false when none does.</summary>
    private static bool Extend(Polyline chain, List<Polyline> pool, double tolerance)
    {
        var tip = chain.Points[^1];
        for (var i = 0; i < pool.Count; i++)
        {
            var q = pool[i];
            var next = Near(tip, q.Points[0], tolerance) ? q : Near(tip, q.Points[^1], tolerance) ? Reverse(q) : null;
            if (next is null) continue;
            pool.RemoveAt(i);
            chain.Points[^1] = tip with { Bulge = next.Points[0].Bulge };
            chain.Points.AddRange(next.Points.Skip(1));
            return true;
        }
        return false;
    }

    private static bool Near(PolyPoint a, PolyPoint b, double tolerance) => a.Position.DistanceTo(b.Position) <= tolerance;

    private static Polyline Clone(Polyline p)
    {
        var c = new Polyline { Closed = p.Closed };
        c.Points.AddRange(p.Points);
        return c;
    }

    // ----------------------------------------------------------- arc fitting

    /// <summary>
    /// Replaces runs of at least 4 straight-segment points that lie within `tolerance` of one circle
    /// and span at most 180 degrees by a single arc segment. Existing arcs are kept.
    /// </summary>
    public static Polyline ArcFit(Polyline p, double tolerance)
    {
        var pts = p.Points;
        var n = pts.Count;
        var lastPoint = p.Closed ? n : n - 1; // closed runs may end on the first point
        var result = new Polyline { Closed = p.Closed };
        var i = 0;
        while (i < n)
        {
            var best = 0;
            double bestBulge = 0;
            for (var j = i + 3; j <= lastPoint && StraightRun(pts, i, j, n); j++)
            {
                if (!TryFit(pts, i, j, n, tolerance, out var bulge)) break;
                (best, bestBulge) = (j, bulge);
            }
            result.Points.Add(best == 0 ? pts[i] : pts[i] with { Bulge = bestBulge });
            i = best == 0 ? i + 1 : best;
        }
        return result;
    }

    private static bool StraightRun(IReadOnlyList<PolyPoint> pts, int i, int j, int n)
    {
        for (var k = i; k < j; k++)
            if (pts[k % n].Bulge != 0) return false;
        return true;
    }

    private static bool TryFit(IReadOnlyList<PolyPoint> pts, int i, int j, int n, double tolerance, out double bulge)
    {
        bulge = 0;
        PolyPoint P(int k) => pts[k % n];
        var a = P(i);
        var m = P((i + j) / 2);
        var b = P(j);
        var d = 2 * (a.X * (m.Y - b.Y) + m.X * (b.Y - a.Y) + b.X * (a.Y - m.Y));
        if (Math.Abs(d) < 1e-12) return false;
        var cx = ((a.X * a.X + a.Y * a.Y) * (m.Y - b.Y) + (m.X * m.X + m.Y * m.Y) * (b.Y - a.Y) + (b.X * b.X + b.Y * b.Y) * (a.Y - m.Y)) / d;
        var cy = ((a.X * a.X + a.Y * a.Y) * (b.X - m.X) + (m.X * m.X + m.Y * m.Y) * (a.X - b.X) + (b.X * b.X + b.Y * b.Y) * (m.X - a.X)) / d;
        var r = Math.Sqrt((a.X - cx) * (a.X - cx) + (a.Y - cy) * (a.Y - cy));

        double total = 0;
        var sign = 0;
        for (var k = i; k <= j; k++)
        {
            var q = P(k);
            if (Math.Abs(Math.Sqrt((q.X - cx) * (q.X - cx) + (q.Y - cy) * (q.Y - cy)) - r) > tolerance) return false;
            if (k == j) break;
            var q2 = P(k + 1);
            var cross = (q.X - cx) * (q2.Y - cy) - (q.Y - cy) * (q2.X - cx);
            var dot = (q.X - cx) * (q2.X - cx) + (q.Y - cy) * (q2.Y - cy);
            var step = Math.Atan2(cross, dot);
            if (step == 0 || (sign != 0 && Math.Sign(step) != sign)) return false;
            sign = Math.Sign(step);
            total += step;
        }
        if (Math.Abs(total) > Math.PI + 1e-9) return false;
        bulge = Math.Tan(total / 4);
        return true;
    }

    // ------------------------------------------------------ Clipper plumbing

    private static PathD FlattenXY(Polyline p, double tolerance)
    {
        var pts = p.Flatten(tolerance);
        var count = p.Closed && pts.Count > 1 ? pts.Count - 1 : pts.Count;
        var path = new PathD(count);
        for (var i = 0; i < count; i++) path.Add(new PointD(pts[i].X, pts[i].Y));
        return path;
    }

    private static PathsD ToPaths(IEnumerable<Polyline> shapes, double tolerance, bool counterClockwise = false)
    {
        var paths = new PathsD();
        foreach (var s in shapes)
        {
            var path = FlattenXY(s, tolerance);
            if (counterClockwise && !Clipper.IsPositive(path)) path.Reverse();
            paths.Add(path);
        }
        return paths;
    }

    private static List<Polyline> FromPaths(PathsD paths, IEnumerable<Polyline> sources, double tolerance)
    {
        var z = sources.SelectMany(s => s.Points).Select(p => p.Z).FirstOrDefault();
        var result = new List<Polyline>();
        foreach (var path in paths)
        {
            var pl = new Polyline { Closed = true };
            foreach (var pt in path) pl.Points.Add(new PolyPoint(pt.x, pt.y, z));
            result.Add(ArcFit(pl, tolerance));
        }
        return result;
    }
}
