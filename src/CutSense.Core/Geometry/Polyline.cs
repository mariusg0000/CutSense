// WHAT: Polyline of straight and circular-arc segments (the Polyline entity data). Points carry
// X, Y, Z and the bulge of the segment that starts at the point.
// HOW: A closed polyline has one extra segment from the last point to the first; the Closed flag is
// authoritative (equal first and last points do not close it). Arcs are planar (XY); Z is
// interpolated linearly along a segment.
namespace CutSense.Core.Geometry;

public readonly record struct PolyPoint(double X, double Y, double Z = 0, double Bulge = 0)
{
    public Point3 Position => new(X, Y, Z);
}

public readonly record struct Segment(Point3 Start, Point3 End, double Bulge)
{
    public bool IsArc => Bulge != 0;

    public Arc ToArc() => Arc.FromBulge(Start, End, Bulge);

    public double Length => IsArc ? ToArc().Length : Start.DistanceTo(End);

    /// <summary>Unit direction of travel at the start of the segment.</summary>
    public (double X, double Y) StartTangent => TangentAt(IsArc ? ToArc().StartDegrees : 0);

    /// <summary>Unit direction of travel at the end of the segment.</summary>
    public (double X, double Y) EndTangent => TangentAt(IsArc ? ToArc().StartDegrees + ToArc().SweepDegrees : 0);

    private (double X, double Y) TangentAt(double arcDegrees)
    {
        if (!IsArc)
        {
            var (dx, dy) = (End.X - Start.X, End.Y - Start.Y);
            var len = Math.Sqrt(dx * dx + dy * dy);
            return (dx / len, dy / len);
        }
        var r = arcDegrees * Math.PI / 180.0;
        return Bulge > 0 ? (-Math.Sin(r), Math.Cos(r)) : (Math.Sin(r), -Math.Cos(r));
    }
}

public sealed class Polyline
{
    public List<PolyPoint> Points { get; } = new();
    public bool Closed { get; set; }

    public int SegmentCount => Points.Count < 2 ? 0 : Closed ? Points.Count : Points.Count - 1;

    public Segment GetSegment(int index)
    {
        var a = Points[index];
        var b = Points[(index + 1) % Points.Count];
        return new Segment(a.Position, b.Position, a.Bulge);
    }

    public IEnumerable<Segment> Segments => Enumerable.Range(0, SegmentCount).Select(GetSegment);

    public double Length => Segments.Sum(s => s.Length);

    /// <summary>Points along the outline, arcs flattened within `tolerance`; closed outlines repeat the first point.</summary>
    public IReadOnlyList<Point3> Flatten(double tolerance)
    {
        var result = new List<Point3>();
        foreach (var s in Segments)
        {
            var pts = s.IsArc ? s.ToArc().Flatten(tolerance) : new[] { s.Start, s.End };
            result.AddRange(result.Count == 0 ? pts : pts.Skip(1));
        }
        if (result.Count == 0 && Points.Count == 1) result.Add(Points[0].Position);
        return result;
    }

    /// <summary>True extent including the bulge of arc segments.</summary>
    public Box3 Extents()
    {
        var box = Box3.FromPoints(Points.Select(p => p.Position));
        foreach (var s in Segments.Where(s => s.IsArc))
            box = box.Union(s.ToArc().Extents());
        return box;
    }

    /// <summary>
    /// Splits the outline at `length` along the path (a closing segment counts) into two open
    /// polylines; the tail is a single point when `length` reaches the end.
    /// </summary>
    public (Polyline Head, Polyline Tail) SplitAt(double length)
    {
        var head = new Polyline();
        var tail = new Polyline();
        var done = 0.0;
        var split = false;
        var segments = Segments.ToList();
        foreach (var s in segments)
        {
            var len = s.Length;
            var target = split ? tail : head;
            if (!split && done + len > length + 1e-12)
            {
                var f = Math.Clamp((length - done) / len, 0, 1);
                var start = new PolyPoint(s.Start.X, s.Start.Y, s.Start.Z, s.Bulge);
                if (f <= 1e-9)
                {
                    head.Points.Add(start with { Bulge = 0 });
                    tail.Points.Add(start);
                }
                else
                {
                    var z = s.Start.Z + (s.End.Z - s.Start.Z) * f;
                    double b1 = 0, b2 = 0;
                    Point3 x;
                    if (s.IsArc)
                    {
                        var arc = s.ToArc();
                        b1 = Math.Tan(f * 4 * Math.Atan(s.Bulge) / 4);
                        b2 = Math.Tan((1 - f) * 4 * Math.Atan(s.Bulge) / 4);
                        var p = arc.PointAt(arc.StartDegrees + f * arc.SweepDegrees);
                        x = new Point3(p.X, p.Y, z);
                    }
                    else
                    {
                        x = new Point3(s.Start.X + (s.End.X - s.Start.X) * f, s.Start.Y + (s.End.Y - s.Start.Y) * f, z);
                    }
                    head.Points.Add(start with { Bulge = b1 });
                    head.Points.Add(new PolyPoint(x.X, x.Y, x.Z));
                    tail.Points.Add(new PolyPoint(x.X, x.Y, x.Z, b2));
                }
                split = true;
            }
            else
            {
                target.Points.Add(new PolyPoint(s.Start.X, s.Start.Y, s.Start.Z, s.Bulge));
            }
            done += len;
        }
        var last = segments.Count > 0 ? segments[^1].End : Points[0].Position;
        var endPoint = new PolyPoint(last.X, last.Y, last.Z);
        tail.Points.Add(endPoint);
        if (!split) head.Points.Add(endPoint);
        return (head, tail);
    }

    /// <summary>
    /// Nearest point of the outline to `p` in XY: its distance along the path from the first point
    /// (arcs measured on the true arc) and the XY distance to it.
    /// </summary>
    public (double Length, double Distance) Project(Point3 p, double tolerance)
    {
        var best = (Length: 0.0, Distance: double.MaxValue);
        var before = 0.0;
        foreach (var s in Segments)
        {
            var pts = s.IsArc ? s.ToArc().Flatten(tolerance) : new[] { s.Start, s.End };
            var chordTotal = 0.0;
            for (var i = 1; i < pts.Count; i++) chordTotal += pts[i - 1].DistanceTo(pts[i]);
            var accumulated = 0.0;
            for (var i = 1; i < pts.Count; i++)
            {
                var (a, b) = (pts[i - 1], pts[i]);
                var (dx, dy) = (b.X - a.X, b.Y - a.Y);
                var chord = Math.Sqrt(dx * dx + dy * dy);
                var t = chord > 0 ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (chord * chord), 0, 1) : 0;
                var d = Math.Sqrt(Math.Pow(p.X - (a.X + dx * t), 2) + Math.Pow(p.Y - (a.Y + dy * t), 2));
                if (d < best.Distance)
                    best = (before + (chordTotal > 0 ? s.Length * (accumulated + t * chord) / chordTotal : 0), d);
                accumulated += chord;
            }
            before += s.Length;
        }
        return best;
    }

    /// <summary>A closed outline restarted at `length` along its path.</summary>
    public Polyline RotateToLength(double length)
    {
        var (head, tail) = SplitAt(length);
        var result = new Polyline { Closed = true };
        result.Points.AddRange(tail.Points.Take(tail.Points.Count - 1));
        result.Points.AddRange(head.Points.Take(head.Points.Count - 1));
        if (tail.Points.Count == 1 || head.Points.Count == 1) return this;
        return result;
    }
}
