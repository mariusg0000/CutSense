// WHAT: Facing of a triangle towards the viewer, used to cull and shade surfaces in the viewport.
// HOW: The right-hand-rule normal of (a, b, c) is rotated into view space; its Z component (unit
// length) is 1 when the face looks straight at the viewer, negative when it faces away.
namespace CutSense.Core.Geometry;

public static class SurfaceShading
{
    /// <summary>Unit-normal Z in view space of the triangle; 0 for a degenerate triangle.</summary>
    public static double Facing(Point3 a, Point3 b, Point3 c, Matrix4 viewRotation)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z;
        double vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        var n = new Point3(uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
        var len = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
        if (len < 1e-12) return 0;
        return viewRotation.Transform(n).Z / len;
    }
}
