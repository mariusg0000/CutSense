// WHAT: Conversion of drawing entities to polylines in drawing coordinates, Explode, and
// To Region (cad-editing.md: Convert, Explode). The generators use ToPolylines to read sources.
// HOW: The entity Transform is applied here. Rotation, translation, uniform scale and mirror in
// the XY plane keep arcs (a mirror flips the bulge sign); any other transform flattens arcs to
// straight segments within `tolerance`. Splines are flattened and text becomes glyph outlines
// (TextOutline). New entities have ID 0; the caller adds them to a drawing.
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

public static class EntityConvert
{
    public static List<Polyline> ToPolylines(Entity e, double tolerance = 0.01)
    {
        var shapes = e switch
        {
            LineEntity x when x.Points.Count >= 2 => new List<Polyline> { FromPoints(x.Points, closed: false) },
            PolylineEntity x => new List<Polyline> { Copy(x.Shape) },
            CircleEntity x => new List<Polyline> { Circle(x.Center, x.Radius) },
            ArcEntity x => new List<Polyline> { ArcShape(x.Geometry) },
            RectangleEntity x => new List<Polyline> { x.ToPolyline() },
            RegionEntity x => x.Holes.Prepend(x.Outer).Select(Copy).ToList(),
            TextEntity x => TextOutline.Convert(x, tolerance),
            BitmapEntity x => x.Vectors(),
            ScriptEntity x => x.Entities.SelectMany(c => ToPolylines(c, tolerance)).ToList(),
            SplineEntity x when x.ControlPoints.Count >= 2 => new List<Polyline> { FromPoints(x.Flatten(tolerance), closed: false) },
            _ => new List<Polyline>(),
        };
        return e.Transform.IsIdentity ? shapes : shapes.Select(s => Apply(s, e.Transform, tolerance)).ToList();
    }

    /// <summary>Replaces an entity by its parts: a polyline by lines and arcs, a point list by single points, a region or text by its outlines.</summary>
    public static List<Entity> Explode(Entity e)
    {
        var parts = new List<Entity>();
        switch (e)
        {
            case ScriptEntity x:
                return x.Entities.Select(c => EntityTransform.Bake(c, e.Transform)).ToList();
            case PolylineEntity x:
                foreach (var s in x.Shape.Segments)
                {
                    if (s.IsArc)
                    {
                        var a = s.ToArc();
                        parts.Add(new ArcEntity { Center = a.Center, Radius = a.Radius, Start = a.StartDegrees, Sweep = a.SweepDegrees });
                    }
                    else
                    {
                        var line = new LineEntity();
                        line.Points.Add(s.Start);
                        line.Points.Add(s.End);
                        parts.Add(line);
                    }
                }
                break;
            case PointListEntity x:
                foreach (var p in x.Points)
                {
                    var single = new PointListEntity();
                    single.Points.Add(p);
                    parts.Add(single);
                }
                break;
            case TextEntity x:
                parts.AddRange(TextOutline.Convert(x).Select(Closed));
                break;
            case RegionEntity x:
                parts.AddRange(x.Holes.Prepend(x.Outer).Select(Closed));
                break;
        }
        foreach (var part in parts) part.Transform = e.Transform;
        return parts;
    }

    private static PolylineEntity Closed(Polyline outline)
    {
        var pl = new PolylineEntity();
        pl.Shape.Closed = true;
        pl.Shape.Points.AddRange(outline.Points);
        return pl;
    }

    /// <summary>To Region: closed shapes of the entities, grouped by containment into outer shapes with holes.</summary>
    public static List<RegionEntity> ToRegions(IEnumerable<Entity> entities, double tolerance = 0.01)
    {
        var closed = entities.SelectMany(e => ToPolylines(e, tolerance)).Where(p => p.Closed).ToList();
        var regions = new List<RegionEntity>();
        foreach (var (outer, holes) in Shapes2D.Nest(closed, tolerance))
        {
            var region = new RegionEntity { Outer = outer };
            region.Holes.AddRange(holes);
            regions.Add(region);
        }
        return regions;
    }

    private static Polyline Copy(Polyline p)
    {
        var c = new Polyline { Closed = p.Closed };
        c.Points.AddRange(p.Points);
        return c;
    }

    private static Polyline FromPoints(IEnumerable<Point3> pts, bool closed)
    {
        var pl = new Polyline { Closed = closed };
        pl.Points.AddRange(pts.Select(p => new PolyPoint(p.X, p.Y, p.Z)));
        return pl;
    }

    private static Polyline Circle(Point3 c, double r)
    {
        var pl = new Polyline { Closed = true };
        pl.Points.Add(new PolyPoint(c.X + r, c.Y, c.Z, 1));
        pl.Points.Add(new PolyPoint(c.X - r, c.Y, c.Z, 1));
        return pl;
    }

    private static Polyline ArcShape(Arc a)
    {
        if (Math.Abs(a.SweepDegrees) >= 360) return Circle(a.Center, a.Radius);
        var pl = new Polyline();
        pl.Points.Add(new PolyPoint(a.StartPoint.X, a.StartPoint.Y, a.StartPoint.Z, a.Bulge));
        pl.Points.Add(new PolyPoint(a.EndPoint.X, a.EndPoint.Y, a.EndPoint.Z));
        return pl;
    }

    /// <summary>True when `m` acts in the XY plane as rotation, translation, uniform scale and optional mirror, so circles stay circles.</summary>
    public static bool IsSimilarity(Matrix4 m)
    {
        var (a, b, c, d) = (m[0, 0], m[0, 1], m[1, 0], m[1, 1]);
        return Math.Abs(a * b + c * d) < 1e-12 && Math.Abs(a * a + c * c - b * b - d * d) < 1e-12
               && m[0, 2] == 0 && m[1, 2] == 0 && m[2, 0] == 0 && m[2, 1] == 0;
    }

    /// <summary>The polyline under `m`; arcs stay arcs for rotation, translation, uniform scale and mirror, otherwise they are flattened.</summary>
    public static Polyline Apply(Polyline p, Matrix4 m, double tolerance)
    {
        var result = new Polyline { Closed = p.Closed };
        if (IsSimilarity(m))
        {
            var flip = m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0] < 0 ? -1 : 1;
            foreach (var pt in p.Points)
            {
                var q = m.Transform(pt.Position);
                result.Points.Add(new PolyPoint(q.X, q.Y, q.Z, pt.Bulge * flip));
            }
            return result;
        }
        var flat = p.Flatten(tolerance).Select(m.Transform).ToList();
        if (p.Closed && flat.Count > 1) flat.RemoveAt(flat.Count - 1);
        result.Points.AddRange(flat.Select(q => new PolyPoint(q.X, q.Y, q.Z)));
        return result;
    }
}
