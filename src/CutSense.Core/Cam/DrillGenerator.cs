// WHAT: Toolpath generator of the Drill MOP (cam-operations-2d.md, Drill): holes at the points of
// point lists and the centres of circles, made with a canned cycle (G81/G82/G83), by spiral milling
// with an end mill, or by a Custom Script expanded per hole.
// HOW: Canned cycles become Drill moves; the post processor picks the code (peck > 0 gives G83,
// dwell > 0 gives G82, else G81). A spiral is one helical loop per depth level around the hole
// centre at radius (hole diameter - tool diameter) / 2, then an optional flat loop at the bottom and
// an optional lead out along the radius. Hole Diameter 0 takes the diameter of the source circle.
// Custom Script macros ($x, $y, ...) are replaced here with plain numbers; `|` starts a new line.
using System.Globalization;
using System.Text.RegularExpressions;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class DrillGenerator
{
    private sealed record Hole(Point3 At, double Diameter);

    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools)
    {
        var path = new Toolpath();
        var holes = CollectHoles(drawing, ctx.Mop, path.Warnings);
        if (holes.Count == 0)
        {
            path.Warnings.Add($"{ctx.Mop.Name}: no holes found in the source objects.");
            return path;
        }
        if (ctx.GetEnum<OptimisationMode>(MopProp.OptimisationMode) != OptimisationMode.None)
            holes = NearestOrder.Sort(holes, h => h.At, h => h.At, ctx.Mop.StartPoint);

        var surface = ctx.GetDouble(MopProp.StockSurface);
        var target = Math.Min(ctx.GetDouble(MopProp.TargetDepth), surface);
        var clearance = ctx.GetDouble(MopProp.ClearancePlane);
        var writer = new PathWriter(path, clearance, 0);
        var method = ctx.GetEnum<DrillingMethod>(MopProp.DrillingMethod);
        var holeDiameter = ctx.GetDouble(MopProp.HoleDiameter);
        var tool = ctx.ResolveTool(tools).Diameter;

        switch (method)
        {
            case DrillingMethod.CannedCycle:
                var cycle = new DrillCycle(target, Math.Min(ctx.GetDouble(MopProp.RetractHeight), clearance),
                    Math.Max(ctx.GetDouble(MopProp.PeckDistance), 0), Math.Max(ctx.GetDouble(MopProp.Dwell), 0));
                foreach (var h in holes) writer.Drill(h.At, cycle);
                break;
            case DrillingMethod.CustomScript:
                var script = ctx.GetString(MopProp.CustomScript);
                if (script.Length == 0) path.Warnings.Add($"{ctx.Mop.Name}: Custom Script is empty.");
                foreach (var h in holes) writer.Script(Expand(script, h, holeDiameter, tool, ctx, target));
                break;
            default:
                var levels = DepthLevels.Compute(surface, target, ctx.GetDouble(MopProp.DepthIncrement), 0, path.Warnings);
                foreach (var h in holes) SpiralMill(writer, ctx, h, holeDiameter, tool, method == DrillingMethod.SpiralMill_CCW, surface, levels, path.Warnings);
                writer.Retract();
                break;
        }
        return path;
    }

    private static List<Hole> CollectHoles(Drawing drawing, Mop mop, List<string> warnings)
    {
        var holes = new List<Hole>();
        SourceShapes.GroupWarnings(drawing, mop, warnings);
        foreach (var id in mop.SourceIds(drawing))
        {
            var entity = drawing.FindEntity(id);
            switch (entity)
            {
                case null:
                    warnings.Add($"Source object {id} no longer exists.");
                    break;
                case PointListEntity list:
                    holes.AddRange(list.Points.Select(p => new Hole(entity.Transform.Transform(p), 0)));
                    break;
                case CircleEntity circle:
                    holes.Add(new Hole(entity.Transform.Transform(circle.Center), circle.Diameter));
                    break;
                default:
                    warnings.Add($"{entity.Label} is not a point list or a circle and is ignored.");
                    break;
            }
        }
        return holes;
    }

    private static void SpiralMill(PathWriter w, MopContext ctx, Hole hole, double holeDiameter, double tool, bool ccw,
        double surface, List<double> levels, List<string> warnings)
    {
        var diameter = holeDiameter > 0 ? holeDiameter : hole.Diameter;
        if (diameter <= 0 || tool <= 0)
        {
            warnings.Add($"{ctx.Mop.Name}: hole diameter or tool diameter is not set; a hole was skipped.");
            return;
        }
        var radius = (diameter - tool) / 2;
        if (radius < 0)
        {
            warnings.Add($"{ctx.Mop.Name}: the tool is larger than the hole of diameter {diameter}; the hole was skipped.");
            return;
        }
        var (cx, cy) = (hole.At.X, hole.At.Y);
        var target = levels[^1];
        if (radius < 1e-9)
        {
            w.LinkTo(new Point3(cx, cy, surface), surface);
            w.Line(new Point3(cx, cy, target), FeedKind.Plunge);
            w.Retract();
            return;
        }
        var bulge = ccw ? 1.0 : -1.0;
        var circle = new Polyline { Closed = true };
        circle.Points.Add(new PolyPoint(cx + radius, cy, 0, bulge));
        circle.Points.Add(new PolyPoint(cx - radius, cy, 0, bulge));

        w.LinkTo(new Point3(cx + radius, cy, surface), surface);
        var previous = surface;
        foreach (var z in levels)
        {
            w.Follow(circle, previous, z, FeedKind.Cut);
            previous = z;
        }
        if (ctx.GetBool(MopProp.SpiralFlatBase)) w.Follow(circle, target, FeedKind.Cut);
        var leadOut = ctx.GetBool(MopProp.DrillLeadOut) ? ctx.GetDouble(MopProp.DrillLeadOutLength) : 0;
        if (leadOut != 0) w.Line(new Point3(cx + Math.Max(radius - leadOut, 0), cy, target), FeedKind.Cut);
        w.Retract();
    }

    private static readonly Regex Macro = new(@"\$([cdfhnpqrstxyz])", RegexOptions.Compiled);

    private static string Expand(string script, Hole hole, double holeDiameter, double tool, MopContext ctx, double target)
    {
        string N(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
        var diameter = holeDiameter > 0 ? holeDiameter : hole.Diameter;
        var text = Macro.Replace(script, m => m.Groups[1].Value switch
        {
            "c" => N(ctx.GetDouble(MopProp.ClearancePlane)),
            "d" => N(diameter),
            "f" => N(ctx.GetDouble(MopProp.PlungeFeedrate)),
            "h" => N(hole.At.Z),
            "n" => ctx.ToolNumber.ToString(CultureInfo.InvariantCulture),
            "p" => N(ctx.GetDouble(MopProp.Dwell)),
            "q" => N(ctx.GetDouble(MopProp.PeckDistance)),
            "r" => N(ctx.GetDouble(MopProp.RetractHeight)),
            "s" => N(ctx.GetDouble(MopProp.StockSurface)),
            "t" => N(tool),
            "x" => N(hole.At.X),
            "y" => N(hole.At.Y),
            _ => N(target),
        });
        return text.Replace("|", "\n");
    }
}
