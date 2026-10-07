// WHAT: Toolpath generator of the Profile MOP (cam-operations-2d.md, Profile): cuts outside or
// inside closed shapes, or to one side of open shapes, in depth passes, with optional extra parallel
// passes (Cut Width > tool diameter), milling direction, Roughing Clearance and Cut Ordering.
// HOW: Contours are offset once in XY (tool centre path) and then replayed at every depth level.
// A closed shape is offset by tool radius + Roughing Clearance + k * stepover; Inside is negative,
// Outside positive. For open shapes Inside is the left side of the travel direction and Outside
// the right, so reversing the polyline switches the side. Extra passes are cut from the farthest to the
// wall. Lead moves are in LeadMoves, holding tabs in Tabs; Corner Overcut is not handled here.
using CamAll.Core.Geometry;
using CamAll.Core.Model;

namespace CamAll.Core.Cam;

public static class ProfileGenerator
{
    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools, double tolerance = 0.001)
    {
        var path = new Toolpath();
        var diameter = ctx.ResolveTool(tools).Diameter;
        if (diameter <= 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: the tool diameter is not set; no toolpath was created.");
            return path;
        }

        var sources = SourceShapes.Collect(drawing, ctx.Mop, path.Warnings, tolerance);
        var inside = ctx.GetEnum<InsideOutside>(MopProp.InsideOutside) == InsideOutside.Inside;
        var direction = ctx.GetEnum<MillingDirection>(MopProp.MillingDirection);
        var radius = diameter / 2;
        var stepover = Math.Max(ctx.GetDouble(MopProp.StepOver), 0.01) * diameter;
        var roughing = ctx.GetDouble(MopProp.RoughingClearance);
        var cutWidth = ctx.GetDouble(MopProp.CutWidth);
        var span = Math.Max(cutWidth - diameter, 0);
        var passes = span > 0 ? (int)Math.Ceiling(span / stepover - 1e-9) : 0;

        // Offsets from the wall outwards; the loop below cuts them farthest first, wall last.
        var offsets = Enumerable.Range(0, passes + 1).Select(i => radius + roughing + span * i / Math.Max(passes, 1)).Reverse().ToList();

        var tabs = TabSettings.Read(ctx);
        var tabTop = ctx.GetDouble(MopProp.TargetDepth) + tabs.Height;
        if (tabs.Method != TabMethod.None && tabTop >= ctx.GetDouble(MopProp.StockSurface) - 1e-9)
        {
            path.Warnings.Add("Holding tabs: the tab height reaches the stock surface; no tabs were made.");
            tabs = tabs with { Method = TabMethod.None };
        }
        var tabPoints = Tabs.Plan(sources, tabs, ctx.Mop.TabPoints, tolerance);

        var contours = new List<Contour>();
        for (var index = 0; index < sources.Count; index++)
        {
            var shape = sources[index];
            foreach (var offset in offsets)
            {
                var found = shape.Closed
                    ? Shapes2D.Offset(new[] { shape }, inside ? -offset : offset, tolerance)
                    : Shapes2D.SideOffset(shape, inside ? offset : -offset, tolerance);
                if (found.Count == 0) path.Warnings.Add($"{ctx.Mop.Name}: no toolpath for a shape at offset {offset}.");
                foreach (var f in found)
                {
                    var oriented = f.Closed ? Orient(f, direction == MillingDirection.Conventional ? inside : !inside) : f;
                    var centers = tabPoints.TryGetValue(index, out var points)
                        ? points.Select(p => oriented.Project(p, tolerance).Length).ToList()
                        : new List<double>();
                    if (oriented.Closed && centers.Count > 0)
                        (oriented, centers) = Tabs.RestartOutsideTabs(oriented, centers, tabs, diameter, path.Warnings);
                    contours.Add(new Contour(oriented, centers));
                }
            }
        }
        if (contours.Count == 0) return path;

        var surface = ctx.GetDouble(MopProp.StockSurface);
        var levels = DepthLevels.Compute(surface, ctx.GetDouble(MopProp.TargetDepth),
            ctx.GetDouble(MopProp.DepthIncrement), ctx.GetDouble(MopProp.FinalDepthIncrement), path.Warnings);
        var leadIn = LeadSettings.ReadIn(ctx);
        if (tabs.Method != TabMethod.None && leadIn.Type == LeadMoveType.Spiral)
        {
            path.Warnings.Add("Lead In: a spiral entry would cut through the holding tabs; a plunge is used.");
            leadIn = leadIn with { Type = LeadMoveType.None };
        }
        var leadOut = LeadSettings.ReadOut(ctx);
        if (leadOut.Type == LeadMoveType.Spiral) path.Warnings.Add("Lead Out: a spiral lead out is not supported; none is used.");
        var writer = new PathWriter(path, ctx.GetDouble(MopProp.ClearancePlane), ctx.GetDouble(MopProp.MaxCrossoverDistance) * diameter);

        var job = new Job(writer, levels, surface, inside, direction, leadIn, leadOut, tabs, tabTop, diameter, path.Warnings);

        if (ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None)
            contours = Order(contours, ctx.Mop.StartPoint);

        if (ctx.GetEnum<CutOrdering>(MopProp.CutOrdering) == CutOrdering.DepthFirst)
        {
            foreach (var contour in contours)
                for (var l = 0; l < levels.Count; l++) Cut(job, contour, l);
        }
        else
        {
            for (var l = 0; l < levels.Count; l++)
                foreach (var contour in contours) Cut(job, contour, l);
        }
        writer.Retract();
        return path;
    }

    private sealed record Contour(Polyline Shape, List<double> TabCenters);

    private sealed record Job(PathWriter Writer, List<double> Levels, double Surface, bool Inside,
        MillingDirection Direction, LeadSettings LeadIn, LeadSettings LeadOut, TabSettings Tabs, double TabTop,
        double ToolDiameter, List<string> Warnings);

    private static void Cut(Job job, Contour contour, int level)
    {
        var flipped = job.Direction == MillingDirection.Mixed && level % 2 == 1;
        var shape = flipped ? Flip(contour.Shape) : contour.Shape;
        // Waste side: inside the contour for Inside, outside for Outside; for open shapes the left of
        // travel for Inside and the right for Outside.
        var wasteLeft = shape.Closed ? (Shapes2D.SignedArea(shape) > 0) == job.Inside : job.Inside ^ flipped;
        var z = job.Levels[level];
        var previousZ = level == 0 ? job.Surface : job.Levels[level - 1];
        var result = LeadMoves.LeadIn(job.Writer, shape, previousZ, z, level == job.Levels.Count - 1, job.LeadIn, wasteLeft, job.Warnings);
        if (result == LeadInResult.NeedsFlatPass)
        {
            var zones = contour.TabCenters.Count > 0 && z < job.TabTop - 1e-9
                ? Tabs.Zones(shape, contour.TabCenters, job.Tabs, job.ToolDiameter, flipped, job.Warnings)
                : new List<TabZone>();
            if (zones.Count > 0) Tabs.Follow(job.Writer, shape, z, job.TabTop, zones, job.Tabs);
            else job.Writer.Follow(shape, z, FeedKind.Cut);
        }
        if (result != LeadInResult.Ramped) LeadMoves.LeadOut(job.Writer, shape, job.LeadOut, wasteLeft);
    }

    /// <summary>Same outline in the other direction, starting at the same point.</summary>
    internal static Polyline Flip(Polyline p)
    {
        var reversed = Shapes2D.Reverse(p);
        return p.Closed ? Shapes2D.SetStart(reversed, p.Points.Count - 1) : reversed;
    }

    internal static Polyline Orient(Polyline p, bool counterClockwise) =>
        (Shapes2D.SignedArea(p) > 0) == counterClockwise ? p : Flip(p);

    /// <summary>Nearest-neighbour order of the contours, beginning near the MOP's Start Point.</summary>
    private static List<Contour> Order(List<Contour> contours, Point3? start)
    {
        var rest = contours.ToList();
        var ordered = new List<Contour>();
        var at = start ?? rest[0].Shape.Points[0].Position;
        while (rest.Count > 0)
        {
            var next = rest.MinBy(c => c.Shape.Points[0].Position.DistanceTo(at))!;
            rest.Remove(next);
            ordered.Add(next);
            at = next.Shape.Points[^1].Position;
        }
        return ordered;
    }
}
