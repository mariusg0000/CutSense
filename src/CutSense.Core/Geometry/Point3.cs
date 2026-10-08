// WHAT: Basic 3D point/vector value type used by all geometry in CutSense.
// HOW: Plain doubles; also serves as a vector. Units are the drawing units; no unit logic here.
namespace CutSense.Core.Geometry;

public readonly record struct Point3(double X, double Y, double Z)
{
    public static readonly Point3 Origin = new(0, 0, 0);

    public static Point3 operator +(Point3 a, Point3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Point3 operator -(Point3 a, Point3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Point3 operator *(Point3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);

    public double DistanceTo(Point3 o) => Math.Sqrt(
        (X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y) + (Z - o.Z) * (Z - o.Z));
}
