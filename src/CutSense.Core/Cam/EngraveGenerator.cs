// WHAT: Toolpath generator of the Engrave MOP (cam-operations-2d.md, Engrave): the tool centre
// follows the source shapes exactly, without offset, in depth passes down to the Target Depth.
// HOW: A flat shape (all points at one Z, normally 0) is cut at Z = pass depth + that Z, one pass
// per depth level. A 3D shape (points at different Z) is followed once through its own Z values;
// Target Depth does not apply to it. Shapes keep their point order (closed ones are not rotated, open
// ones are not reversed); only the order between shapes follows the Optimisation Mode.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class EngraveGenerator
{
    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools, double tolerance = 0.001)
    {
        var path = new Toolpath();
        var shapes = SourceShapes.Collect(drawing, ctx.Mop, path.Warnings, tolerance);
        if (shapes.Count == 0) return path;
        if (ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None)
            shapes = NearestOrder.Sort(shapes, s => s.Points[0].Position, s => s.Points[^1].Position, ctx.Mop.StartPoint);

        var surface = ctx.GetDouble(MopProp.StockSurface);
        var levels = DepthLevels.Compute(surface, ctx.GetDouble(MopProp.TargetDepth),
            ctx.GetDouble(MopProp.DepthIncrement), ctx.GetDouble(MopProp.FinalDepthIncrement), path.Warnings);
        var w = new PathWriter(path, ctx.GetDouble(MopProp.ClearancePlane),
            ctx.GetDouble(MopProp.MaxCrossoverDistance) * ctx.ResolveTool(tools).Diameter);

        foreach (var shape in shapes)
        {
            var start = shape.Points[0];
            var is3D = shape.Points.Max(p => p.Z) - shape.Points.Min(p => p.Z) > 1e-9;
            foreach (var z in is3D ? new List<double> { 0 } : levels)
            {
                var offset = is3D ? 0 : z;
                var first = new Point3(start.X, start.Y, start.Z + offset);
                w.LinkTo(first, first.Z);
                w.FollowSource(shape, offset, FeedKind.Cut);
            }
        }
        w.Retract();
        return path;
    }
}
