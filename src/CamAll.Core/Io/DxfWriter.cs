// WHAT: Writes the visible layers of a drawing as an AC1009 (AutoCAD R11/R12) DXF file (io-formats.md,
// DXF export), the oldest widely accepted level.
// HOW: Layers keep name and nearest ACI colour. AC1009 has no spline, rectangle or region: those, and
// circles or arcs under a transform that is not a similarity, become POLYLINE entities (arcs as
// bulges). Text stays a TEXT entity when its transform is a translation; other text transforms need
// glyph outlines and are reported in Warnings instead of written. Numbers use the invariant culture.
using System.Globalization;
using System.Text;
using CamAll.Core.Geometry;
using CamAll.Core.Model;

namespace CamAll.Core.Io;

public sealed record DxfExport(string Text, List<string> Warnings);

public static class DxfWriter
{
    public static DxfExport Write(Drawing drawing, double tolerance = 0.01)
    {
        var warnings = new List<string>();
        var w = new StringBuilder();
        var layers = drawing.Layers.Where(l => l.Visible).ToList();

        Pair(w, 0, "SECTION"); Pair(w, 2, "HEADER");
        Pair(w, 9, "$ACADVER"); Pair(w, 1, "AC1009");
        Pair(w, 9, "$INSUNITS"); Pair(w, 70, drawing.Units == Units.Inch ? "1" : "4");
        Pair(w, 0, "ENDSEC");

        Pair(w, 0, "SECTION"); Pair(w, 2, "TABLES");
        Pair(w, 0, "TABLE"); Pair(w, 2, "LTYPE"); Pair(w, 70, "1");
        Pair(w, 0, "LTYPE"); Pair(w, 2, "CONTINUOUS"); Pair(w, 70, "0"); Pair(w, 3, "Solid line"); Pair(w, 72, "65"); Pair(w, 73, "0"); Pair(w, 40, "0");
        Pair(w, 0, "ENDTAB");
        Pair(w, 0, "TABLE"); Pair(w, 2, "LAYER"); Pair(w, 70, layers.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var layer in layers)
        {
            Pair(w, 0, "LAYER"); Pair(w, 2, LayerName(layer)); Pair(w, 70, "0");
            Pair(w, 62, AciColors.Nearest(layer.Color).ToString(CultureInfo.InvariantCulture)); Pair(w, 6, "CONTINUOUS");
        }
        Pair(w, 0, "ENDTAB");
        Pair(w, 0, "ENDSEC");

        Pair(w, 0, "SECTION"); Pair(w, 2, "ENTITIES");
        foreach (var layer in layers)
            foreach (var e in layer.Entities)
                WriteEntity(w, LayerName(layer), e, tolerance, warnings);
        Pair(w, 0, "ENDSEC");
        Pair(w, 0, "EOF");
        return new DxfExport(w.ToString(), warnings);
    }

    private static string LayerName(Layer layer)
    {
        var name = new string(layer.Name.Select(c => "<>/\\\":;?*|=`".Contains(c) || c < ' ' ? '_' : c).ToArray());
        return name.Length == 0 ? "0" : name;
    }

    private static void WriteEntity(StringBuilder w, string layer, Entity e, double tolerance, List<string> warnings)
    {
        switch (e)
        {
            case LineEntity { Points.Count: 2 } x:
                Pair(w, 0, "LINE"); Pair(w, 8, layer);
                Point(w, 10, e.Transform.Transform(x.Points[0]));
                Point(w, 11, e.Transform.Transform(x.Points[1]));
                break;
            case PointListEntity x:
                foreach (var p in x.Points)
                {
                    Pair(w, 0, "POINT"); Pair(w, 8, layer);
                    Point(w, 10, e.Transform.Transform(p));
                }
                break;
            case CircleEntity or ArcEntity when EntityConvert.IsSimilarity(e.Transform):
                var baked = EntityTransform.Bake(e, Matrix4.Identity);
                Pair(w, 0, baked is CircleEntity ? "CIRCLE" : "ARC"); Pair(w, 8, layer);
                if (baked is CircleEntity c)
                {
                    Point(w, 10, c.Center);
                    Pair(w, 40, Num(c.Radius));
                }
                else
                {
                    var a = (ArcEntity)baked;
                    var (start, end) = a.Sweep >= 0 ? (a.Start, a.Start + a.Sweep) : (a.Start + a.Sweep, a.Start);
                    Point(w, 10, a.Center);
                    Pair(w, 40, Num(a.Radius));
                    Pair(w, 50, Num(Normalize(start)));
                    Pair(w, 51, Num(Normalize(end)));
                }
                break;
            case TextEntity x:
                WriteText(w, layer, x, warnings);
                break;
            default:
                foreach (var shape in EntityConvert.ToPolylines(e, tolerance)) WritePolyline(w, layer, shape);
                break;
        }
    }

    private static void WriteText(StringBuilder w, string layer, TextEntity x, List<string> warnings)
    {
        var m = x.Transform;
        var translationOnly = m[0, 0] == 1 && m[1, 1] == 1 && m[0, 1] == 0 && m[1, 0] == 0 && m[2, 2] == 1;
        if (!translationOnly)
        {
            warnings.Add($"{x.Label}: text with a rotation or scale is not exported; convert it to polylines first.");
            return;
        }
        var location = m.Transform(x.Location);
        var lines = x.Text.Replace("\r", "").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var at = new Point3(location.X, location.Y - i * x.Height * 1.5 * x.LineSpace, location.Z);
            var horizontal = x.HorizontalAlignment switch { HorizontalAlign.Center => 1, HorizontalAlign.Right => 2, _ => 0 };
            var vertical = x.VerticalAlignment switch { VerticalAlign.Top => 3, VerticalAlign.Center => 2, _ => 0 };
            Pair(w, 0, "TEXT"); Pair(w, 8, layer);
            Point(w, 10, at);
            Pair(w, 40, Num(x.Height));
            Pair(w, 1, lines[i]);
            if (horizontal != 0 || vertical != 0)
            {
                Pair(w, 72, horizontal.ToString(CultureInfo.InvariantCulture));
                Point(w, 11, at);
                Pair(w, 73, vertical.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private static void WritePolyline(StringBuilder w, string layer, Polyline shape)
    {
        Pair(w, 0, "POLYLINE"); Pair(w, 8, layer); Pair(w, 66, "1");
        Pair(w, 70, shape.Closed ? "1" : "0");
        foreach (var p in shape.Points)
        {
            Pair(w, 0, "VERTEX"); Pair(w, 8, layer);
            Point(w, 10, p.Position);
            if (p.Bulge != 0) Pair(w, 42, Num(p.Bulge));
        }
        Pair(w, 0, "SEQEND"); Pair(w, 8, layer);
    }

    private static double Normalize(double degrees)
    {
        var d = degrees % 360;
        return d < 0 ? d + 360 : d;
    }

    private static void Point(StringBuilder w, int code, Point3 p)
    {
        Pair(w, code, Num(p.X));
        Pair(w, code + 10, Num(p.Y));
        Pair(w, code + 20, Num(p.Z));
    }

    private static string Num(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static void Pair(StringBuilder w, int code, string value) => w.Append(code).Append('\n').Append(value).Append('\n');
}
