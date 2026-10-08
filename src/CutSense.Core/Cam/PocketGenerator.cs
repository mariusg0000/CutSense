// WHAT: Toolpath generator of the Pocket MOP (cam-operations-2d.md, Pocket): clears the inside of
// closed shapes, leaving shapes nested inside them as islands, in depth passes with a region fill
// pattern, optional finish pass around the walls and a spiral entry.
// HOW: Shapes are nested (even-odd) into regions of one outer boundary with holes. The area the tool
// centre may use is the region offset inwards by tool radius + Roughing Clearance (negative values
// overcut). With a Finish Stepover the fill area is inset further by that distance and the wall is cut
// last by a boundary pass (at every level, or only at the last level when Finish Stepover At Target
// Depth is on). Hatch fills always end with the boundary pass. Pieces are cut in the order
// RegionFill returns them; between pieces the tool crosses over at depth when the straight move stays
// inside the usable area, otherwise the usual retract rules apply. Climb milling is clockwise around
// the pocket and counter-clockwise around islands. Spiral entry works on the first (closed) piece of
// a level; a tangent entry is replaced by a spiral. Collision Detection has no effect.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class PocketGenerator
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
        var closed = sources.Where(s => s.Closed).ToList();
        if (closed.Count < sources.Count) path.Warnings.Add($"{ctx.Mop.Name}: open shapes are ignored by a pocket.");

        var style = ctx.GetEnum<RegionFillStyle>(MopProp.RegionFillStyle);
        var margin = diameter / 2 + ctx.GetDouble(MopProp.RoughingClearance);
        var finishStep = Math.Max(ctx.GetDouble(MopProp.FinishStepover), 0);
        var step = Math.Max(ctx.GetDouble(MopProp.StepOver), 0.01) * diameter;
        var hatch = style is RegionFillStyle.HorizontalHatch or RegionFillStyle.VerticalHatch;

        var plans = new List<Plan>();
        foreach (var (outer, holes) in Shapes2D.Nest(closed, tolerance))
        {
            var solids = new List<Polyline> { outer };
            solids.AddRange(holes);
            var usable = Shapes2D.Offset(solids, -margin, tolerance);
            if (usable.Count == 0)
            {
                path.Warnings.Add($"{ctx.Mop.Name}: a shape is too narrow for the tool; no pocket was made for it.");
                continue;
            }
            var fillArea = finishStep > 0 ? Shapes2D.Offset(solids, -(margin + finishStep), tolerance) : usable;
            var rough = RegionFill.Fill(fillArea, style, step, tolerance, path.Warnings);
            var wall = finishStep > 0 || hatch ? RegionFill.Boundary(usable, tolerance) : new List<FillPiece>();
            // The tester is grown by the tolerance: ring points lie on true arcs, the flattened region chords inside them.
            plans.Add(new Plan(new Shapes2D.PointTester(Shapes2D.Offset(usable, 2 * tolerance, tolerance), tolerance), rough, wall, finishStep > 0 && ctx.GetBool(MopProp.FinishStepoverAtTargetDepth)));
        }
        if (plans.Count == 0) return path;

        var surface = ctx.GetDouble(MopProp.StockSurface);
        var levels = DepthLevels.Compute(surface, ctx.GetDouble(MopProp.TargetDepth),
            ctx.GetDouble(MopProp.DepthIncrement), ctx.GetDouble(MopProp.FinalDepthIncrement), path.Warnings);
        var leadIn = LeadSettings.ReadIn(ctx);
        if (leadIn.Type == LeadMoveType.Tangent)
        {
            path.Warnings.Add("Lead In: a tangent entry is not supported by a pocket; a spiral entry is used.");
            leadIn = leadIn with { Type = LeadMoveType.Spiral };
        }
        var leadOut = LeadSettings.ReadOut(ctx);
        if (leadOut.Type == LeadMoveType.Spiral) path.Warnings.Add("Lead Out: a spiral lead out is not supported; none is used.");
        var writer = new PathWriter(path, ctx.GetDouble(MopProp.ClearancePlane), ctx.GetDouble(MopProp.MaxCrossoverDistance) * diameter);
        var job = new Job(writer, levels, surface, ctx.GetEnum<MillingDirection>(MopProp.MillingDirection), leadIn, leadOut, path.Warnings);

        if (ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None)
            plans = Order(plans, ctx.Mop.StartPoint);

        if (ctx.GetEnum<CutOrdering>(MopProp.CutOrdering) == CutOrdering.DepthFirst)
        {
            foreach (var plan in plans)
                for (var l = 0; l < levels.Count; l++) CutLevel(job, plan, l);
        }
        else
        {
            for (var l = 0; l < levels.Count; l++)
                foreach (var plan in plans) CutLevel(job, plan, l);
        }
        writer.Retract();
        return path;
    }

    private sealed record Plan(Shapes2D.PointTester Usable, List<FillPiece> Rough, List<FillPiece> Wall, bool WallAtTargetOnly)
    {
        public Point3 Start => (Rough.Count > 0 ? Rough[0] : Wall[0]).Path.Points[0].Position;
    }

    private sealed record Job(PathWriter Writer, List<double> Levels, double Surface, MillingDirection Direction,
        LeadSettings LeadIn, LeadSettings LeadOut, List<string> Warnings);

    private static void CutLevel(Job job, Plan plan, int level)
    {
        var isLast = level == job.Levels.Count - 1;
        var pieces = plan.Rough.ToList();
        if (!plan.WallAtTargetOnly || isLast) pieces.AddRange(plan.Wall);
        if (pieces.Count == 0) return;

        var w = job.Writer;
        var z = job.Levels[level];
        var previousZ = level == 0 ? job.Surface : job.Levels[level - 1];
        var flipped = job.Direction == MillingDirection.Mixed && level % 2 == 1;
        var climb = job.Direction != MillingDirection.Conventional;
        var entered = false;
        var leadOutAllowed = true;
        Polyline? last = null;
        FillPiece? lastPiece = null;
        foreach (var piece in pieces)
        {
            var shape = piece.Path;
            if (shape.Closed)
            {
                shape = ProfileGenerator.Orient(shape, piece.AroundIsland == climb);
                if (flipped) shape = ProfileGenerator.Flip(shape);
                if (w.Current is { } at) shape = shape.RotateToLength(shape.Project(at, 0.001).Length);
            }
            var start = shape.Points[0].Position;
            if (!entered)
            {
                var result = LeadMoves.LeadIn(w, shape, previousZ, z, isLast, job.LeadIn, false, job.Warnings);
                if (result == LeadInResult.NeedsFlatPass) w.Follow(shape, z, FeedKind.Cut);
                leadOutAllowed = result != LeadInResult.Ramped;
                entered = true;
            }
            else
            {
                var cur = w.Current!.Value;
                if (plan.Usable.ContainsSegment(cur, start))
                {
                    if (cur.DistanceTo(new Point3(start.X, start.Y, cur.Z)) > 1e-9) w.Line(new Point3(start.X, start.Y, z), FeedKind.Stepover);
                }
                else
                {
                    w.LinkTo(start, z);
                }
                w.Follow(shape, z, FeedKind.Cut);
                leadOutAllowed = true;
            }
            (last, lastPiece) = (shape, piece);
        }
        if (leadOutAllowed && last is { Closed: true })
            LeadMoves.LeadOut(w, last, job.LeadOut, (Shapes2D.SignedArea(last) > 0) ^ lastPiece!.AroundIsland);
    }

    private static List<Plan> Order(List<Plan> plans, Point3? start)
    {
        var rest = plans.ToList();
        var ordered = new List<Plan>();
        var at = start ?? rest[0].Start;
        while (rest.Count > 0)
        {
            var next = rest.MinBy(p => p.Start.DistanceTo(at))!;
            rest.Remove(next);
            ordered.Add(next);
            at = next.Start;
        }
        return ordered;
    }
}
