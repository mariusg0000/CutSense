// WHAT: Imports Gerber (RS-274X) and Excellon drill files into a new Drawing (io-formats.md, Gerber and
// drill import): one layer per Gerber file with its flashes, traces and regions as polylines, drill hits
// as one point list per tool. Four options (GerberOptions) control flattening and boolean processing.
// HOW: A Gerber file is parsed into dark/clear items. Flashes and regions are closed polylines; a trace
// is an open centre-line polyline that is turned into its outline (Shapes2D.OpenOffset) whenever any
// option is on, because booleans need areas. Clear items are subtracted from the earlier shapes only
// with SubtractLayers. Arcs assume multi-quadrant mode (G75). Not read: macro apertures, G74, Excellon
// slots and zero-suppression variants (fixed 3.3 metric / 2.4 inch digits when no decimal point).
// Unsupported content is reported in GerberImport.Warnings. Values are converted to the drawing units,
// which come from the first file.
using System.Globalization;
using System.Text.RegularExpressions;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Io;

public sealed record GerberOptions(bool Flatten, bool SubtractLayers, bool UnionLayers, bool UnionTraces)
{
    public bool Boolean => Flatten || SubtractLayers || UnionLayers || UnionTraces;
}

public sealed record GerberImport(Drawing Drawing, List<string> Warnings);

public static class GerberFiles
{
    private sealed record Item(bool Dark, Polyline Shape, double Width);

    public static GerberImport Read(IReadOnlyList<string> paths, GerberOptions options, double tolerance = 0.01)
    {
        var warnings = new List<string>();
        var drawing = new Drawing(Path.GetFileNameWithoutExtension(paths[0]));
        var flat = new List<Polyline>();
        var unitsSet = false;
        foreach (var path in paths)
        {
            var name = Path.GetFileName(path);
            var text = File.ReadAllText(path);
            var isGerber = text.Contains("%FS", StringComparison.Ordinal);
            var (mm, items, hits) = isGerber ? ParseGerber(text, warnings, name) : ParseDrill(text);
            if (!unitsSet)
            {
                drawing.Units = mm ? Units.Mm : Units.Inch;
                unitsSet = true;
            }
            var scale = mm == (drawing.Units == Units.Mm) ? 1.0 : mm ? 1 / 25.4 : 25.4;
            if (!isGerber)
            {
                var layer = drawing.AddLayer(Path.GetFileNameWithoutExtension(path));
                foreach (var (tool, points) in hits)
                {
                    var entity = new PointListEntity { Tag = tool };
                    entity.Points.AddRange(points.Select(p => new Point3(p.X * scale, p.Y * scale, 0)));
                    drawing.AddEntity(entity, layer);
                }
                continue;
            }
            var shapes = Process(items, options, scale, tolerance);
            if (options.Flatten) flat.AddRange(shapes);
            else AddShapes(drawing, drawing.AddLayer(Path.GetFileNameWithoutExtension(path)), shapes);
        }
        if (options.Flatten) AddShapes(drawing, drawing.AddLayer("Gerber"), Shapes2D.Union(flat, tolerance));
        if (drawing.Layers.Count > 1) drawing.RemoveLayer(drawing.Layers[0]);
        return new GerberImport(drawing, warnings);
    }

    private static void AddShapes(Drawing drawing, Layer layer, IEnumerable<Polyline> shapes)
    {
        foreach (var s in shapes) drawing.AddEntity(new PolylineEntity().WithShape(s), layer);
    }

    private static PolylineEntity WithShape(this PolylineEntity entity, Polyline shape)
    {
        entity.Shape.Closed = shape.Closed;
        entity.Shape.Points.AddRange(shape.Points);
        return entity;
    }

    private static List<Polyline> Process(List<Item> items, GerberOptions options, double scale, double tolerance)
    {
        var shapes = new List<Polyline>();
        foreach (var item in items)
        {
            var shape = Scaled(item.Shape, scale);
            var outline = item.Shape.Closed || !options.Boolean ? new List<Polyline> { shape }
                : Shapes2D.OpenOffset(shape, item.Width * scale / 2, tolerance);
            if (item.Dark) shapes.AddRange(outline);
            else if (options.SubtractLayers) shapes = Shapes2D.Difference(shapes, outline, tolerance);
        }
        return options.UnionLayers ? Shapes2D.Union(shapes, tolerance) : shapes;
    }

    private static Polyline Scaled(Polyline p, double scale)
    {
        var result = new Polyline { Closed = p.Closed };
        result.Points.AddRange(p.Points.Select(q => q with { X = q.X * scale, Y = q.Y * scale }));
        return result;
    }

    // ---------------------------------------------------------------- Gerber

    private sealed record Aperture(char Kind, double[] Parameters);

    private static readonly Regex Word = new(@"([GXYIJDM])([+-]?\d+)", RegexOptions.Compiled);

    private static (bool Mm, List<Item> Items, List<(string, List<(double X, double Y)>)> Hits) ParseGerber(string text, List<string> warnings, string file)
    {
        var items = new List<Item>();
        var apertures = new Dictionary<int, Aperture>();
        var mm = true;
        int intDigits = 2, decDigits = 4;
        var dark = true;
        var region = false;
        var mode = 1; // 1 linear, 2 clockwise, 3 counter-clockwise
        Aperture? current = null;
        double x = 0, y = 0;
        var path = new Polyline();
        var pathWidth = 0.0;

        void Finish()
        {
            if (path.Points.Count > 1)
            {
                if (region) path.Closed = true;
                items.Add(new Item(dark, path, region ? 0 : pathWidth));
            }
            path = new Polyline();
        }

        double Coord(string digits) => decDigits == 0 ? double.Parse(digits, CultureInfo.InvariantCulture)
            : double.Parse(digits, CultureInfo.InvariantCulture) / Math.Pow(10, decDigits);

        // Each statement inside %...% becomes its own block marked by a leading '%'.
        text = Regex.Replace(text, @"%([^%]*)%", m => string.Concat(m.Groups[1].Value.Split('*', StringSplitOptions.RemoveEmptyEntries)
            .Select(statement => "%" + statement.Trim() + "*")));
        foreach (var raw in text.Split('*'))
        {
            var block = raw.Trim().Replace("\r", "").Replace("\n", "");
            if (block.Length == 0) continue;
            if (block.StartsWith('%'))
            {
                var ext = block[1..];
                if (ext.StartsWith("MOIN")) mm = false;
                else if (ext.StartsWith("MOMM")) mm = true;
                else if (ext.StartsWith("FS"))
                {
                    var m = Regex.Match(ext, @"X(\d)(\d)");
                    if (m.Success) (intDigits, decDigits) = (m.Groups[1].Value[0] - '0', m.Groups[2].Value[0] - '0');
                }
                else if (ext.StartsWith("LP")) { Finish(); dark = ext.StartsWith("LPD"); }
                else if (ext.StartsWith("AM")) warnings.Add($"{file}: macro apertures are not supported.");
                else if (ext.StartsWith("ADD"))
                {
                    var m = Regex.Match(ext, @"^ADD(\d+)([A-Za-z_]\w*)(?:,([\d.X+-]+))?");
                    if (!m.Success) continue;
                    var kind = m.Groups[2].Value;
                    if (kind.Length != 1 || !"CROP".Contains(kind[0])) { warnings.Add($"{file}: aperture {kind} is not supported."); continue; }
                    var values = m.Groups[3].Value.Split('X', StringSplitOptions.RemoveEmptyEntries)
                        .Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    apertures[int.Parse(m.Groups[1].Value)] = new Aperture(kind[0], values);
                }
                continue;
            }
            if (block.StartsWith("G04")) continue;
            double? ix = null, iy = null, ii = null, ij = null;
            int? d = null;
            var stop = false;
            foreach (Match w in Word.Matches(block))
            {
                var digits = w.Groups[2].Value;
                switch (w.Groups[1].Value[0])
                {
                    case 'X': ix = Coord(digits); break;
                    case 'Y': iy = Coord(digits); break;
                    case 'I': ii = Coord(digits); break;
                    case 'J': ij = Coord(digits); break;
                    case 'D': d = int.Parse(digits); break;
                    case 'M': stop = digits.TrimStart('0') == "2"; break;
                    case 'G':
                        switch (int.Parse(digits))
                        {
                            case 1: mode = 1; break;
                            case 2: mode = 2; break;
                            case 3: mode = 3; break;
                            case 36: Finish(); region = true; break;
                            case 37: Finish(); region = false; break;
                            case 74: warnings.Add($"{file}: single-quadrant arcs (G74) are not supported."); break;
                        }
                        break;
                }
            }
            if (stop) break;
            if (d is >= 10) { Finish(); current = apertures.GetValueOrDefault(d.Value); continue; }
            var (px, py) = (x, y);
            x = ix ?? x;
            y = iy ?? y;
            if (d == 2)
            {
                Finish();
            }
            else if (d == 1)
            {
                if (!region && current is null) continue;
                var width = current is { Kind: 'C' or 'R' or 'O' } c && c.Parameters.Length > 0 ? c.Parameters[0] : 0;
                if (path.Points.Count > 0 && !region && width != pathWidth) Finish();
                pathWidth = width;
                if (path.Points.Count == 0) path.Points.Add(new PolyPoint(px, py));
                if (mode != 1) path.Points[^1] = path.Points[^1] with { Bulge = ArcBulge(px, py, x, y, px + (ii ?? 0), py + (ij ?? 0), mode == 3) };
                path.Points.Add(new PolyPoint(x, y));
            }
            else if (d == 3 && current is not null)
            {
                Finish();
                items.Add(new Item(dark, Flash(current, x, y), 0));
            }
        }
        Finish();
        return (mm, items, new());
    }

    /// <summary>Bulge of the arc from (x1,y1) to (x2,y2) around (cx,cy); a full circle is not representable and becomes a half.</summary>
    private static double ArcBulge(double x1, double y1, double x2, double y2, double cx, double cy, bool ccw)
    {
        var a1 = Math.Atan2(y1 - cy, x1 - cx);
        var a2 = Math.Atan2(y2 - cy, x2 - cx);
        var sweep = a2 - a1;
        if (ccw && sweep <= 0) sweep += 2 * Math.PI;
        if (!ccw && sweep >= 0) sweep -= 2 * Math.PI;
        return Math.Tan(sweep / 4);
    }

    private static Polyline Flash(Aperture a, double cx, double cy)
    {
        var p = new Polyline { Closed = true };
        var v = a.Parameters;
        switch (a.Kind)
        {
            case 'C':
                p.Points.Add(new PolyPoint(cx - v[0] / 2, cy, 0, 1));
                p.Points.Add(new PolyPoint(cx + v[0] / 2, cy, 0, 1));
                break;
            case 'R':
                var (hw, hh) = (v[0] / 2, v[1] / 2);
                p.Points.Add(new PolyPoint(cx - hw, cy - hh));
                p.Points.Add(new PolyPoint(cx + hw, cy - hh));
                p.Points.Add(new PolyPoint(cx + hw, cy + hh));
                p.Points.Add(new PolyPoint(cx - hw, cy + hh));
                break;
            case 'O':
                var (w, h) = (v[0], v[1]);
                var r = Math.Min(w, h) / 2;
                if (w >= h)
                {
                    var d = w / 2 - r;
                    p.Points.Add(new PolyPoint(cx - d, cy - r));
                    p.Points.Add(new PolyPoint(cx + d, cy - r, 0, 1));
                    p.Points.Add(new PolyPoint(cx + d, cy + r));
                    p.Points.Add(new PolyPoint(cx - d, cy + r, 0, 1));
                }
                else
                {
                    var d = h / 2 - r;
                    p.Points.Add(new PolyPoint(cx + r, cy - d));
                    p.Points.Add(new PolyPoint(cx + r, cy + d, 0, 1));
                    p.Points.Add(new PolyPoint(cx - r, cy + d));
                    p.Points.Add(new PolyPoint(cx - r, cy - d, 0, 1));
                }
                break;
            default: // P: outer diameter, vertex count, rotation in degrees
                var n = (int)v[1];
                var rot = v.Length > 2 ? v[2] * Math.PI / 180 : 0;
                for (var i = 0; i < n; i++)
                {
                    var angle = rot + 2 * Math.PI * i / n;
                    p.Points.Add(new PolyPoint(cx + v[0] / 2 * Math.Cos(angle), cy + v[0] / 2 * Math.Sin(angle)));
                }
                break;
        }
        return p;
    }

    // --------------------------------------------------------------- Excellon

    private static (bool Mm, List<Item> Items, List<(string Tool, List<(double X, double Y)> Points)> Hits) ParseDrill(string text)
    {
        var mm = !text.Contains("INCH", StringComparison.OrdinalIgnoreCase) && !text.Contains("M72");
        var diameters = new Dictionary<int, double>();
        var hits = new List<(string, List<(double X, double Y)>)>();
        List<(double X, double Y)>? current = null;
        var inHeader = true;
        var fixedDigits = mm ? 1000.0 : 10000.0;
        foreach (var line in text.Split('\n').Select(l => l.Trim()))
        {
            if (line.Length == 0 || line.StartsWith(';')) continue;
            if (line == "%" || line == "M95") { inHeader = false; continue; }
            if (line.StartsWith("M30")) break;
            var tool = Regex.Match(line, @"^T(\d+)(?:C([\d.]+))?");
            if (tool.Success)
            {
                var number = int.Parse(tool.Groups[1].Value);
                if (tool.Groups[2].Success) diameters[number] = double.Parse(tool.Groups[2].Value, CultureInfo.InvariantCulture);
                if (!inHeader || !tool.Groups[2].Success)
                {
                    inHeader = false;
                    current = new List<(double, double)>();
                    hits.Add(($"T{number} D{diameters.GetValueOrDefault(number):0.###}", current));
                }
                continue;
            }
            var hit = Regex.Match(line, @"^X([+-]?[\d.]+)Y([+-]?[\d.]+)");
            if (!hit.Success || current is null) continue;
            double Value(string s) => s.Contains('.') ? double.Parse(s, CultureInfo.InvariantCulture)
                : double.Parse(s, CultureInfo.InvariantCulture) / fixedDigits;
            current.Add((Value(hit.Groups[1].Value), Value(hit.Groups[2].Value)));
        }
        return (mm, new(), hits.Where(h => h.Item2.Count > 0).ToList());
    }
}
