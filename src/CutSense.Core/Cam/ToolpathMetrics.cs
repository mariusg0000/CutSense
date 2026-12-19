// WHAT: Structured metrics of a Toolpath for the agent: cut and rapid lengths, machining times,
// bounding box, Z range, move count and the nested FollowUp metrics. One computation serves the
// Workspace statistics text (built from unrounded values, byte-identical to before) and the JSON
// of generate_toolpaths and post (values rounded to 6 decimals there).
// HOW: Times use the former Statistics formulas: Cut, LeadIn and LeadOut lengths at the cut
// feedrate, Plunge at the plunge feedrate, Stepover at the stepover feedrate (0 feeds give 0
// minutes), rapids at the caller-supplied rapid speed. The bbox covers every move end plus the
// cardinal extremes of arcs. The context-free overload (gcode read back by NcInterpreter) omits
// times and reports the tool numbers carried by the moves. Numbers are drawing units / minutes.
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public sealed class ToolpathMetrics
{
    public double CutLength { get; private init; }
    public double RapidLength { get; private init; }
    public double? CutMinutes { get; private init; }
    public double? RapidMinutes { get; private init; }
    public double? TotalMinutes { get; private init; }

    /// <summary>[minX, minY, minZ, maxX, maxY, maxZ] over all moves; null when there are none.</summary>
    public double[]? Bbox { get; private init; }
    public int MoveCount { get; private init; }
    public ToolpathMetrics? FollowUp { get; private init; }

    /// <summary>Distinct tool numbers of the moves; only the context-free (NcInterpreter) computation sets it.</summary>
    public IReadOnlyList<int>? ToolsUsed { get; private init; }

    /// <summary>Metrics with times from the MOP context feeds, at `rapidSpeed` drawing units per minute.</summary>
    public static ToolpathMetrics Compute(Toolpath path, MopContext ctx, double rapidSpeed) =>
        ComputeCore(path, p => Times(p, ctx, rapidSpeed), tools: false);

    /// <summary>Metrics without times and with the tool numbers of the moves (gcode read by NcInterpreter).</summary>
    public static ToolpathMetrics Compute(Toolpath path) =>
        ComputeCore(path, _ => null, tools: true);

    private static (double Cut, double Rapid)? Times(Toolpath path, MopContext ctx, double rapidSpeed)
    {
        double Minutes(FeedKind kind, string feedProp)
        {
            var feed = ctx.GetDouble(feedProp);
            var length = path.LengthOf(m => m.Feed == kind && m.Type is MoveType.Line or MoveType.ArcCw or MoveType.ArcCcw);
            return feed > 0 ? length / feed : 0;
        }
        var cut = Minutes(FeedKind.Cut, MopProp.CutFeedrate) + Minutes(FeedKind.LeadIn, MopProp.CutFeedrate)
                  + Minutes(FeedKind.LeadOut, MopProp.CutFeedrate) + Minutes(FeedKind.Plunge, MopProp.PlungeFeedrate)
                  + Minutes(FeedKind.Stepover, MopProp.StepoverFeedrate);
        var rapid = path.LengthOf(m => m.Type == MoveType.Rapid) / rapidSpeed;
        return (cut, rapid);
    }

    private static ToolpathMetrics ComputeCore(Toolpath path, Func<Toolpath, (double Cut, double Rapid)?> times, bool tools)
    {
        var t = times(path);
        return new ToolpathMetrics
        {
            CutLength = path.CutLength,
            RapidLength = path.LengthOf(m => m.Type == MoveType.Rapid),
            CutMinutes = t?.Cut,
            RapidMinutes = t?.Rapid,
            TotalMinutes = t is { } v ? v.Cut + v.Rapid : null,
            Bbox = BboxOf(path),
            MoveCount = path.Moves.Count,
            FollowUp = path.FollowUp is { } follow ? ComputeCore(follow, times, tools) : null,
            ToolsUsed = tools ? path.Moves.Select(m => m.Tool).Where(n => n > 0).Distinct().OrderBy(n => n).ToList() : null,
        };
    }

    private static double[]? BboxOf(Toolpath path)
    {
        double minX = 0, minY = 0, minZ = 0, maxX = 0, maxY = 0, maxZ = 0;
        var any = false;
        void Include(Point3 p)
        {
            if (!any) { minX = maxX = p.X; minY = maxY = p.Y; minZ = maxZ = p.Z; any = true; return; }
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
        }
        Point3? at = null;
        foreach (var m in path.Moves)
        {
            if (m.IsArc && at is { } from)
            {
                Include(from);
                Include(m.End);
                var r = Math.Sqrt((from.X - m.Center.X) * (from.X - m.Center.X) + (from.Y - m.Center.Y) * (from.Y - m.Center.Y));
                var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
                var a1 = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X);
                var sweep = a1 - a0;
                if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
                else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
                foreach (var c in new[] { 0.0, Math.PI / 2, Math.PI, 3 * Math.PI / 2 })
                {
                    var delta = (m.Type == MoveType.ArcCcw ? c - a0 : a0 - c) % (2 * Math.PI);
                    if (delta < 0) delta += 2 * Math.PI;
                    if (delta <= Math.Abs(sweep) + 1e-12)
                        Include(new Point3(m.Center.X + r * Math.Cos(c), m.Center.Y + r * Math.Sin(c), from.Z + (m.End.Z - from.Z) * delta / Math.Abs(sweep)));
                }
            }
            else
            {
                if (at is { } start) Include(start);
                Include(m.End);
            }
            at = m.End;
        }
        return any ? new[] { minX, minY, minZ, maxX, maxY, maxZ } : null;
    }

    /// <summary>The metrics as JSON: numbers rounded to 6 decimals, times and FollowUp only when present.</summary>
    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["cut_length"] = Round(CutLength),
            ["rapid_length"] = Round(RapidLength),
        };
        if (TotalMinutes is { } total)
            o["time"] = new JsonObject { ["cut"] = Round(CutMinutes!.Value), ["rapid"] = Round(RapidMinutes!.Value), ["total"] = Round(total) };
        if (Bbox is { } b)
        {
            o["bbox"] = new JsonArray(b.Select(v => (JsonNode)Round(v)).ToArray());
            o["min_z"] = Round(b[2]);
            o["max_z"] = Round(b[5]);
        }
        o["move_count"] = MoveCount;
        if (FollowUp is not null) o["follow_up"] = FollowUp.ToJson();
        if (ToolsUsed is { } tools) o["tools_used"] = new JsonArray(tools.Select(n => (JsonNode)n).ToArray());
        return o;
    }

    private static double Round(double v) => Math.Round(v, 6);
}
