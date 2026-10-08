// WHAT: Toolpath generator of the 3D Profile MOP on surface sources (cam-operations-3d.md): waterline
// roughing and finishing, horizontal and vertical Z scanlines, roughing or finishing depth strategy,
// boundary by bounding box or model footprint with a margin, gradient threshold for scanlines.
// HOW: All methods work on a top-down height grid of the meshes (HeightField) and its drop-cutter surface.
// Scanlines sample the tool-tip height along lines `StepOver` apart; Roughing repeats them at every depth
// level, cutting only where the surface lies below the previous level. Waterline Finish follows the contour
// of the tool-tip surface at each level; Waterline Rough pockets the area between the boundary and the
// contours of the flat-tool surface (RegionFill). Ball nose is honoured by Waterline Finish and scanlines;
// every other profile is cut as a flat end mill. Back face flips the triangles about the Flip Axis and
// Back Face Zero Z (z' = zero - z); Mold mirrors Z (z' = -z). The clip rectangle limits the tool-centre
// positions. Not supported yet: bull nose corner radius, boundary taper, selected-shape boundary, arc
// fitting, additive mode.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class Profile3DGenerator
{
    private const double Eps = 1e-9;

    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools)
    {
        var path = new Toolpath();
        var tool = ctx.ResolveTool(tools);
        if (tool.Diameter <= 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: the tool diameter is not set; no toolpath was created.");
            return path;
        }
        var tris = Collect(drawing, ctx.Mop, path.Warnings);
        if (ctx.GetBool(MopProp.BackFace))
        {
            var zero = ctx.GetDouble(MopProp.BackFaceZeroZ);
            var flipY = ctx.GetEnum<FlipAxis>(MopProp.FlipAxis) == FlipAxis.X;
            Point3 Back(Point3 p) => new(flipY ? p.X : -p.X, flipY ? -p.Y : p.Y, zero - p.Z);
            tris = tris.Select(t => (Back(t.A), Back(t.B), Back(t.C))).ToList();
        }
        if (ctx.GetBool(MopProp.Mold)) tris = tris.Select(t => (Neg(t.A), Neg(t.B), Neg(t.C))).ToList();
        if (tris.Count == 0) return path;

        var dia = tool.Diameter;
        var radius = dia / 2;
        var resolution = Math.Clamp(ctx.GetDouble(MopProp.Resolution), 0.02, 1);
        var minX = tris.Min(t => Math.Min(t.A.X, Math.Min(t.B.X, t.C.X)));
        var maxX = tris.Max(t => Math.Max(t.A.X, Math.Max(t.B.X, t.C.X)));
        var minY = tris.Min(t => Math.Min(t.A.Y, Math.Min(t.B.Y, t.C.Y)));
        var maxY = tris.Max(t => Math.Max(t.A.Y, Math.Max(t.B.Y, t.C.Y)));
        var cell = Math.Max(dia * resolution / 2, Math.Max(maxX - minX, maxY - minY) / 600);
        var margin = Math.Max(ctx.GetDouble(MopProp.BoundaryMargin), 0);
        var field = HeightField.Build(tris, cell, (int)Math.Ceiling((radius + margin) / cell) + 3);

        var surface = ctx.GetDouble(MopProp.StockSurface);
        var target = ctx.GetDouble(MopProp.TargetDepth);
        var increment = ctx.GetDouble(MopProp.DepthIncrement);
        var clearance = ctx.GetDouble(MopProp.RoughingClearance);
        var step = Math.Max(ctx.GetDouble(MopProp.StepOver), 0.01) * dia;
        var method = ctx.GetEnum<Profile3DMethod>(MopProp.Profile3DMethod);
        var finishing = ctx.GetEnum<RoughingFinishing>(MopProp.RoughingFinishing) == RoughingFinishing.Finishing;
        var writer = new PathWriter(path, ctx.GetDouble(MopProp.ClearancePlane), ctx.GetDouble(MopProp.MaxCrossoverDistance) * dia);
        var ball = tool.Profile == ToolProfile.BallNose;

        double cMinX = ctx.GetDouble(MopProp.ClipMinX), cMinY = ctx.GetDouble(MopProp.ClipMinY), cMaxX = ctx.GetDouble(MopProp.ClipMaxX), cMaxY = ctx.GetDouble(MopProp.ClipMaxY);
        var clip = cMinX != 0 || cMinY != 0 || cMaxX != 0 || cMaxY != 0;
        bool Inside(double x, double y) => !clip || (x >= cMinX && x <= cMaxX && y >= cMinY && y <= cMaxY);

        var levels = DepthLevels.Compute(surface, target, increment, 0, path.Warnings);
        if (method is Profile3DMethod.WaterlineRough or Profile3DMethod.WaterlineFinish)
        {
            // The rough fill region is the box grown by radius + margin; with a clip it becomes the clip rectangle.
            var e = radius + margin;
            var fillBox = clip ? (cMinX + e, cMinY + e, cMaxX - e, cMaxY - e) : (minX, minY, maxX, maxY);
            Waterline(ctx, field, writer, path, levels, Inside, radius, step, clearance, margin, ball && method == Profile3DMethod.WaterlineFinish,
                method == Profile3DMethod.WaterlineRough, fillBox);
        }
        else
        {
            if (finishing) levels = new List<double> { target };
            Scanlines(ctx, field, writer, levels, Inside, finishing, surface, target, radius, ball, step, resolution * dia, clearance, margin,
                method == Profile3DMethod.Horizontal, (minX, minY, maxX, maxY));
        }
        writer.Retract();
        return path;
    }

    private static Point3 Neg(Point3 p) => new(p.X, p.Y, -p.Z);

    private static List<(Point3 A, Point3 B, Point3 C)> Collect(Drawing drawing, Mop mop, List<string> warnings)
    {
        var tris = new List<(Point3, Point3, Point3)>();
        SourceShapes.GroupWarnings(drawing, mop, warnings);
        foreach (var id in mop.SourceIds(drawing))
        {
            var entity = drawing.FindEntity(id);
            if (entity is null) warnings.Add($"Source object {id} no longer exists.");
            else if (entity is not SurfaceEntity s) warnings.Add($"{entity.Label} is not a surface and is ignored by a 3D Profile.");
            else
                for (var i = 0; i + 2 < s.Faces.Count; i += 3)
                    tris.Add((s.Transform.Transform(s.Vertices[s.Faces[i]]), s.Transform.Transform(s.Vertices[s.Faces[i + 1]]), s.Transform.Transform(s.Vertices[s.Faces[i + 2]])));
        }
        if (tris.Count == 0) warnings.Add($"{mop.Name}: no surface sources.");
        return tris;
    }

    // ------------------------------------------------------------------ waterline

    private static void Waterline(MopContext ctx, HeightField field, PathWriter w, Toolpath path, List<double> levels, Func<double, double, bool> inside, double radius, double step,
        double clearance, double margin, bool ball, bool rough, (double MinX, double MinY, double MaxX, double MaxY) box)
    {
        var tz = field.ToolSurface(radius, ball);
        for (var j = 0; j < field.Ny; j++)
            for (var i = 0; i < field.Nx; i++)
                if (!inside(field.X(i), field.Y(j))) tz[j * field.Nx + i] = double.NaN;
        var tolerance = field.Cell / 2;
        var style = ctx.GetEnum<RegionFillStyle>(MopProp.RegionFillStyle);
        var sorted = ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None;
        foreach (var z in levels)
        {
            var loops = field.Contours(tz, z - clearance, tolerance);
            if (!rough)
            {
                if (sorted) loops = NearestOrder.Sort(loops, l => l.Points[0].Position, l => l.Points[0].Position, ctx.Mop.StartPoint);
                foreach (var loop in loops)
                {
                    w.LinkTo(loop.Points[0].Position, z);
                    w.Follow(loop, z, FeedKind.Cut);
                }
                continue;
            }
            var outer = new Polyline { Closed = true };
            double e = radius + margin;
            outer.Points.Add(new PolyPoint(box.MinX - e, box.MinY - e));
            outer.Points.Add(new PolyPoint(box.MaxX + e, box.MinY - e));
            outer.Points.Add(new PolyPoint(box.MaxX + e, box.MaxY + e));
            outer.Points.Add(new PolyPoint(box.MinX - e, box.MaxY + e));
            var region = new List<Polyline> { outer };
            region.AddRange(loops);
            foreach (var piece in RegionFill.Fill(region, style, step, tolerance, path.Warnings))
            {
                w.LinkTo(piece.Path.Points[0].Position, z);
                w.Follow(piece.Path, z, FeedKind.Cut);
            }
        }
    }

    // ------------------------------------------------------------------ scanlines

    private sealed record Line(double V, double[] U, double[] Base);

    private static void Scanlines(MopContext ctx, HeightField field, PathWriter w, List<double> levels, Func<double, double, bool> inside, bool finishing, double surface, double target,
        double radius, bool ball, double step, double sampleStep, double clearance, double margin, bool horizontal,
        (double MinX, double MinY, double MaxX, double MaxY) box)
    {
        var corner = ctx.GetEnum<StartCorner>(MopProp.StartCorner);
        var threshold = ctx.GetDouble(MopProp.ScanlineGradientThreshold);
        var maxSlope = threshold >= 90 ? double.PositiveInfinity : Math.Tan(Math.Max(threshold, 0) * Math.PI / 180);
        var outline = ctx.GetEnum<BoundaryMethod>(MopProp.BoundaryMethod) == BoundaryMethod.ShapeOutline;
        var disc = field.Disc(radius);
        var footprint = field.Disc(margin);
        sampleStep = Math.Max(sampleStep, field.Cell);

        double u0 = (horizontal ? box.MinX : box.MinY) - margin, u1 = (horizontal ? box.MaxX : box.MaxY) + margin;
        double v0 = (horizontal ? box.MinY : box.MinX) - margin, v1 = (horizontal ? box.MaxY : box.MaxX) + margin;
        var vAscending = horizontal ? corner is StartCorner.LowerLeft or StartCorner.LowerRight : corner is StartCorner.LowerLeft or StartCorner.UpperLeft;
        var uAscending = horizontal ? corner is StartCorner.LowerLeft or StartCorner.UpperLeft : corner is StartCorner.LowerLeft or StartCorner.LowerRight;

        var lineCount = Math.Max((int)Math.Ceiling((v1 - v0) / step), 1) + 1;
        var sampleCount = Math.Max((int)Math.Ceiling((u1 - u0) / sampleStep), 1) + 1;
        var lines = new List<Line>();
        for (var k = 0; k < lineCount; k++)
        {
            var v = Math.Min(v0 + k * step, v1);
            if (!vAscending) v = v1 - (v - v0);
            var us = new List<double>();
            var bases = new List<double>();
            for (var s = 0; s < sampleCount; s++)
            {
                var u = Math.Min(u0 + s * sampleStep, u1);
                var (x, y) = horizontal ? (u, v) : (v, u);
                if (!inside(x, y)) continue;
                var (ci, cj) = field.CellAt(x, y);
                if (ci < 0 || cj < 0 || ci >= field.Nx || cj >= field.Ny) continue;
                var tz = field.ToolZ(ci, cj, disc, ball ? radius : 0);
                if (outline && double.IsNaN(field.ToolZ(ci, cj, footprint, 0))) continue;
                us.Add(u);
                bases.Add(double.IsNaN(tz) ? target : Math.Max(tz + clearance, target));
            }
            lines.Add(new Line(v, us.ToArray(), bases.ToArray()));
        }

        var flip = !uAscending;
        for (var l = 0; l < levels.Count; l++)
        {
            var level = levels[l];
            var previous = finishing ? double.PositiveInfinity : l == 0 ? surface : levels[l - 1];
            for (var k = 0; k < lines.Count; k++)
            {
                var line = lines[k];
                var reverse = flip ^ (k % 2 == 1);
                var n = line.U.Length;
                var run = new List<Point3>();
                for (var q = 0; q < n; q++)
                {
                    var s = reverse ? n - 1 - q : q;
                    var zNow = Math.Max(line.Base[s], level);
                    var needed = zNow < Math.Max(line.Base[s], previous) - Eps;
                    var (x, y) = horizontal ? (line.U[s], line.V) : (line.V, line.U[s]);
                    var steep = run.Count > 0 && Math.Abs(zNow - run[^1].Z) > maxSlope * Math.Abs(horizontal ? x - run[^1].X : y - run[^1].Y);
                    if (!needed || steep)
                    {
                        Emit(w, run);
                        run = new List<Point3>();
                    }
                    if (needed) run.Add(new Point3(x, y, zNow));
                }
                Emit(w, run);
            }
        }
    }

    /// <summary>Cuts one run of samples; points in the middle of a straight run at constant Z are dropped.</summary>
    private static void Emit(PathWriter w, List<Point3> run)
    {
        if (run.Count < 2) return;
        w.LinkTo(run[0], run[0].Z);
        for (var i = 1; i < run.Count; i++)
        {
            var straight = i + 1 < run.Count && Math.Abs(run[i].Z - run[i - 1].Z) < Eps && Math.Abs(run[i + 1].Z - run[i].Z) < Eps;
            if (!straight) w.Line(run[i], FeedKind.Cut);
        }
    }
}
