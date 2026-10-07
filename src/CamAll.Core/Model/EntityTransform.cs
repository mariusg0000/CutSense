// WHAT: Bakes a transform into the geometry of an entity, returning a new entity with the same Tag
// (used where entities are copied through a matrix, e.g. DXF block insertion).
// HOW: Curves keep their type when the matrix is a similarity (circles and arcs) or affine (splines);
// otherwise circles and arcs become flattened polylines. Rectangles become polylines. Text keeps its
// fields and carries the matrix as its Transform, because glyph outlines do not exist before the font
// engine runs. The entity's own Transform is applied first.
using CamAll.Core.Geometry;

namespace CamAll.Core.Model;

public static class EntityTransform
{
    public static Entity Bake(Entity e, Matrix4 m, double tolerance = 0.01)
    {
        var total = m * e.Transform;
        Entity result;
        switch (e)
        {
            case LineEntity x:
                var line = new LineEntity();
                line.Points.AddRange(x.Points.Select(total.Transform));
                result = line;
                break;
            case PointListEntity x:
                var points = new PointListEntity();
                points.Points.AddRange(x.Points.Select(total.Transform));
                result = points;
                break;
            case PolylineEntity x:
                result = new PolylineEntity();
                Fill(((PolylineEntity)result).Shape, EntityConvert.Apply(x.Shape, total, tolerance));
                break;
            case RectangleEntity x:
                result = new PolylineEntity();
                Fill(((PolylineEntity)result).Shape, EntityConvert.Apply(x.ToPolyline(), total, tolerance));
                break;
            case RegionEntity x:
                var region = new RegionEntity { Outer = EntityConvert.Apply(x.Outer, total, tolerance) };
                region.Holes.AddRange(x.Holes.Select(h => EntityConvert.Apply(h, total, tolerance)));
                result = region;
                break;
            case CircleEntity x when EntityConvert.IsSimilarity(total):
                result = new CircleEntity { Center = total.Transform(x.Center), Diameter = x.Diameter * Scale(total) };
                break;
            case ArcEntity x when EntityConvert.IsSimilarity(total):
                result = BakeArc(x, total);
                break;
            case CircleEntity or ArcEntity:
                result = new PolylineEntity();
                Fill(((PolylineEntity)result).Shape, EntityConvert.ToPolylines(WithTransform(e, total), tolerance)[0]);
                break;
            case SplineEntity x:
                var spline = new SplineEntity { Degree = x.Degree };
                spline.ControlPoints.AddRange(x.ControlPoints.Select(total.Transform));
                spline.Weights.AddRange(x.Weights);
                spline.Knots.AddRange(x.Knots);
                result = spline;
                break;
            case TextEntity x:
                result = new TextEntity
                {
                    Text = x.Text, Font = x.Font, Regular = x.Regular, Bold = x.Bold, Italic = x.Italic, Height = x.Height,
                    CharSpace = x.CharSpace, LineSpace = x.LineSpace, Location = x.Location,
                    HorizontalAlignment = x.HorizontalAlignment, VerticalAlignment = x.VerticalAlignment, Transform = total,
                };
                break;
            default:
                throw new NotSupportedException($"Entity type {e.TypeName} cannot be transformed.");
        }
        result.Tag = e.Tag;
        return result;
    }

    private static double Scale(Matrix4 m) => Math.Sqrt(m[0, 0] * m[0, 0] + m[1, 0] * m[1, 0]);

    private static ArcEntity BakeArc(ArcEntity x, Matrix4 m)
    {
        var center = m.Transform(x.Center);
        var start = m.Transform(x.Geometry.StartPoint);
        var mirrored = m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0] < 0;
        return new ArcEntity
        {
            Center = center,
            Radius = x.Radius * Scale(m),
            Start = Math.Atan2(start.Y - center.Y, start.X - center.X) * 180.0 / Math.PI,
            Sweep = mirrored ? -x.Sweep : x.Sweep,
        };
    }

    private static Entity WithTransform(Entity e, Matrix4 m) => e switch
    {
        CircleEntity c => new CircleEntity { Center = c.Center, Diameter = c.Diameter, Transform = m },
        ArcEntity a => new ArcEntity { Center = a.Center, Radius = a.Radius, Start = a.Start, Sweep = a.Sweep, Transform = m },
        _ => throw new ArgumentException("Circle or arc expected."),
    };

    private static void Fill(Polyline target, Polyline source)
    {
        target.Closed = source.Closed;
        target.Points.AddRange(source.Points);
    }
}
