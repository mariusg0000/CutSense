// WHAT: XY intersection points between polyline segments (lines and bulge arcs) and between whole
// polylines, used by Break At Intersections, Intersection Points and Trim (cad-editing.md).
// HOW: Closed-form line/line, line/circle and circle/circle solutions, filtered to the segment
// extents and arc sweeps with `tolerance`; points closer than `tolerance` are reported once. Z is
// interpolated from the first segment's end points. Overlapping collinear segments yield no point.
namespace CutSense.Core.Geometry;

public static class Intersections
{
    /// <summary>Intersection points of two segments.</summary>
    public static List<Point3> Of(Segment a, Segment b, double tolerance)
    {
        var result = new List<Point3>();
        if (!a.IsArc && !b.IsArc) LineLine(a, b, tolerance, result);
        else if (!a.IsArc) LineArc(a, b.ToArc(), tolerance, result);
        else if (!b.IsArc) LineArc(b, a.ToArc(), tolerance, result);
        else ArcArc(a.ToArc(), b.ToArc(), tolerance, result);
        return result;
    }

    /// <summary>Crossings between two polylines, each once.</summary>
    public static List<Point3> Between(Polyline a, Polyline b, double tolerance)
    {
        var points = new List<Point3>();
        foreach (var sa in a.Segments)
            foreach (var sb in b.Segments)
                Add(points, Of(sa, sb, tolerance), tolerance);
        return points;
    }

    /// <summary>Crossings of a polyline with itself (segments that are not neighbours).</summary>
    public static List<Point3> Self(Polyline p, double tolerance)
    {
        var points = new List<Point3>();
        var segments = p.Segments.ToList();
        for (var i = 0; i < segments.Count; i++)
            for (var j = i + 2; j < segments.Count; j++)
            {
                if (p.Closed && i == 0 && j == segments.Count - 1) continue;
                Add(points, Of(segments[i], segments[j], tolerance), tolerance);
            }
        return points;
    }

    public static void Add(List<Point3> into, IEnumerable<Point3> found, double tolerance)
    {
        foreach (var q in found)
            if (!into.Any(p => p.DistanceTo(q) < tolerance)) into.Add(q);
    }

    private static void LineLine(Segment a, Segment b, double tol, List<Point3> result)
    {
        var (dx1, dy1) = (a.End.X - a.Start.X, a.End.Y - a.Start.Y);
        var (dx2, dy2) = (b.End.X - b.Start.X, b.End.Y - b.Start.Y);
        var det = dx1 * dy2 - dy1 * dx2;
        var (l1, l2) = (Math.Sqrt(dx1 * dx1 + dy1 * dy1), Math.Sqrt(dx2 * dx2 + dy2 * dy2));
        if (l1 < 1e-12 || l2 < 1e-12 || Math.Abs(det) < 1e-12 * l1 * l2) return;
        var (ex, ey) = (b.Start.X - a.Start.X, b.Start.Y - a.Start.Y);
        var t = (ex * dy2 - ey * dx2) / det;
        var u = (ex * dy1 - ey * dx1) / det;
        if (t * l1 < -tol || t * l1 > l1 + tol || u * l2 < -tol || u * l2 > l2 + tol) return;
        t = Math.Clamp(t, 0, 1);
        result.Add(new Point3(a.Start.X + t * dx1, a.Start.Y + t * dy1, a.Start.Z + t * (a.End.Z - a.Start.Z)));
    }

    private static void LineArc(Segment line, Arc arc, double tol, List<Point3> result)
    {
        var (dx, dy) = (line.End.X - line.Start.X, line.End.Y - line.Start.Y);
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-12) return;
        var (ux, uy) = (dx / len, dy / len);
        var (fx, fy) = (line.Start.X - arc.Center.X, line.Start.Y - arc.Center.Y);
        var b = fx * ux + fy * uy;
        var c = fx * fx + fy * fy - arc.Radius * arc.Radius;
        var disc = b * b - c;
        if (disc < -tol * arc.Radius) return;
        var root = Math.Sqrt(Math.Max(0, disc));
        var ts = root < tol * 1e-3 ? new[] { -b } : new[] { -b - root, -b + root };
        foreach (var s in ts)
        {
            if (s < -tol || s > len + tol) continue;
            var p = new Point3(line.Start.X + ux * s, line.Start.Y + uy * s, line.Start.Z + (line.End.Z - line.Start.Z) * Math.Clamp(s / len, 0, 1));
            if (OnArc(arc, p, tol)) result.Add(p);
        }
    }

    private static void ArcArc(Arc a, Arc b, double tol, List<Point3> result)
    {
        var (dx, dy) = (b.Center.X - a.Center.X, b.Center.Y - a.Center.Y);
        var d = Math.Sqrt(dx * dx + dy * dy);
        if (d < 1e-12 || d > a.Radius + b.Radius + tol || d < Math.Abs(a.Radius - b.Radius) - tol) return;
        var along = (d * d + a.Radius * a.Radius - b.Radius * b.Radius) / (2 * d);
        var h = Math.Sqrt(Math.Max(0, a.Radius * a.Radius - along * along));
        var (mx, my) = (a.Center.X + dx / d * along, a.Center.Y + dy / d * along);
        var candidates = h < tol * 1e-3
            ? new[] { new Point3(mx, my, a.Center.Z) }
            : new[] { new Point3(mx - dy / d * h, my + dx / d * h, a.Center.Z), new Point3(mx + dy / d * h, my - dx / d * h, a.Center.Z) };
        foreach (var p in candidates)
            if (OnArc(a, p, tol) && OnArc(b, p, tol)) result.Add(p);
    }

    /// <summary>True when the point (assumed on the circle) lies within the arc's sweep.</summary>
    public static bool OnArc(Arc arc, Point3 p, double tol)
    {
        var angle = Math.Atan2(p.Y - arc.Center.Y, p.X - arc.Center.X) * 180.0 / Math.PI;
        var d = arc.SweepDegrees >= 0 ? angle - arc.StartDegrees : arc.StartDegrees - angle;
        d = ((d % 360) + 360) % 360;
        var sweep = Math.Abs(arc.SweepDegrees);
        var slack = tol / arc.Radius * 180.0 / Math.PI;
        return d <= sweep + slack || d >= 360 - slack;
    }
}
