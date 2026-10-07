// WHAT: Polyline of straight and circular-arc segments (the Polyline entity data). Points carry
// X, Y, Z and the bulge of the segment that starts at the point.
// HOW: A closed polyline has one extra segment from the last point to the first; the Closed flag is
// authoritative (equal first and last points do not close it). Arcs are planar (XY); Z is
// interpolated linearly along a segment.
namespace CamAll.Core.Geometry;

public readonly record struct PolyPoint(double X, double Y, double Z = 0, double Bulge = 0)
{
    public Point3 Position => new(X, Y, Z);
}

public readonly record struct Segment(Point3 Start, Point3 End, double Bulge)
{
    public bool IsArc => Bulge != 0;

    public Arc ToArc() => Arc.FromBulge(Start, End, Bulge);

    public double Length => IsArc ? ToArc().Length : Start.DistanceTo(End);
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
}
