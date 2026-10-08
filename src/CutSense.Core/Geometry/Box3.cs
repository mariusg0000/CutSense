// WHAT: Axis-aligned 3D bounding box ("extremas" of the utilities: Min, Max, Width, Height, Depth).
// HOW: An empty box has Min = +infinity and Max = -infinity, so Include works without special cases.
namespace CutSense.Core.Geometry;

public readonly record struct Box3(Point3 Min, Point3 Max)
{
    public static readonly Box3 Empty = new(
        new Point3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity),
        new Point3(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity));

    public bool IsEmpty => Min.X > Max.X;

    public double Width => Max.X - Min.X;
    public double Height => Max.Y - Min.Y;
    public double Depth => Max.Z - Min.Z;

    public Point3 Center => new((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2, (Min.Z + Max.Z) / 2);

    public Box3 Include(Point3 p) => new(
        new Point3(Math.Min(Min.X, p.X), Math.Min(Min.Y, p.Y), Math.Min(Min.Z, p.Z)),
        new Point3(Math.Max(Max.X, p.X), Math.Max(Max.Y, p.Y), Math.Max(Max.Z, p.Z)));

    public Box3 Union(Box3 o) => o.IsEmpty ? this : IsEmpty ? o : Include(o.Min).Include(o.Max);

    public static Box3 FromPoints(IEnumerable<Point3> points) =>
        points.Aggregate(Empty, (box, p) => box.Include(p));
}
