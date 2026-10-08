// WHAT: The P1 drawing entity types and their data (cad-entities.md): line, polyline, circle, arc,
// rectangle, point list, text, region and spline, with the common Tag and Transform properties.
// HOW: Entities hold unit-less data in drawing coordinates before the Transform. Id is assigned by
// the Drawing and is 0 while the entity is not in a drawing. Extents() applies the Transform to
// sampled outline points, so rotated or scaled curves report their true extent within the
// tolerance; text extents come from its glyph outlines (TextOutline).
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

public abstract class Entity
{
    public int Id { get; internal set; }
    public string Tag { get; set; } = "";

    /// <summary>Display only: a hidden entity is not drawn, picked, printed or exported, but is still machined.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>ID of the <see cref="EntityGroup"/> this entity belongs to; 0 = none.</summary>
    public int GroupId { get; set; }
    public Matrix4 Transform { get; set; } = Matrix4.Identity;

    /// <summary>Properties of the file this version does not know; written back unchanged.</summary>
    public JsonObject Extra { get; set; } = new();

    public abstract string TypeName { get; }

    /// <summary>Tree label such as "Circle (1)".</summary>
    public string Label => $"{TypeName} ({Id})";

    /// <summary>Outline points before the Transform, curves flattened within `tolerance`.</summary>
    protected abstract IEnumerable<Point3> OutlinePoints(double tolerance);

    public Box3 Extents(double tolerance = 0.01)
    {
        var points = OutlinePoints(tolerance);
        if (!Transform.IsIdentity) points = points.Select(Transform.Transform);
        return Box3.FromPoints(points);
    }
}

public sealed class LineEntity : Entity
{
    public List<Point3> Points { get; } = new();
    public override string TypeName => "Line";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Points;
}

public sealed class PolylineEntity : Entity
{
    public Polyline Shape { get; } = new();
    public override string TypeName => "Polyline";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Shape.Flatten(tolerance);
}

public sealed class CircleEntity : Entity
{
    public Point3 Center { get; set; }
    public double Diameter { get; set; }
    public double Radius => Diameter / 2.0;
    public override string TypeName => "Circle";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) =>
        new Arc(Center, Radius, 0, 360).Flatten(tolerance);
}

public sealed class ArcEntity : Entity
{
    public Point3 Center { get; set; }
    public double Radius { get; set; }
    public double Start { get; set; }
    public double Sweep { get; set; }
    public Arc Geometry => new(Center, Radius, Start, Sweep);
    public override string TypeName => "Arc";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Geometry.Flatten(tolerance);
}

public sealed class RectangleEntity : Entity
{
    public Point3 LowerLeft { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double CornerRadius { get; set; }
    public override string TypeName => "Rectangle";

    /// <summary>Closed counter-clockwise polyline: 4 points, or 8 with arc corners when CornerRadius > 0.</summary>
    public Polyline ToPolyline()
    {
        var (x, y, z) = (LowerLeft.X, LowerLeft.Y, LowerLeft.Z);
        var r = Math.Min(CornerRadius, Math.Min(Width, Height) / 2.0);
        var pl = new Polyline { Closed = true };
        if (r <= 0)
        {
            pl.Points.Add(new PolyPoint(x, y, z));
            pl.Points.Add(new PolyPoint(x + Width, y, z));
            pl.Points.Add(new PolyPoint(x + Width, y + Height, z));
            pl.Points.Add(new PolyPoint(x, y + Height, z));
            return pl;
        }
        var b = Math.Tan(Math.PI / 8.0); // 90 degree corner arc
        var (x2, y2) = (x + Width, y + Height);
        pl.Points.Add(new PolyPoint(x + r, y, z));
        pl.Points.Add(new PolyPoint(x2 - r, y, z, b));
        pl.Points.Add(new PolyPoint(x2, y + r, z));
        pl.Points.Add(new PolyPoint(x2, y2 - r, z, b));
        pl.Points.Add(new PolyPoint(x2 - r, y2, z));
        pl.Points.Add(new PolyPoint(x + r, y2, z, b));
        pl.Points.Add(new PolyPoint(x, y2 - r, z));
        pl.Points.Add(new PolyPoint(x, y + r, z, b));
        return pl;
    }

    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => ToPolyline().Flatten(tolerance);
}

public sealed class PointListEntity : Entity
{
    public List<Point3> Points { get; } = new();
    public override string TypeName => "Point list";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Points;
}

/// <summary>Triangle mesh surface (cad-surface-bitmap.md); Faces holds vertex index triples.</summary>
public sealed class SurfaceEntity : Entity
{
    public List<Point3> Vertices { get; } = new();
    public List<int> Faces { get; } = new();
    public int TriangleCount => Faces.Count / 3;
    public override string TypeName => "Surface";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Vertices;

    public void AddTriangle(Point3 a, Point3 b, Point3 c)
    {
        var n = Vertices.Count;
        Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
        Faces.Add(n); Faces.Add(n + 1); Faces.Add(n + 2);
    }
}

public enum HorizontalAlign { Left, Center, Right }
public enum VerticalAlign { Top, Center, Bottom }

public sealed class TextEntity : Entity
{
    public string Text { get; set; } = "";
    public string Font { get; set; } = "";
    public bool Regular { get; set; } = true;
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public double Height { get; set; }
    public double CharSpace { get; set; } = 1;
    public double LineSpace { get; set; } = 1;
    public Point3 Location { get; set; }
    public HorizontalAlign HorizontalAlignment { get; set; } = HorizontalAlign.Left;
    public VerticalAlign VerticalAlignment { get; set; } = VerticalAlign.Bottom;
    public override string TypeName => "Text";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) =>
        TextOutline.Convert(this, tolerance).SelectMany(p => p.Flatten(tolerance));
}

public sealed class RegionEntity : Entity
{
    public Polyline Outer { get; set; } = new() { Closed = true };
    public List<Polyline> Holes { get; } = new();
    public override string TypeName => "Region";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Outer.Flatten(tolerance);
}

/// <summary>
/// Geometry produced by a C# script (cad-scripting.md). Script and ExecuteOnUpdate are saved; Entities
/// (in the entity's own coordinates, ID 0) are regenerated by running the script and are not saved.
/// </summary>
public sealed class ScriptEntity : Entity
{
    public string Script { get; set; } = "";
    public bool ExecuteOnUpdate { get; set; } = true;
    public List<Entity> Entities { get; } = new();
    public override string TypeName => "Script";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) =>
        Entities.SelectMany(c => EntityConvert.ToPolylines(c, tolerance)).SelectMany(p => p.Flatten(tolerance));
}

public sealed class SplineEntity : Entity
{
    public List<Point3> ControlPoints { get; } = new();
    public List<double> Weights { get; } = new();
    public int Degree { get; set; } = 3;

    /// <summary>Knot vector; empty means clamped uniform.</summary>
    public List<double> Knots { get; } = new();

    public override string TypeName => "Spline";
    protected override IEnumerable<Point3> OutlinePoints(double tolerance) => Flatten(tolerance);

    /// <summary>The curve as points within `tolerance`, before the Transform.</summary>
    public List<Point3> Flatten(double tolerance) => Nurbs.Flatten(ControlPoints, Weights, Degree, Knots, tolerance);
}
