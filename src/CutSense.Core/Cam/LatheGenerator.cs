// WHAT: Toolpath generator of the Lathe MOP (cam-operations-lathe.md): profile turning, roughing
// passes at each Depth Increment followed by one cut that follows the profile, or that cut alone.
// HOW: The profile is drawn as seen from the lathe front (turning radius along -Y from the Machining
// Origin, turning Z along +X). Moves stay in drawing coordinates (Z = 0) so the viewport shows them
// on the profile; the post processor converts them to lathe X and Z. Stock Surface and Clearance Plane
// are radii. Roughing Clearance raises the profile radially; arcs are flattened into lines.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class LatheGenerator
{
    private const double Eps = 1e-9;

    public static Toolpath Generate(Drawing drawing, MopContext ctx, double tolerance = 0.001)
    {
        var path = new Toolpath();
        if (ctx.GetString(MopProp.WorkPlane) != "XZ")
            path.Warnings.Add($"{ctx.Mop.Name}: Work Plane should be XZ for a lathe operation.");
        var shapes = SourceShapes.Collect(drawing, ctx.Mop, path.Warnings, tolerance);
        if (shapes.Count == 0) return path;

        var origin = ctx.Part.MachiningOrigin ?? ctx.Machining.MachiningOrigin;
        var right = ctx.GetEnum<LatheCutDirection>(MopProp.LatheCutDirection) == LatheCutDirection.RightHand;
        var clearance = ctx.GetDouble(MopProp.ClearancePlane);
        var surface = ctx.GetDouble(MopProp.StockSurface);
        var increment = ctx.GetDouble(MopProp.DepthIncrement);
        var left = ctx.GetDouble(MopProp.RoughingClearance);
        var roughing = ctx.GetEnum<RoughingFinishing>(MopProp.RoughingFinishing) == RoughingFinishing.Roughing;
        var (leadIn, leadOut) = (ctx.GetDouble(MopProp.LatheLeadInLength), ctx.GetDouble(MopProp.LatheLeadOutLength));
        if (clearance <= surface) path.Warnings.Add($"{ctx.Mop.Name}: Clearance Plane {clearance} is not above the Stock Surface {surface}.");
        if (roughing && increment <= 0) path.Warnings.Add($"{ctx.Mop.Name}: Depth Increment is 0; only the following cut is made.");

        var step = right ? -1 : 1;
        var w = new PathWriter(path, 0, 0);
        Point3 At(double a, double r) => new(a, origin.Y - r, 0);
        void Retract()
        {
            if (path.Current is { } c && origin.Y - c.Y < clearance - Eps) w.Rapid(At(c.X, clearance));
        }
        void Approach(double a, double r)
        {
            Retract();
            w.Rapid(At(a, clearance));
            w.Line(At(a, r), FeedKind.Plunge);
        }

        foreach (var shape in shapes)
        {
            var pts = shape.Flatten(tolerance).Select(p => (A: p.X, R: origin.Y - p.Y + left)).ToList();
            if (pts.Count < 2) continue;
            if ((pts[0].A < pts[^1].A) == right) pts.Reverse();

            if (roughing && increment > 0)
            {
                var floor = pts.Min(p => p.R);
                for (var level = surface - increment; level > floor + Eps; level -= increment)
                    foreach (var (a0, a1) in Below(pts, level))
                    {
                        Approach(a0, level);
                        w.Line(At(a1, level), FeedKind.Cut);
                    }
            }

            var (first, last) = (pts[0], pts[^1]);
            if (leadIn > 0)
            {
                Approach(first.A - step * leadIn, first.R + leadIn);
                w.Line(At(first.A, first.R), FeedKind.LeadIn);
            }
            else Approach(first.A, first.R);
            foreach (var p in pts.Skip(1)) w.Line(At(p.A, p.R), FeedKind.Cut);
            if (leadOut > 0) w.Line(At(last.A + step * leadOut, last.R + leadOut), FeedKind.LeadOut);
            Retract();
        }
        return path;
    }

    /// <summary>The axial intervals, in profile order, where the profile radius is below `level`.</summary>
    private static List<(double From, double To)> Below(List<(double A, double R)> pts, double level)
    {
        var parts = new List<(double From, double To)>();
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var (p, q) = (pts[i], pts[i + 1]);
            var (pin, qin) = (p.R < level, q.R < level);
            if (!pin && !qin) continue;
            var cross = p.A + (q.A - p.A) * (level - p.R) / (q.R - p.R);
            var from = pin ? p.A : cross;
            var to = qin ? q.A : cross;
            if (parts.Count > 0 && Math.Abs(parts[^1].To - from) < Eps) parts[^1] = (parts[^1].From, to);
            else parts.Add((from, to));
        }
        return parts;
    }
}
