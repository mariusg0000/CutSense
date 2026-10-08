// WHAT: Holding tabs of the Profile MOP (cam-toolpath-features.md): where the tabs are (automatic
// distribution or manual points on the source shapes) and how a level's flat pass is cut around them.
// HOW: A tab is a position on a source shape. On every toolpath contour of that shape the tab is the
// stretch of path around the nearest point, Width + tool diameter long, where the tool is held at
// Target Depth + Height. Because tabs are assigned per source shape, a tab can never land on the wrong
// side of a narrow shape, so Inner/Outer Tab Scale have no effect here. Square rises and drops
// vertically (optionally leaving with a ramp at the Lead In angle), Triangle adds 45 degree ramps on
// both sides, Skip crosses the top with a rapid. A closed contour is restarted outside all tabs.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public readonly record struct TabSettings(TabMethod Method, double Distance, int Minimum, int Maximum,
    double SizeThreshold, double Height, double Width, TabStyle Style, bool UseLeadIns, double LeadInAngle)
{
    public static TabSettings Read(MopContext c) => new(c.GetEnum<TabMethod>(MopProp.TabMethod),
        c.GetDouble(MopProp.TabDistance), (int)c.GetDouble(MopProp.TabMinimum), (int)c.GetDouble(MopProp.TabMaximum),
        c.GetDouble(MopProp.TabSizeThreshold), c.GetDouble(MopProp.TabHeight), c.GetDouble(MopProp.TabWidth),
        c.GetEnum<TabStyle>(MopProp.TabStyle), c.GetBool(MopProp.TabUseLeadIns), c.GetDouble(MopProp.LeadInSpiralAngle));

    /// <summary>Slope of the ramp that leaves a square tab when Use Lead Ins is on (45 degrees if no angle is set).</summary>
    public double RampSlope => Math.Tan(Math.Min(LeadInAngle > 0 ? LeadInAngle : 45, 89) * Math.PI / 180);
}

/// <summary>A tab on one contour: the flat top runs from Start to End along the path.</summary>
public readonly record struct TabZone(double Start, double End);

public static class Tabs
{
    /// <summary>Tab positions per source shape index.</summary>
    public static Dictionary<int, List<Point3>> Plan(IReadOnlyList<Polyline> sources, TabSettings s,
        IReadOnlyList<Point3> manual, double tolerance)
    {
        var plan = new Dictionary<int, List<Point3>>();
        if (s.Method == TabMethod.None) return plan;
        if (s.Method == TabMethod.Manual)
        {
            foreach (var p in manual)
            {
                var nearest = Enumerable.Range(0, sources.Count).MinBy(i => sources[i].Project(p, tolerance).Distance);
                if (!plan.TryGetValue(nearest, out var list)) plan[nearest] = list = new List<Point3>();
                list.Add(p);
            }
            return plan;
        }
        for (var i = 0; i < sources.Count; i++)
        {
            var shape = sources[i];
            var depth = shape.Closed ? Enumerable.Range(0, sources.Count).Count(j => j != i && sources[j].Closed && Contains(sources[j], shape.Points[0].Position, tolerance)) : 0;
            if (s.Method == TabMethod.AutomaticOuter && (!shape.Closed || depth % 2 != 0)) continue;
            if (s.Method == TabMethod.AutomaticInner && (!shape.Closed || depth % 2 == 0)) continue;
            var perimeter = shape.Length;
            if (perimeter < s.SizeThreshold) continue;
            var count = s.Distance > 0 ? (int)Math.Round(perimeter / s.Distance, MidpointRounding.AwayFromZero) : s.Minimum;
            count = Math.Min(Math.Max(count, s.Minimum), Math.Max(s.Maximum, s.Minimum));
            if (count <= 0) continue;
            plan[i] = Enumerable.Range(0, count).Select(k => shape.SplitAt((k + 0.5) * perimeter / count).Head.Points[^1].Position).ToList();
        }
        return plan;
    }

    /// <summary>Largest horizontal extent a tab needs on each side of its flat top.</summary>
    public static double MaxPad(TabSettings s) =>
        s.Style == TabStyle.Triangle ? s.Height : s.Style == TabStyle.Square && s.UseLeadIns ? s.Height / s.RampSlope : 0;

    /// <summary>
    /// Tab zones along a contour for the given path direction: centres projected on the path, merged
    /// where their ramps would meet. Zones that do not fit on an open contour are dropped.
    /// </summary>
    public static List<TabZone> Zones(Polyline contour, IEnumerable<double> centers, TabSettings s, double toolDiameter,
        bool reversed, ICollection<string> warnings)
    {
        var length = contour.Length;
        var half = (s.Width + toolDiameter) / 2;
        var pad = MaxPad(s);
        var zones = new List<TabZone>();
        foreach (var c in centers.Select(c => reversed ? length - c : c).OrderBy(c => c))
        {
            var zone = new TabZone(c - half, c + half);
            if (zones.Count > 0 && zone.Start - zones[^1].End < 2 * pad) zones[^1] = zones[^1] with { End = zone.End };
            else zones.Add(zone);
        }
        if (contour.Closed) return zones;
        var fits = zones.Where(z => z.Start - pad >= 0 && z.End + pad <= length).ToList();
        if (fits.Count < zones.Count) Warn(warnings, "A holding tab does not fit on an open shape and is skipped.");
        return fits;
    }

    /// <summary>
    /// Restarts a closed contour in the middle of the largest gap between padded tabs so that the
    /// path never starts inside a tab. Returns the new contour and the centres on it.
    /// </summary>
    public static (Polyline Contour, List<double> Centers) RestartOutsideTabs(Polyline contour, List<double> centers,
        TabSettings s, double toolDiameter, ICollection<string> warnings)
    {
        var length = contour.Length;
        var reach = (s.Width + toolDiameter) / 2 + MaxPad(s);
        var sorted = centers.OrderBy(c => c).ToList();
        // Gap k lies between sorted[k] and sorted[k + 1] (wrapping); its free length excludes the reach of both.
        var bestGap = -1.0;
        var bestMiddle = 0.0;
        for (var k = 0; k < sorted.Count; k++)
        {
            var from = sorted[k] + reach;
            var to = (k + 1 < sorted.Count ? sorted[k + 1] : sorted[0] + length) - reach;
            if (to - from > bestGap) (bestGap, bestMiddle) = (to - from, (from + to) / 2);
        }
        if (bestGap < 0)
        {
            Warn(warnings, "Holding tabs overlap all around a closed shape and are skipped.");
            return (contour, new List<double>());
        }
        var start = ((bestMiddle % length) + length) % length;
        var rotated = start < 1e-9 ? contour : contour.RotateToLength(start);
        return (rotated, sorted.Select(c => ((c - start) % length + length) % length).ToList());
    }

    /// <summary>
    /// Follows `shape` at `z` with the tab zones cut at `tabTop`. The path must start outside the zones.
    /// </summary>
    public static void Follow(PathWriter w, Polyline shape, double z, double tabTop, IReadOnlyList<TabZone> zones, TabSettings s)
    {
        var rest = shape;
        var pos = 0.0;
        Polyline Take(double length)
        {
            var (head, tail) = rest.SplitAt(Math.Max(length, 0));
            rest = tail;
            pos += Math.Max(length, 0);
            return head;
        }
        var ramp = tabTop - z;
        foreach (var zone in zones)
        {
            var padIn = s.Style == TabStyle.Triangle ? ramp : 0;
            w.Follow(Take(zone.Start - padIn - pos), z, FeedKind.Cut);
            var at = w.Current!.Value;
            switch (s.Style)
            {
                case TabStyle.Triangle:
                    w.Follow(Take(padIn), z, tabTop, FeedKind.Cut);
                    w.Follow(Take(zone.End - zone.Start), tabTop, FeedKind.Cut);
                    w.Follow(Take(ramp), tabTop, z, FeedKind.Cut);
                    break;
                case TabStyle.Skip:
                    w.Line(new Point3(at.X, at.Y, tabTop), FeedKind.Plunge);
                    var across = Take(zone.End - zone.Start);
                    var end = across.Points[^1];
                    w.Rapid(new Point3(end.X, end.Y, tabTop));
                    w.Line(new Point3(end.X, end.Y, z), FeedKind.Plunge);
                    break;
                default:
                    w.Line(new Point3(at.X, at.Y, tabTop), FeedKind.Plunge);
                    w.Follow(Take(zone.End - zone.Start), tabTop, FeedKind.Cut);
                    if (s.UseLeadIns) w.Follow(Take(ramp / s.RampSlope), tabTop, z, FeedKind.LeadIn);
                    else w.Line(new Point3(w.Current!.Value.X, w.Current!.Value.Y, z), FeedKind.Plunge);
                    break;
            }
        }
        w.Follow(rest, z, FeedKind.Cut);
    }

    private static void Warn(ICollection<string> warnings, string message)
    {
        if (!warnings.Contains(message)) warnings.Add(message);
    }

    /// <summary>Even-odd point test on the flattened outline.</summary>
    private static bool Contains(Polyline shape, Point3 p, double tolerance)
    {
        var pts = shape.Flatten(tolerance);
        var inside = false;
        for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
        {
            if ((pts[i].Y > p.Y) != (pts[j].Y > p.Y) &&
                p.X < (pts[j].X - pts[i].X) * (p.Y - pts[i].Y) / (pts[j].Y - pts[i].Y) + pts[i].X)
                inside = !inside;
        }
        return inside;
    }
}
