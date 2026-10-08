// WHAT: Circular arc in the XY plane (the Arc entity data: Center, Radius, Start angle, Sweep) and
// the conversion to and from polyline bulge segments. A full circle is an arc with Sweep 360.
// HOW: Angles in degrees, 0 along +X, positive counter-clockwise. Bulge = tan(sweep / 4)
// (product-overview conventions): positive bulge runs counter-clockwise from start to end.
namespace CutSense.Core.Geometry;

public readonly record struct Arc(Point3 Center, double Radius, double StartDegrees, double SweepDegrees)
{
    public Point3 StartPoint => PointAt(StartDegrees);
    public Point3 EndPoint => PointAt(StartDegrees + SweepDegrees);

    public double Length => Radius * Math.Abs(SweepDegrees) * Math.PI / 180.0;

    public double Bulge => Math.Tan(SweepDegrees * Math.PI / 180.0 / 4.0);

    public Point3 PointAt(double degrees)
    {
        var r = degrees * Math.PI / 180.0;
        return new Point3(Center.X + Radius * Math.Cos(r), Center.Y + Radius * Math.Sin(r), Center.Z);
    }

    /// <summary>Arc through p1 and p2 with the given non-zero bulge; z is taken from p1.</summary>
    public static Arc FromBulge(Point3 p1, Point3 p2, double bulge)
    {
        var dx = p2.X - p1.X;
        var dy = p2.Y - p1.Y;
        var chord = Math.Sqrt(dx * dx + dy * dy);
        var sweep = 4.0 * Math.Atan(bulge);
        var radius = chord / (2.0 * Math.Sin(Math.Abs(sweep) / 2.0));
        // Centre lies on the chord's perpendicular bisector, left of travel for 0 < bulge < 1.
        var offset = chord / 2.0 * (1.0 - bulge * bulge) / (2.0 * bulge);
        var center = new Point3(
            (p1.X + p2.X) / 2.0 - dy / chord * offset,
            (p1.Y + p2.Y) / 2.0 + dx / chord * offset,
            p1.Z);
        var start = Math.Atan2(p1.Y - center.Y, p1.X - center.X) * 180.0 / Math.PI;
        return new Arc(center, radius, start, sweep * 180.0 / Math.PI);
    }

    /// <summary>True extent of the arc: end points plus every axis extreme inside the sweep.</summary>
    public Box3 Extents()
    {
        var box = Box3.Empty.Include(StartPoint).Include(EndPoint);
        var from = Math.Min(StartDegrees, StartDegrees + SweepDegrees);
        var to = Math.Max(StartDegrees, StartDegrees + SweepDegrees);
        for (var q = Math.Ceiling(from / 90.0) * 90.0; q <= to; q += 90.0)
            box = box.Include(PointAt(q));
        return box;
    }

    /// <summary>Points along the arc with at most `tolerance` chord error, both ends included.</summary>
    public IReadOnlyList<Point3> Flatten(double tolerance)
    {
        var maxStep = Radius > tolerance ? 2.0 * Math.Acos(1.0 - tolerance / Radius) : Math.PI / 2.0;
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(SweepDegrees) * Math.PI / 180.0 / maxStep));
        var points = new List<Point3>(steps + 1);
        for (var i = 0; i <= steps; i++)
            points.Add(PointAt(StartDegrees + SweepDegrees * i / steps));
        return points;
    }
}
