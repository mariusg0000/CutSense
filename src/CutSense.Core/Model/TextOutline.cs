// WHAT: Converts a Text entity into closed outline polylines in drawing coordinates before the entity
// Transform (cad-entities.md, Text): used for extents, as a MOP source and by Explode.
// HOW: Glyph outlines come from SkiaSharp (system fonts, resolved by family name and style flags, the
// default typeface when the family is unknown). Layout runs in em units (em square = 1000) and is
// scaled by Height / 1000, so Height is the em size. Char Space scales each glyph advance, Line Space
// scales the line distance (ascent + descent + leading). Horizontal alignment uses the advance width
// of each line; vertical Bottom puts the last baseline at Location, Top the ascent of the first line,
// Center the middle of the block. Quadratic, conic and cubic segments are flattened to `tolerance`
// (drawing units); contours keep the font's orientation, so holes are recognised by containment.
using System.Collections.Concurrent;
using CutSense.Core.Geometry;
using SkiaSharp;

namespace CutSense.Core.Model;

public static class TextOutline
{
    private const float Em = 1000f;
    // Concurrent: toolpath generation runs off the UI thread (Task.Run in CamTools.Generate) and can
    // resolve text outlines while the UI thread computes extents; tests run test classes in parallel.
    private static readonly ConcurrentDictionary<(string, bool, bool), SKTypeface> Typefaces = new();

    /// <summary>Family used by text entities without a font (option Default Font Family).</summary>
    public static string DefaultFont { get; set; } = "";

    /// <summary>Smallest flattening error in font units, 0 to 2048 (option Text Curve Tolerance).</summary>
    public static double CurveTolerance { get; set; } = 0.01;

    public static List<Polyline> Convert(TextEntity t, double tolerance = 0.01)
    {
        var result = new List<Polyline>();
        if (t.Height <= 0 || string.IsNullOrEmpty(t.Text)) return result;
        var scale = t.Height / Em;
        var flatTolerance = Math.Max(tolerance / scale, CurveTolerance);
        using var font = new SKFont(Typeface(t.Font, t.Bold, t.Italic), Em) { Subpixel = true, Hinting = SKFontHinting.None };
        font.GetFontMetrics(out var metrics);
        double ascent = -metrics.Ascent, descent = metrics.Descent;
        var lineDistance = (ascent + descent + metrics.Leading) * t.LineSpace;

        var lines = t.Text.Replace("\r", "").Split('\n');
        var last = lines.Length - 1;
        var offsetY = t.VerticalAlignment switch
        {
            VerticalAlign.Top => -ascent,
            VerticalAlign.Center => -(ascent - last * lineDistance - descent) / 2,
            _ => last * lineDistance,
        };
        for (var i = 0; i < lines.Length; i++)
        {
            var glyphs = font.GetGlyphs(lines[i]);
            var advances = font.GetGlyphWidths(glyphs).Select(w => w * t.CharSpace).ToArray();
            var width = advances.Sum();
            var x = t.HorizontalAlignment switch { HorizontalAlign.Center => -width / 2, HorizontalAlign.Right => -width, _ => 0.0 };
            var baseline = offsetY - i * lineDistance;
            for (var g = 0; g < glyphs.Length; g++)
            {
                using var path = font.GetGlyphPath(glyphs[g]);
                if (path is not null)
                    AddContours(path, result, x, baseline, scale, t.Location, flatTolerance);
                x += advances[g];
            }
        }
        return result;
    }

    private static SKTypeface Typeface(string family, bool bold, bool italic)
    {
        if (family.Length == 0) family = DefaultFont;
        if (Typefaces.TryGetValue((family, bold, italic), out var cached)) return cached;
        var style = new SKFontStyle(bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
            italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        var typeface = (family.Length > 0 ? SKTypeface.FromFamilyName(family, style) : null) ?? SKTypeface.FromFamilyName(null, style) ?? SKTypeface.Default;
        return Typefaces[(family, bold, italic)] = typeface;
    }

    private static void AddContours(SKPath path, List<Polyline> result, double dx, double dy, double scale, Point3 location, double tolerance)
    {
        var points = new List<SKPoint>();
        void Close()
        {
            if (points.Count > 1 && points[0] == points[^1]) points.RemoveAt(points.Count - 1);
            if (points.Count >= 3)
            {
                var shape = new Polyline { Closed = true };
                // Skia glyph space has y down.
                shape.Points.AddRange(points.Select(p => new PolyPoint(location.X + (p.X + dx) * scale, location.Y + (dy - p.Y) * scale, location.Z)));
                result.Add(shape);
            }
            points.Clear();
        }
        using var it = path.CreateRawIterator();
        var p = new SKPoint[4];
        SKPathVerb verb;
        while ((verb = it.Next(p)) != SKPathVerb.Done)
        {
            switch (verb)
            {
                case SKPathVerb.Move:
                    Close();
                    points.Add(p[0]);
                    break;
                case SKPathVerb.Line:
                    points.Add(p[1]);
                    break;
                case SKPathVerb.Quad:
                    Quad(points, p[0], p[1], p[2], tolerance);
                    break;
                case SKPathVerb.Conic:
                    var quads = SKPath.ConvertConicToQuads(p[0], p[1], p[2], it.ConicWeight(), 2);
                    for (var q = 0; q + 2 < quads.Length; q += 2) Quad(points, quads[q], quads[q + 1], quads[q + 2], tolerance);
                    break;
                case SKPathVerb.Cubic:
                    Cubic(points, p[0], p[1], p[2], p[3], tolerance);
                    break;
                case SKPathVerb.Close:
                    Close();
                    break;
            }
        }
        Close();
    }

    private static void Quad(List<SKPoint> points, SKPoint a, SKPoint b, SKPoint c, double tolerance)
    {
        var d = Math.Sqrt(Math.Pow(a.X - 2 * b.X + c.X, 2) + Math.Pow(a.Y - 2 * b.Y + c.Y, 2));
        var n = Steps(d / 4, tolerance);
        for (var i = 1; i <= n; i++)
        {
            var t = (float)i / n;
            var u = 1 - t;
            points.Add(new SKPoint(u * u * a.X + 2 * u * t * b.X + t * t * c.X, u * u * a.Y + 2 * u * t * b.Y + t * t * c.Y));
        }
    }

    private static void Cubic(List<SKPoint> points, SKPoint a, SKPoint b, SKPoint c, SKPoint d, double tolerance)
    {
        double Second(SKPoint p, SKPoint q, SKPoint r) => Math.Sqrt(Math.Pow(p.X - 2 * q.X + r.X, 2) + Math.Pow(p.Y - 2 * q.Y + r.Y, 2));
        var n = Steps(0.75 * Math.Max(Second(a, b, c), Second(b, c, d)), tolerance);
        for (var i = 1; i <= n; i++)
        {
            var t = (float)i / n;
            var u = 1 - t;
            points.Add(new SKPoint(
                u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X,
                u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y));
        }
    }

    /// <summary>Segments needed so a curve with chord error bound `deviation` stays within `tolerance`.</summary>
    private static int Steps(double deviation, double tolerance) => Math.Clamp((int)Math.Ceiling(Math.Sqrt(deviation / tolerance)), 1, 64);
}
