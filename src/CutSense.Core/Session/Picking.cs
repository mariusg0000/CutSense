// WHAT: Picking and snapping in the drawing plane (ui-viewport.md, Selection and Snapping): the entity
// under a point, the entities inside a rectangle, and the snap target nearest to a point.
// HOW: All distances are in drawing units; the caller converts pixels (tolerance = pixels / Scale).
// Entities are tested through their outline polylines (EntityConvert), text through its extents.
// Hidden layers are never tested; locked layers are skipped for picking but still offer snap points.
// Snap targets: line and polyline vertices, circle and arc centres, arc end points, rectangle corners,
// points, text locations and intersections between nearby outlines; grid snap rounds to the minor grid.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public enum SnapKind { None, Grid, Point, Center, Intersection }

public readonly record struct SnapResult(Point3 Point, SnapKind Kind);

public static class Picking
{
    /// <summary>The topmost pickable entity within `tolerance` of `p`, else null.</summary>
    public static Entity? Pick(Drawing drawing, Point3 p, double tolerance)
    {
        foreach (var layer in Enumerable.Reverse(drawing.Layers))
        {
            if (!layer.Visible || layer.Locked) continue;
            for (var i = layer.Entities.Count - 1; i >= 0; i--)
                if (layer.Entities[i].Visible && Distance(layer.Entities[i], p, tolerance) <= tolerance) return layer.Entities[i];
        }
        return null;
    }

    /// <summary>Pickable entities lying entirely inside the rectangle spanned by the corners.</summary>
    public static List<Entity> Inside(Drawing drawing, Point3 a, Point3 b)
    {
        var (x0, x1) = (Math.Min(a.X, b.X), Math.Max(a.X, b.X));
        var (y0, y1) = (Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y));
        return drawing.Layers.Where(l => l.Visible && !l.Locked).SelectMany(l => l.Entities).Where(e => e.Visible).Where(e =>
        {
            var box = e.Extents();
            return !box.IsEmpty && box.Min.X >= x0 && box.Max.X <= x1 && box.Min.Y >= y0 && box.Max.Y <= y1;
        }).ToList();
    }

    /// <summary>Distance from `p` to the entity's outline in the XY plane (infinity when it has none).</summary>
    public static double Distance(Entity e, Point3 p, double tolerance)
    {
        if (e is TextEntity)
        {
            var box = e.Extents(tolerance);
            if (box.IsEmpty) return double.PositiveInfinity;
            var dx = Math.Max(Math.Max(box.Min.X - p.X, p.X - box.Max.X), 0);
            var dy = Math.Max(Math.Max(box.Min.Y - p.Y, p.Y - box.Max.Y), 0);
            return Math.Sqrt(dx * dx + dy * dy);
        }
        if (e is SurfaceEntity sf)
            return sf.Vertices.Select(e.Transform.Transform).Select(q => Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y))).DefaultIfEmpty(double.PositiveInfinity).Min();
        if (e is PointListEntity pl)
            return pl.Points.Select(e.Transform.Transform).Select(q => Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y))).DefaultIfEmpty(double.PositiveInfinity).Min();
        var best = double.PositiveInfinity;
        foreach (var shape in EntityConvert.ToPolylines(e, tolerance / 4 + 1e-9))
        {
            var pts = shape.Flatten(tolerance / 4 + 1e-9);
            for (var i = 0; i + 1 < pts.Count; i++) best = Math.Min(best, SegmentDistance(p, pts[i], pts[i + 1]));
        }
        return best;
    }

    public static double SegmentDistance(Point3 p, Point3 a, Point3 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        var len2 = dx * dx + dy * dy;
        var t = len2 == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2, 0, 1);
        double ex = a.X + t * dx - p.X, ey = a.Y + t * dy - p.Y;
        return Math.Sqrt(ex * ex + ey * ey);
    }

    // ---------------------------------------------------------------- snapping

    /// <summary>
    /// The snap target nearest to `p` within `tolerance`: an object point first (all visible layers,
    /// locked ones included), else the grid point when `grid` is above 0, else the point itself.
    /// </summary>
    public static SnapResult Snap(Drawing drawing, Point3 p, double tolerance, double grid, bool toObjects)
    {
        if (toObjects && Nearest(drawing, p, tolerance) is { } hit) return hit;
        if (grid > 0) return new SnapResult(new Point3(Math.Round(p.X / grid) * grid, Math.Round(p.Y / grid) * grid, p.Z), SnapKind.Grid);
        return new SnapResult(p, SnapKind.None);
    }

    private static SnapResult? Nearest(Drawing drawing, Point3 p, double tolerance)
    {
        SnapResult? best = null;
        var bestDistance = tolerance;
        void Consider(Point3 q, SnapKind kind)
        {
            var d = Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
            if (d <= bestDistance) (best, bestDistance) = (new SnapResult(q, kind), d);
        }
        var near = new List<List<Polyline>>();
        foreach (var e in drawing.VisibleEntities)
        {
            foreach (var (q, kind) in SnapPoints(e)) Consider(q, kind);
            if (e is TextEntity or PointListEntity or SurfaceEntity) continue;
            if (Distance(e, p, tolerance) <= tolerance * 4)
                near.Add(EntityConvert.ToPolylines(e, tolerance / 4 + 1e-9));
        }
        for (var i = 0; i < near.Count && i < 12; i++)
            for (var j = i + 1; j < near.Count && j < 12; j++)
                foreach (var q in Intersections(near[i], near[j], tolerance / 4 + 1e-9)) Consider(q, SnapKind.Intersection);
        return best;
    }

    /// <summary>Control points of an entity in drawing coordinates, with their snap kind.</summary>
    public static IEnumerable<(Point3 Point, SnapKind Kind)> SnapPoints(Entity e)
    {
        var m = e.Transform;
        switch (e)
        {
            case LineEntity x:
                foreach (var q in x.Points) yield return (m.Transform(q), SnapKind.Point);
                break;
            case PointListEntity x:
                foreach (var q in x.Points) yield return (m.Transform(q), SnapKind.Point);
                break;
            case SurfaceEntity x:
                foreach (var q in x.Vertices) yield return (m.Transform(q), SnapKind.Point);
                break;
            case CircleEntity x:
                yield return (m.Transform(x.Center), SnapKind.Center);
                break;
            case ArcEntity x:
                yield return (m.Transform(x.Center), SnapKind.Center);
                yield return (m.Transform(x.Geometry.StartPoint), SnapKind.Point);
                yield return (m.Transform(x.Geometry.EndPoint), SnapKind.Point);
                break;
            case TextEntity x:
                yield return (m.Transform(x.Location), SnapKind.Point);
                break;
            case SplineEntity x:
                foreach (var q in x.ControlPoints) yield return (m.Transform(q), SnapKind.Point);
                break;
            default:
                foreach (var shape in EntityConvert.ToPolylines(e))
                    foreach (var q in shape.Points) yield return (q.Position, SnapKind.Point);
                break;
        }
    }

    /// <summary>Crossing points of the outlines of two entities (segments flattened within `tolerance`).</summary>
    public static IEnumerable<Point3> Intersections(IEnumerable<Polyline> a, IEnumerable<Polyline> b, double tolerance)
    {
        var sa = a.Select(s => s.Flatten(tolerance)).ToList();
        var sb = b.Select(s => s.Flatten(tolerance)).ToList();
        foreach (var pa in sa)
            foreach (var pb in sb)
                for (var i = 0; i + 1 < pa.Count; i++)
                    for (var j = 0; j + 1 < pb.Count; j++)
                        if (SegmentCross(pa[i], pa[i + 1], pb[j], pb[j + 1]) is { } q) yield return q;
    }

    public static Point3? SegmentCross(Point3 p1, Point3 p2, Point3 p3, Point3 p4)
    {
        double d1x = p2.X - p1.X, d1y = p2.Y - p1.Y, d2x = p4.X - p3.X, d2y = p4.Y - p3.Y;
        var den = d1x * d2y - d1y * d2x;
        if (Math.Abs(den) < 1e-12) return null;
        var t = ((p3.X - p1.X) * d2y - (p3.Y - p1.Y) * d2x) / den;
        var u = ((p3.X - p1.X) * d1y - (p3.Y - p1.Y) * d1x) / den;
        if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) return null;
        return new Point3(p1.X + t * d1x, p1.Y + t * d1y, p1.Z + t * (p2.Z - p1.Z));
    }
}
