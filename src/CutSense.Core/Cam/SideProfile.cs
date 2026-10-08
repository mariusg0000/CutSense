// WHAT: Side profile of a Profile MOP (cam-toolpath-features.md): the extra offset of the cut contour at a depth
// below the stock surface for Slope, Convex Radius and Concave Radius methods.
// HOW: The offset is added to the tool-centre offset of both inside and outside profiles, so a positive value
// widens an outside shape and narrows an inside one with depth (the mirrored effect). Radii end at their
// radius depth, the side is vertical below it. A negative value gives the opposite effect.
namespace CutSense.Core.Cam;

public enum SideProfileMethod { None, Slope, ConvexRadius, ConcaveRadius }

public static class SideProfile
{
    public static double Offset(SideProfileMethod method, double value, double depth)
    {
        if (depth <= 0 || value == 0) return 0;
        var r = Math.Abs(value);
        var d = Math.Min(depth, r);
        var f = method switch
        {
            SideProfileMethod.Slope => depth * Math.Tan(r * Math.PI / 180),
            SideProfileMethod.ConvexRadius => r - Math.Sqrt(r * r - d * d),
            SideProfileMethod.ConcaveRadius => Math.Sqrt(r * r - (r - d) * (r - d)),
            _ => 0,
        };
        return Math.Sign(value) * f;
    }
}
