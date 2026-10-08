// WHAT: Print output (ui-viewport.md, Printing): the visible layers of a drawing seen from above, scaled
// to fit an A4 page inside the margins, written as a one-page PDF with the layer colours and pen widths.
// HOW: Hand-written PDF with a single content stream of stroked paths (no fonts, no images); the page
// background is not drawn. Entities are flattened with ToPolylines; the scale is page mm per drawing
// unit (25.4 for inch drawings gives true size when it fits, otherwise the drawing is shrunk to fit).
using System.Globalization;
using System.Text;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Io;

public static class PrintPdf
{
    private const double A4Short = 210, A4Long = 297, PointsPerMm = 72 / 25.4;

    /// <summary>The PDF bytes; null when nothing visible can be printed.</summary>
    public static byte[]? Build(Drawing drawing, Options o)
    {
        var strokes = new List<(Rgb Color, double Pen, IReadOnlyList<Geometry.Point3> Points)>();
        foreach (var layer in drawing.Layers.Where(l => l.Visible))
            foreach (var e in layer.Entities.Where(e => e.Visible))
                foreach (var p in EntityConvert.ToPolylines(e))
                {
                    var pts = p.Flatten(0.01);
                    if (pts.Count >= 2) strokes.Add((layer.Color, layer.PenWidth, pts));
                }
        if (strokes.Count == 0) return null;

        var (minX, minY) = (strokes.Min(s => s.Points.Min(p => p.X)), strokes.Min(s => s.Points.Min(p => p.Y)));
        var (maxX, maxY) = (strokes.Max(s => s.Points.Max(p => p.X)), strokes.Max(s => s.Points.Max(p => p.Y)));
        var landscape = o.PrintPageOrientation == PrintOrientation.Landscape;
        var (pageW, pageH) = landscape ? (A4Long, A4Short) : (A4Short, A4Long);
        var (areaW, areaH) = (pageW - o.PrintMarginLeft - o.PrintMarginRight, pageH - o.PrintMarginTop - o.PrintMarginBottom);
        if (areaW <= 0 || areaH <= 0) return null;

        var unitMm = drawing.Units == Units.Inch ? 25.4 : 1;
        var (w, h) = (Math.Max(maxX - minX, 1e-9) * unitMm, Math.Max(maxY - minY, 1e-9) * unitMm);
        var scale = Math.Min(Math.Min(areaW / w, areaH / h), 1) * unitMm; // never enlarge beyond true size
        var (offX, offY) = (o.PrintMarginLeft + (areaW - w * scale / unitMm) / 2, o.PrintMarginBottom + (areaH - h * scale / unitMm) / 2);

        string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        string X(double x) => N((offX + (x - minX) * scale) * PointsPerMm);
        string Y(double y) => N((offY + (y - minY) * scale) * PointsPerMm);

        var content = new StringBuilder("1 J 1 j\n");
        foreach (var (color, pen, pts) in strokes)
        {
            content.Append(N(pen * unitMm * o.PrintLineWidthScale * PointsPerMm)).Append(" w ").Append(Colour(color, o)).Append(" RG\n");
            content.Append(X(pts[0].X)).Append(' ').Append(Y(pts[0].Y)).Append(" m\n");
            foreach (var p in pts.Skip(1)) content.Append(X(p.X)).Append(' ').Append(Y(p.Y)).Append(" l\n");
            content.Append("S\n");
        }
        if (o.PrintBorderSize > 0)
            content.Append(N(o.PrintBorderSize * PointsPerMm)).Append(" w 0 0 0 RG ")
                .Append(N(o.PrintMarginLeft * PointsPerMm)).Append(' ').Append(N(o.PrintMarginBottom * PointsPerMm)).Append(' ')
                .Append(N(areaW * PointsPerMm)).Append(' ').Append(N(areaH * PointsPerMm)).Append(" re S\n");

        return Pdf(N(pageW * PointsPerMm), N(pageH * PointsPerMm), content.ToString());
    }

    /// <summary>PDF colour operands; white is the page colour, so it prints black in every mode.</summary>
    private static string Colour(Rgb c, Options o)
    {
        if (o.PrintColor == PrintColor.BlackAndWhite || c == new Rgb(255, 255, 255)) return "0 0 0";
        if (o.PrintColor == PrintColor.Monochrome)
        {
            var g = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
            var s = g.ToString("0.###", CultureInfo.InvariantCulture);
            return $"{s} {s} {s}";
        }
        return string.Join(' ', new[] { c.R, c.G, c.B }.Select(v => (v / 255.0).ToString("0.###", CultureInfo.InvariantCulture)));
    }

    private static byte[] Pdf(string width, string height, string content)
    {
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {width} {height}] /Contents 4 0 R >>",
            $"<< /Length {content.Length} >>\nstream\n{content}endstream",
        };
        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(sb.Length);
            sb.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }
        var xref = sb.Length;
        sb.Append("xref\n0 ").Append(objects.Length + 1).Append("\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append(o.ToString("0000000000")).Append(" 00000 n \n");
        sb.Append("trailer\n<< /Size ").Append(objects.Length + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
        return Encoding.Latin1.GetBytes(sb.ToString());
    }
}
