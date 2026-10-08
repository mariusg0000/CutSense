// WHAT: Point list generators of Draw - Points (cad-entities.md, Point list): Divide Geometry, Step Around
// Geometry, Fill Geometry, Offset Fill Geometry, Centers and Extents. Each command adds new point list
// entities in one undo step and selects them.
// HOW: Shapes are flattened to polylines in drawing space (transforms applied) within the Workspace
// tolerance and walked by arc length. Fill points lie strictly inside the even-odd union of all closed
// selected shapes, so glyph counters and holes stay empty; the grid starts half a step in from the lower
// left of the extents. Offset Fill shifts every second row by half a step and spaces the rows by
// step * sqrt(3) / 2, so every neighbour is one step away.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public static class PointCommands
{
    /// <summary>Evenly divides each shape in `count` parts: a point at each division (closed: count points, open: count + 1).</summary>
    public static int Divide(Workspace ws, IReadOnlyList<Entity> entities, int count)
    {
        if (count < 1) throw new ArgumentException("The number of parts must be at least 1.");
        return Along(ws, entities, (p, length) =>
            Enumerable.Range(0, p.Closed ? count : count + 1).Select(k => length * k / count));
    }

    /// <summary>A point every `distance` along each shape, starting at its start point.</summary>
    public static int StepAround(Workspace ws, IReadOnlyList<Entity> entities, double distance)
    {
        if (distance <= 0) throw new ArgumentException("The step distance must be above 0.");
        return Along(ws, entities, (p, length) =>
        {
            var n = (int)Math.Floor(length / distance + 1e-9);
            if (p.Closed && Math.Abs(n * distance - length) < 1e-9) n--;
            return Enumerable.Range(0, n + 1).Select(k => k * distance);
        });
    }

    /// <summary>A grid of points inside the closed shapes; `offsetRows` shifts alternate rows by half a step.</summary>
    public static int Fill(Workspace ws, IReadOnlyList<Entity> entities, double step, bool offsetRows)
    {
        if (step <= 0) throw new ArgumentException("The step distance must be above 0.");
        var shapes = entities.SelectMany(e => EntityConvert.ToPolylines(e, ws.Tolerance)).Where(p => p.Closed)
            .Select(p => p.Flatten(ws.Tolerance)).ToList();
        if (shapes.Count == 0) throw new InvalidOperationException("Fill needs closed shapes.");
        var box = Box3.FromPoints(shapes.SelectMany(s => s));
        var z = shapes[0][0].Z;
        var rowStep = offsetRows ? step * Math.Sqrt(3) / 2 : step;
        var list = new PointListEntity();
        var row = 0;
        for (var y = box.Min.Y + step / 2; y < box.Max.Y; y += rowStep, row++)
        {
            var shift = offsetRows && row % 2 == 1 ? step / 2 : 0;
            for (var x = box.Min.X + step / 2 + shift; x < box.Max.X; x += step)
                if (Inside(shapes, x, y)) list.Points.Add(new Point3(x, y, z));
        }
        return AddLists(ws, "Fill points", new[] { list });
    }

    /// <summary>One point at the centre of the extents of each entity.</summary>
    public static int Centers(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var list = new PointListEntity();
        foreach (var e in entities) list.Points.Add(e.Extents(ws.Tolerance).Center);
        return AddLists(ws, "Center points", new[] { list });
    }

    /// <summary>The four corners and the centre of the extents of each entity.</summary>
    public static int Extents(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var list = new PointListEntity();
        foreach (var e in entities)
        {
            var b = e.Extents(ws.Tolerance);
            list.Points.Add(new Point3(b.Min.X, b.Min.Y, b.Min.Z));
            list.Points.Add(new Point3(b.Max.X, b.Min.Y, b.Min.Z));
            list.Points.Add(new Point3(b.Max.X, b.Max.Y, b.Min.Z));
            list.Points.Add(new Point3(b.Min.X, b.Max.Y, b.Min.Z));
            list.Points.Add(b.Center);
        }
        return AddLists(ws, "Extents points", new[] { list });
    }

    // ---------------------------------------------------------------- helpers

    private static int Along(Workspace ws, IReadOnlyList<Entity> entities, Func<Polyline, double, IEnumerable<double>> positions)
    {
        var lists = new List<PointListEntity>();
        foreach (var e in entities)
        foreach (var p in EntityConvert.ToPolylines(e, ws.Tolerance).Where(p => p.Points.Count > 1))
        {
            var pts = p.Flatten(ws.Tolerance);
            var length = p.Length;
            var list = new PointListEntity();
            foreach (var s in positions(p, length)) list.Points.Add(PointAt(pts, s));
            lists.Add(list);
        }
        return AddLists(ws, "Points along shapes", lists);
    }

    private static int AddLists(Workspace ws, string name, IReadOnlyList<PointListEntity> lists)
    {
        var made = lists.Where(l => l.Points.Count > 0).ToList();
        if (made.Count == 0) throw new InvalidOperationException("No points were generated.");
        var cs = new ChangeSet();
        foreach (var l in made) cs.Add(l);
        cs.Select = made.Cast<Entity>().ToList();
        ws.Apply(name, cs);
        return made.Sum(l => l.Points.Count);
    }

    private static Point3 PointAt(IReadOnlyList<Point3> pts, double distance)
    {
        for (var i = 1; i < pts.Count; i++)
        {
            var d = pts[i - 1].DistanceTo(pts[i]);
            if (distance <= d || i == pts.Count - 1)
            {
                var t = d == 0 ? 0 : Math.Min(distance / d, 1);
                return new Point3(pts[i - 1].X + (pts[i].X - pts[i - 1].X) * t, pts[i - 1].Y + (pts[i].Y - pts[i - 1].Y) * t,
                    pts[i - 1].Z + (pts[i].Z - pts[i - 1].Z) * t);
            }
            distance -= d;
        }
        return pts[0];
    }

    /// <summary>Even-odd test over all shapes together.</summary>
    private static bool Inside(List<IReadOnlyList<Point3>> shapes, double x, double y)
    {
        var inside = false;
        foreach (var s in shapes)
            for (int i = 0, j = s.Count - 1; i < s.Count; j = i++)
                if (s[i].Y > y != s[j].Y > y && x < (s[j].X - s[i].X) * (y - s[i].Y) / (s[j].Y - s[i].Y) + s[i].X)
                    inside = !inside;
        return inside;
    }
}
