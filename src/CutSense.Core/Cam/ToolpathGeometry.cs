// WHAT: Converts the feed moves of a toolpath into polylines (Toolpath To Geometry): consecutive line and
// arc moves form one polyline with bulges, a rapid, a drill or a gap ends it, and a path that returns to
// its start is closed.
// HOW: Arc bulge is tan(sweep / 4), positive counter-clockwise; each point keeps its Z.
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

public static class ToolpathGeometry
{
    public static List<Polyline> ToPolylines(Toolpath path)
    {
        var result = new List<Polyline>();
        Polyline? current = null;
        Point3? at = null;
        foreach (var m in path.Moves)
        {
            if (m.Type is MoveType.Line or MoveType.ArcCw or MoveType.ArcCcw && at is { } from)
            {
                if (current is null || Dist(current.Points[^1], from) > 1e-9)
                {
                    Finish(current, result);
                    current = new Polyline();
                    current.Points.Add(new PolyPoint(from.X, from.Y, from.Z));
                }
                var bulge = 0.0;
                if (m.IsArc)
                {
                    var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
                    var a1 = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X);
                    var sweep = a1 - a0;
                    if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
                    else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
                    bulge = Math.Tan(sweep / 4);
                }
                current.Points[^1] = current.Points[^1] with { Bulge = bulge };
                current.Points.Add(new PolyPoint(m.End.X, m.End.Y, m.End.Z));
            }
            else if (m.Type != MoveType.Script)
            {
                Finish(current, result);
                current = null;
            }
            at = m.End;
        }
        Finish(current, result);
        return result;
    }

    private static double Dist(PolyPoint p, Point3 q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) + (p.Z - q.Z) * (p.Z - q.Z));

    private static void Finish(Polyline? p, List<Polyline> result)
    {
        if (p is null || p.Points.Count < 2) return;
        var (a, b) = (p.Points[0], p.Points[^1]);
        if (p.Points.Count > 2 && Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z) < 1e-9)
        {
            p.Points.RemoveAt(p.Points.Count - 1);
            p.Closed = true;
        }
        result.Add(p);
    }
}
