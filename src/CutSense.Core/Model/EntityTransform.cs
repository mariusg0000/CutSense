// WHAT: Bakes a transform into the geometry of an entity, returning a new entity with the same Tag
// (used where entities are copied through a matrix, e.g. DXF block insertion).
// HOW: Curves keep their type when the matrix is a similarity (circles and arcs) or affine (splines);
// otherwise circles and arcs become flattened polylines. Rectangles become polylines. Text keeps its
// fields and carries the matrix as its Transform, because glyph outlines do not exist before the font
// engine runs. The entity's own Transform is applied first.
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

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
            case SurfaceEntity x:
                var surface = new SurfaceEntity();
                surface.Vertices.AddRange(x.Vertices.Select(total.Transform));
                surface.Faces.AddRange(x.Faces);
                result = surface;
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
            case RectangleEntity x when IsTranslation(total):
                result = new RectangleEntity
                {
                    LowerLeft = total.Transform(x.LowerLeft), Width = x.Width, Height = x.Height, CornerRadius = x.CornerRadius,
                };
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
            case BitmapEntity x:
                result = x.Duplicate();
                result.Transform = total;
                break;
            case ScriptEntity x:
                result = CopyScript(x);
                result.Transform = total;
                break;
            default:
                throw new NotSupportedException($"Entity type {e.TypeName} cannot be transformed.");
        }
        result.Tag = e.Tag;
        return result;
    }

    private static ScriptEntity CopyScript(ScriptEntity x)
    {
        var copy = new ScriptEntity { Script = x.Script, ExecuteOnUpdate = x.ExecuteOnUpdate };
        copy.Entities.AddRange(x.Entities.Select(Copy));
        return copy;
    }

    private static bool IsTranslation(Matrix4 m) =>
        m[0, 0] == 1 && m[0, 1] == 0 && m[0, 2] == 0 && m[1, 0] == 0 && m[1, 1] == 1 && m[1, 2] == 0
        && m[2, 0] == 0 && m[2, 1] == 0 && m[2, 2] == 1;

    /// <summary>An exact copy (same type, Transform and Tag, ID 0; visible and ungrouped).</summary>
    public static Entity Copy(Entity e)
    {
        Entity r;
        switch (e)
        {
            case LineEntity x:
                var line = new LineEntity();
                line.Points.AddRange(x.Points);
                r = line;
                break;
            case SurfaceEntity x:
                var surface = new SurfaceEntity();
                surface.Vertices.AddRange(x.Vertices);
                surface.Faces.AddRange(x.Faces);
                r = surface;
                break;
            case PointListEntity x:
                var points = new PointListEntity();
                points.Points.AddRange(x.Points);
                r = points;
                break;
            case PolylineEntity x:
                var pl = new PolylineEntity();
                Fill(pl.Shape, x.Shape);
                r = pl;
                break;
            case CircleEntity x:
                r = new CircleEntity { Center = x.Center, Diameter = x.Diameter };
                break;
            case ArcEntity x:
                r = new ArcEntity { Center = x.Center, Radius = x.Radius, Start = x.Start, Sweep = x.Sweep };
                break;
            case RectangleEntity x:
                r = new RectangleEntity { LowerLeft = x.LowerLeft, Width = x.Width, Height = x.Height, CornerRadius = x.CornerRadius };
                break;
            case RegionEntity x:
                var region = new RegionEntity();
                Fill(region.Outer, x.Outer);
                foreach (var h in x.Holes)
                {
                    var hole = new Polyline();
                    Fill(hole, h);
                    region.Holes.Add(hole);
                }
                r = region;
                break;
            case SplineEntity x:
                var spline = new SplineEntity { Degree = x.Degree };
                spline.ControlPoints.AddRange(x.ControlPoints);
                spline.Weights.AddRange(x.Weights);
                spline.Knots.AddRange(x.Knots);
                r = spline;
                break;
            case TextEntity x:
                r = new TextEntity
                {
                    Text = x.Text, Font = x.Font, Regular = x.Regular, Bold = x.Bold, Italic = x.Italic, Height = x.Height,
                    CharSpace = x.CharSpace, LineSpace = x.LineSpace, Location = x.Location,
                    HorizontalAlignment = x.HorizontalAlignment, VerticalAlignment = x.VerticalAlignment,
                };
                break;
            case BitmapEntity x:
                r = x.Duplicate();
                break;
            case ScriptEntity x:
                r = CopyScript(x);
                break;
            default:
                throw new NotSupportedException($"Entity type {e.TypeName} cannot be copied.");
        }
        r.Tag = e.Tag;
        r.Transform = e.Transform;
        r.Extra = (System.Text.Json.Nodes.JsonObject)e.Extra.DeepClone();
        return r;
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
