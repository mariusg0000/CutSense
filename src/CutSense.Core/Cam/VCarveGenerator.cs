// WHAT: Toolpath generator of the V-Carve MOP (cam-operations-vcarve.md): the tip of a V cutter
// follows the medial axis of the closed source shapes at depth R / tan(A/2), with optional depth
// passes and female/male inlay. VCarveMode Simple limits depth by the optional Target Depth and the cutter reach
// (D/2 / tan(A/2), with a warning); Advanced cuts the outline inset by d*tan(A/2) at Target Depth d,
// uses the skeleton depth where strokes are thinner, rises along corner branches to the outline and
// leaves the inset region as the flat area for a separate flat end mill.
// HOW: Overlapping sources are merged as regions (holes kept). Male inlay carves the band between
// the shape and the shape grown by Inlay Margin. The Skeleton gives nodes (X, Y, R); each connected
// part is walked from a surface end (R = 0) or, for a loop, its shallowest node: unvisited edges
// are taken, and at a dead end the walk retraces its steps to the nearest junction with unvisited
// edges, so a tree is one chain. A pass limits depth to a cap (segments crossing the cap are split);
// passes repeat the whole path. Where R exceeds the limit radius the path runs flat at the limit:
// those flat areas are cleared by pocket-like rings of the Flat Clearing Tool (a flat end mill from
// the library), which go into Toolpath.FollowUp at the flat depth, inset by that tool's radius;
// Female inlay without it is a warning. Errors (wrong tool profile or angle) are Warnings that start with "Error:".
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class VCarveGenerator
{
    private const double Eps = 1e-9;

    private sealed record Plan(List<Polyline> Region, Skeleton Skeleton, double TanHalf, double Limit, bool Advanced);

    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools)
    {
        var path = new Toolpath();
        if (Prepare(drawing, ctx, tools, path) is not { } plan) return path;
        var surface = ctx.GetDouble(MopProp.StockSurface);
        var tolerance = ctx.GetDouble(MopProp.Tolerance);
        var diameter = ctx.ResolveTool(tools).Diameter;
        var w = new PathWriter(path, ctx.GetDouble(MopProp.ClearancePlane), ctx.GetDouble(MopProp.MaxCrossoverDistance) * diameter);

        var tours = Tours(plan.Skeleton);
        if (ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None)
            tours = NearestOrder.Sort(tours, t => At(plan.Skeleton, t[0]), t => At(plan.Skeleton, t[^1]), ctx.Mop.StartPoint);

        var maxDepth = Math.Min(plan.Limit, plan.Skeleton.Nodes.Max(n => n.R) / plan.TanHalf);
        var increment = ctx.GetDouble(MopProp.DepthIncrement);
        var caps = new List<double>();
        if (increment > 0)
            for (var k = 1; k * increment < maxDepth - Eps; k++) caps.Add(k * increment);
        caps.Add(maxDepth);

        foreach (var cap in caps)
        {
            if (plan.Advanced) CarveOutline(w, plan, cap, surface, tolerance);
            foreach (var tour in tours) Carve(w, plan, tour, cap, surface);
        }

        w.Retract();
        var flat = FlatRegion(plan, tolerance);
        var flatTool = ctx.ResolveTool(tools, MopProp.FlatClearingTool);
        if (flatTool.Entry is null && ctx.GetEnum<InlayMode>(MopProp.InlayMode) == InlayMode.Female)
            path.Warnings.Add($"{ctx.Mop.Name}: a Female inlay needs a Flat Clearing Tool for its floor.");
        else if (flatTool.Entry is null && !plan.Advanced && flat.Count > 0 && ctx.GetEnum<InlayMode>(MopProp.InlayMode) == InlayMode.None)
            path.Warnings.Add($"{ctx.Mop.Name}: the V cutter leaves a flat floor at the depth limit; set a Flat Clearing Tool to clear it.");
        else if (flatTool.Entry is { } entry && flat.Count > 0)
        {
            // Simple mode has no outline pass of its own; the flat tool needs the sloped walls cut down to the floor first.
            if (!plan.Advanced) CarveOutline(w, plan, plan.Limit, surface, tolerance);
            w.Retract();
            ClearFlat(path, ctx, plan, entry, surface, tolerance);
        }
        path.Info.Add($"Depth {maxDepth:0.###}; toolpath length {path.CutLength:0.###}.");
        return path;
    }

    /// <summary>The flat areas (regions where the cutter is deeper than the limit allows) for the "Flat Areas to Geometry" command.</summary>
    public static List<Polyline> FlatAreas(Drawing drawing, MopContext ctx, ToolLibrary? tools)
    {
        var scratch = new Toolpath();
        return Prepare(drawing, ctx, tools, scratch) is { } plan ? FlatRegion(plan, ctx.GetDouble(MopProp.Tolerance)) : new List<Polyline>();
    }

    // ------------------------------------------------------------------ planning

    private static Plan? Prepare(Drawing drawing, MopContext ctx, ToolLibrary? tools, Toolpath path)
    {
        var tool = ctx.ResolveTool(tools);
        var angle = tool.Entry?.VeeAngle ?? 0;
        if (tool.Profile != ToolProfile.VCutter)
        {
            path.Warnings.Add($"Error: {ctx.Mop.Name} needs a tool with the V-Cutter profile.");
            return null;
        }
        if (angle <= 0 || angle >= 180)
        {
            path.Warnings.Add($"Error: {ctx.Mop.Name}: the tool Vee Angle {angle} must be above 0 and below 180 degrees.");
            return null;
        }
        var tolerance = ctx.GetDouble(MopProp.Tolerance);
        var sources = SourceShapes.Collect(drawing, ctx.Mop, path.Warnings, tolerance);
        var closed = sources.Where(s => s.Closed).ToList();
        if (closed.Count < sources.Count) path.Warnings.Add($"{ctx.Mop.Name}: open shapes are ignored by a V-carve.");
        if (closed.Count == 0) return null;

        var tanHalf = Math.Tan(angle * Math.PI / 360);
        var surface = ctx.GetDouble(MopProp.StockSurface);
        var simple = ctx.GetEnum<VCarveMode>(MopProp.VCarveMode) == VCarveMode.Simple;
        var limit = surface - ctx.GetDouble(MopProp.TargetDepth);
        var region = Shapes2D.UnionRegions(closed, tolerance);
        var inlay = ctx.GetEnum<InlayMode>(MopProp.InlayMode);
        if (simple && inlay == InlayMode.None && limit <= 0) limit = double.PositiveInfinity;   // a simple V-carve is limited by Target Depth only when it is below the surface, else by the cutter reach
        var advanced = !simple;
        if (inlay == InlayMode.Male)
        {
            var margin = ctx.GetDouble(MopProp.InlayMargin);
            limit -= ctx.GetDouble(MopProp.InlayGap);
            region = Shapes2D.DifferenceRegions(Shapes2D.Offset(region, margin, tolerance), region, tolerance);
            if (margin / 2 < limit * tanHalf - Eps)
                path.Warnings.Add($"{ctx.Mop.Name}: Inlay Margin {margin} is too small for the depth {limit:0.###}; the groove reaches {margin / 2 / tanHalf:0.###} at most.");
        }
        var skeleton = SkeletonBuilder.Compute(region, tolerance);
        if (skeleton.Nodes.Count == 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: no skeleton could be made from the source shapes.");
            return null;
        }
        if (tool.Diameter > 0 && tool.Diameter / 2 / tanHalf < limit - Eps)
        {
            limit = tool.Diameter / 2 / tanHalf;
            var message = $"The cutter limits the depth to {limit:0.###}.";
            if (simple && skeleton.Nodes.Max(n => n.R) > tool.Diameter / 2 + Eps)
                path.Warnings.Add($"{ctx.Mop.Name}: {message} Wider strokes are left flat; use a larger cutter.");
            else
                path.Info.Add(message);
        }
        if (limit <= 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: the depth limit is not below the Stock Surface; no toolpath was created.");
            return null;
        }
        return new Plan(region, skeleton, tanHalf, limit, advanced);
    }

    /// <summary>The region inset by the radius the cutter cuts at the depth limit; empty when no skeleton node is wider.</summary>
    private static List<Polyline> FlatRegion(Plan plan, double tolerance)
    {
        var limitRadius = plan.Limit * plan.TanHalf;
        if (plan.Skeleton.Nodes.All(n => n.R <= limitRadius + Eps)) return new List<Polyline>();
        return Shapes2D.Offset(plan.Region, -limitRadius, tolerance);
    }

    // ------------------------------------------------------------------ walking the skeleton

    private static Point3 At(Skeleton s, int node) => new(s.Nodes[node].X, s.Nodes[node].Y, 0);

    /// <summary>One node sequence per connected part of the skeleton, retracing branches instead of lifting.</summary>
    private static List<List<int>> Tours(Skeleton s)
    {
        var adjacent = Enumerable.Range(0, s.Nodes.Count).Select(_ => new List<(int To, int Edge)>()).ToList();
        for (var e = 0; e < s.Edges.Count; e++)
        {
            adjacent[s.Edges[e].A].Add((s.Edges[e].B, e));
            adjacent[s.Edges[e].B].Add((s.Edges[e].A, e));
        }
        var seen = new bool[s.Nodes.Count];
        var usedEdge = new bool[s.Edges.Count];
        var tours = new List<List<int>>();
        for (var first = 0; first < s.Nodes.Count; first++)
        {
            if (seen[first]) continue;
            var component = new List<int>();
            var queue = new Stack<int>(new[] { first });
            seen[first] = true;
            while (queue.Count > 0)
            {
                var n = queue.Pop();
                component.Add(n);
                foreach (var (to, _) in adjacent[n])
                    if (!seen[to]) { seen[to] = true; queue.Push(to); }
            }
            var start = component.OrderBy(n => adjacent[n].Count == 1 ? 0 : 1).ThenBy(n => s.Nodes[n].R).First();
            tours.Add(Walk(start, adjacent, usedEdge, component.Sum(n => adjacent[n].Count) / 2));
        }
        return tours;
    }

    private static List<int> Walk(int start, List<List<(int To, int Edge)>> adjacent, bool[] usedEdge, int edgeCount)
    {
        var walk = new List<int> { start };
        var trail = new Stack<int>();
        var current = start;
        var remaining = edgeCount;
        while (remaining > 0)
        {
            var next = adjacent[current].Where(a => !usedEdge[a.Edge]).Select(a => ((int To, int Edge)?)a).FirstOrDefault();
            if (next is { } step)
            {
                usedEdge[step.Edge] = true;
                remaining--;
                trail.Push(current);
                current = step.To;
                walk.Add(current);
                continue;
            }
            current = trail.Pop();                                  // retrace the way back
            walk.Add(current);
        }
        return walk;
    }

    // ------------------------------------------------------------------ cutting

    private sealed record Tip(double X, double Y, double Depth);

    /// <summary>Cuts one tour with the depth capped at `cap` (segments crossing the cap are split).</summary>
    private static void Carve(PathWriter w, Plan plan, List<int> tour, double cap, double surface)
    {
        var c = Math.Min(plan.Limit, cap);
        var tips = new List<Tip>();
        var previous = plan.Skeleton.Nodes[tour[0]];
        foreach (var n in tour)
        {
            var node = plan.Skeleton.Nodes[n];
            var (raw0, raw1) = (previous.R / plan.TanHalf, node.R / plan.TanHalf);
            if (tips.Count > 0 && (raw0 - c) * (raw1 - c) < 0)
            {
                var t = (c - raw0) / (raw1 - raw0);
                tips.Add(new Tip(previous.X + (node.X - previous.X) * t, previous.Y + (node.Y - previous.Y) * t, c));
            }
            tips.Add(new Tip(node.X, node.Y, Math.Min(raw1, c)));
            previous = node;
        }
        // Advanced: the outline ring already cuts where the tip is at the cap; keep only the rising and narrow parts.
        var from = 0;
        for (var i = 1; i <= tips.Count; i++)
        {
            var dropped = i < tips.Count && plan.Advanced && tips[i].Depth >= c - Eps && tips[i - 1].Depth >= c - Eps;
            if (i < tips.Count && !dropped) continue;
            if (i - from > 1 || !plan.Advanced) CutTips(w, tips.GetRange(from, i - from), surface);
            from = i;
        }
    }

    private static void CutTips(PathWriter w, List<Tip> tips, double surface)
    {
        var start = new Point3(tips[0].X, tips[0].Y, surface - tips[0].Depth);
        w.LinkTo(start, start.Z);
        for (var i = 1; i < tips.Count; i++)
            w.Line(new Point3(tips[i].X, tips[i].Y, surface - tips[i].Depth), FeedKind.Cut);
    }

    /// <summary>Advanced: the tip runs around the outline inset by depth * tan(A/2), so the cut's top edge is the outline.</summary>
    private static void CarveOutline(PathWriter w, Plan plan, double cap, double surface, double tolerance)
    {
        var depth = Math.Min(plan.Limit, cap);
        foreach (var ring in Shapes2D.Offset(plan.Region, -depth * plan.TanHalf, tolerance))
        {
            var shape = ring;
            if (w.Current is { } at && shape.Closed) shape = shape.RotateToLength(shape.Project(at, tolerance).Length);
            w.LinkTo(shape.Points[0].Position, surface - depth);
            w.Follow(shape, surface - depth, FeedKind.Cut);
        }
    }

    /// <summary>
    /// Clears the flat floor in levels of FlatClearingDepthIncrement (0: one pass at the floor). At level c the V pass has left
    /// the region inset by (2*limit - c)*tan(A/2); an empty remainder skips the level, so every island starts at its own height.
    /// The tool centres stay clear of the sloped wall (inset c*tan(A/2) + r) and inside the remaining material widened by r.
    /// </summary>
    private static void ClearFlat(Toolpath path, MopContext ctx, Plan plan, Tool tool, double surface, double tolerance)
    {
        if (tool.Profile == ToolProfile.VCutter || tool.Profile == ToolProfile.Lathe)
        {
            path.Warnings.Add($"Error: {ctx.Mop.Name}: the Flat Clearing Tool must be a flat tool, not a {tool.Profile}.");
            return;
        }
        var radius = tool.Diameter / 2;
        var floor = Shapes2D.Offset(plan.Region, -(plan.Limit * plan.TanHalf + radius), tolerance);
        if (floor.Count == 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: the Flat Clearing Tool is too wide for the flat area; it is not cleared.");
            return;
        }
        var follow = new Toolpath();
        var w = new PathWriter(follow, ctx.GetDouble(MopProp.ClearancePlane), ctx.GetDouble(MopProp.MaxCrossoverDistance) * tool.Diameter);
        var step = Math.Max(ctx.GetDouble(MopProp.FlatClearingStepOver), 0.05) * tool.Diameter;
        var increment = ctx.GetDouble(MopProp.FlatClearingDepthIncrement);
        var levels = new List<double>();
        if (increment > 0)
            for (var k = 1; k * increment < plan.Limit - Eps; k++) levels.Add(k * increment);
        levels.Add(plan.Limit);

        var first = true;
        foreach (var c in levels)
        {
            var remaining = Shapes2D.Offset(plan.Region, -(2 * plan.Limit - c) * plan.TanHalf, tolerance);
            if (remaining.Count == 0) continue;
            var area = Shapes2D.Offset(plan.Region, -(c * plan.TanHalf + radius), tolerance);
            area = Shapes2D.IntersectRegions(area, Shapes2D.Offset(remaining, radius, tolerance), tolerance);
            if (area.Count == 0) continue;
            var z = surface - c;
            var tester = new Shapes2D.PointTester(Shapes2D.Offset(area, 2 * tolerance, tolerance), tolerance);
            foreach (var piece in RegionFill.Fill(area, RegionFillStyle.OutsideOffsets, step, tolerance))
            {
                var shape = piece.Path;
                if (w.Current is { } at && shape.Closed) shape = shape.RotateToLength(shape.Project(at, tolerance).Length);
                var start = shape.Points[0].Position;
                if (first || !tester.ContainsSegment(w.Current!.Value, start)) w.LinkTo(start, z);
                else if (w.Current!.Value.DistanceTo(new Point3(start.X, start.Y, w.Current.Value.Z)) > 1e-9)
                    w.Line(new Point3(start.X, start.Y, z), FeedKind.Stepover);
                first = false;
                w.Follow(shape, z, FeedKind.Cut);
            }
        }
        w.Retract();
        path.FollowUp = follow;
        path.FollowUpTool = tool.Index;
    }
}
