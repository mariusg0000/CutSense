// WHAT: Nesting engine (cam-nesting.md): copy offsets of a Part from its Nesting settings and the
// extent of its toolpaths, translated copies of a toolpath, and the gcode order of the copies.
// HOW: Grid pitch is the toolpath extent plus Spacing, so Spacing is the gap between outermost toolpaths.
// Grid and Iso Grid include the original at offset (0,0); Manual and Point List output only their copies.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Post;

namespace CutSense.Core.Cam;

public static class NestPlacement
{
    /// <summary>XY box of the cutting moves (arcs sampled); empty when there are none.</summary>
    public static Box3 Extent(IEnumerable<Toolpath> paths)
    {
        var box = Box3.Empty;
        foreach (var path in paths)
        {
            if (path.VerbatimText is not null) continue;
            Point3? at = null;
            foreach (var m in path.Moves)
            {
                if (m.Type is MoveType.Line or MoveType.Drill) box = box.Include(m.End);
                else if (m.IsArc && at is { } from)
                {
                    var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
                    var a1 = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X);
                    var sweep = a1 - a0;
                    if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
                    else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
                    var r = Math.Sqrt((from.X - m.Center.X) * (from.X - m.Center.X) + (from.Y - m.Center.Y) * (from.Y - m.Center.Y));
                    for (var i = 0; i <= 16; i++)
                    {
                        var a = a0 + sweep * i / 16;
                        box = box.Include(new Point3(m.Center.X + r * Math.Cos(a), m.Center.Y + r * Math.Sin(a), 0));
                    }
                }
                at = m.End;
            }
        }
        return box;
    }

    /// <summary>Copy offsets in output order; a single zero offset when nesting is off or has no copies.</summary>
    public static List<Point3> Offsets(Nesting n, Drawing drawing, Box3 extent)
    {
        var offsets = n.Method switch
        {
            NestMethod.Grid or NestMethod.IsoGrid => extent.IsEmpty ? new List<Point3>() : Grid(n, extent.Width, extent.Height),
            NestMethod.Manual => n.Items.ToList(),
            NestMethod.PointList => drawing.FindEntity(n.PointListId) is PointListEntity list ? list.Points.ToList() : new List<Point3>(),
            _ => new List<Point3> { Point3.Origin },
        };
        return offsets.Count > 0 ? offsets : new List<Point3> { Point3.Origin };
    }

    private static List<Point3> Grid(Nesting n, double width, double height)
    {
        var firstHorizontal = n.Order <= GridOrder.LeftDown;
        var (d1, d2) = n.Order switch
        {
            GridOrder.RightUp => (1, 1), GridOrder.RightDown => (1, -1), GridOrder.LeftUp => (-1, 1), GridOrder.LeftDown => (-1, -1),
            GridOrder.UpRight => (1, 1), GridOrder.UpLeft => (1, -1), GridOrder.DownRight => (-1, 1), _ => (-1, -1),
        };
        var pitchX = width + n.Spacing;
        var pitchY = height + n.Spacing;
        var countFirst = Math.Max(1, firstHorizontal ? n.Columns : n.Rows);
        var countSecond = Math.Max(1, firstHorizontal ? n.Rows : n.Columns);
        var iso = n.Method == NestMethod.IsoGrid;
        var result = new List<Point3>();
        for (var s = 0; s < countSecond; s++)
            for (var f = 0; f < countFirst; f++)
            {
                var odd = s % 2 == 1;
                var along = (n.Alternate && odd ? countFirst - 1 - f : f) + (iso && odd ? 0.5 : 0);
                result.Add(firstHorizontal
                    ? new Point3(along * pitchX * d1, s * pitchY * d2, 0)
                    : new Point3(s * pitchX * d2, along * pitchY * d1, 0));
            }
        return result;
    }

    public static Toolpath Translate(Toolpath path, Point3 by)
    {
        var copy = new Toolpath { VerbatimText = path.VerbatimText };
        foreach (var m in path.Moves)
            copy.Moves.Add(m with { End = Shift(m.End, by), Center = Shift(m.Center, by) });
        return copy;
    }

    private static Point3 Shift(Point3 p, Point3 by) => new(p.X + by.X, p.Y + by.Y, p.Z);

    /// <summary>The jobs of one Part repeated at every offset in the order the Part's GCode Order asks.</summary>
    public static List<MopJob> Expand(IReadOnlyList<MopJob> jobs, IReadOnlyList<Point3> offsets, NestGcodeOrder order)
    {
        var result = new List<MopJob>();
        void Add(MopJob job, Point3 at)
        {
            // NC File text cannot be moved: it is output once, at its place in the order.
            if (job.Path.VerbatimText is null) result.Add(job with { Path = Translate(job.Path, at) });
            else if (!result.Contains(job)) result.Add(job);
        }
        switch (order)
        {
            case NestGcodeOrder.AllMopsPerCopy:
                foreach (var at in offsets) foreach (var job in jobs) Add(job, at);
                break;
            case NestGcodeOrder.NestEachMop:
                foreach (var job in jobs) foreach (var at in offsets) Add(job, at);
                break;
            default:
                for (var i = 0; i < jobs.Count;)
                {
                    var end = i;
                    while (end < jobs.Count && jobs[end].ToolNumber == jobs[i].ToolNumber) end++;
                    foreach (var at in offsets) for (var k = i; k < end; k++) Add(jobs[k], at);
                    i = end;
                }
                break;
        }
        return result;
    }
}
