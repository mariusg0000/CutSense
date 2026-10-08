// WHAT: Reads an ASCII DXF file (up to the AutoCAD 2000 level) into a new Drawing (io-formats.md, DXF
// import): layers with colour, LINE, ARC, CIRCLE, LWPOLYLINE, 2D POLYLINE, POINT, SPLINE, TEXT, MTEXT
// and INSERT blocks expanded in place. Unsupported entities are skipped and counted in the result.
// HOW: The file is read as (group code, value) pairs into records; a POLYLINE record collects its
// VERTEX records up to SEQEND. Entities are converted in block coordinates and then baked through the
// accumulated INSERT matrix (translation * rotation * scale * -base point), nested blocks included
// (depth limited). Entities of block layer "0" take the layer of the INSERT. $INSUNITS 1 and 4 map to
// inch and millimetre; other values leave Units null.
using System.Globalization;
using System.Text.RegularExpressions;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Io;

public sealed record DxfImport(Drawing Drawing, Units? Units, int Skipped, string Message);

public static class DxfReader
{
    private const int MaxBlockDepth = 16;

    private sealed class Record
    {
        public Record(string type) => Type = type;
        public string Type { get; }
        public List<(int Code, string Value)> Codes { get; } = new();
        public List<Record> Vertices { get; } = new();

        public string Str(int code, string fallback = "") => Codes.FirstOrDefault(c => c.Code == code).Value ?? fallback;
        public double Num(int code, double fallback = 0) =>
            Codes.Any(c => c.Code == code) ? Parse(Str(code), fallback) : fallback;
        public IEnumerable<double> All(int code) => Codes.Where(c => c.Code == code).Select(c => Parse(c.Value, 0));
        public string Layer => Str(8, "0");
        public Point3 Point(int first = 10) => new(Num(first), Num(first + 10), Num(first + 20));
    }

    private sealed record Block(Point3 Base, List<Record> Entities);

    public static DxfImport Read(string text, string name = "")
    {
        var (sections, insUnits) = ReadSections(text);
        var drawing = new Drawing(name);
        Units? units = insUnits switch { "1" => Units.Inch, "4" => Units.Mm, _ => null };
        if (units is { } u) drawing.Units = u;

        var defaultLayer = drawing.Layers[0];
        foreach (var layer in sections.GetValueOrDefault("TABLES")?.Where(r => r.Type == "LAYER") ?? Enumerable.Empty<Record>())
        {
            var colour = (int)layer.Num(62, 7);
            var added = drawing.AddLayer(layer.Str(2, "0"));
            added.Color = AciColors.ToRgb(Math.Abs(colour));
            added.Visible = colour >= 0;
            added.Locked = ((int)layer.Num(70) & 4) != 0;
        }
        if (drawing.Layers.Count > 1) drawing.RemoveLayer(defaultLayer);
        drawing.SetActiveLayer(drawing.Layers[0]);

        var blocks = new Dictionary<string, Block>(StringComparer.OrdinalIgnoreCase);
        Block? open = null;
        foreach (var r in sections.GetValueOrDefault("BLOCKS") ?? new List<Record>())
        {
            if (r.Type == "BLOCK") blocks[r.Str(2)] = open = new Block(r.Point(), new List<Record>());
            else if (r.Type == "ENDBLK") open = null;
            else open?.Entities.Add(r);
        }

        var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var r in sections.GetValueOrDefault("ENTITIES") ?? new List<Record>())
            Convert(drawing, r, Matrix4.Identity, r.Layer, blocks, skipped, 0);

        var count = skipped.Values.Sum();
        var message = count == 0 ? "" : $"{count} unsupported entities skipped: " + string.Join(", ", skipped.Select(s => $"{s.Key} ({s.Value})")) + ".";
        return new DxfImport(drawing, units, count, message);
    }

    /// <summary>Records per section name, and the $INSUNITS value of the header ("" when absent).</summary>
    private static (Dictionary<string, List<Record>> Sections, string InsUnits) ReadSections(string text)
    {
        var sections = new Dictionary<string, List<Record>>();
        var lines = text.Split('\n');
        string? section = null, variable = null;
        var insUnits = "";
        var awaitingName = false;
        List<Record>? list = null;
        Record? record = null, polyline = null;
        for (var i = 0; i + 1 < lines.Length; i += 2)
        {
            if (!int.TryParse(lines[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)) continue;
            var value = lines[i + 1].TrimEnd('\r');
            if (code == 0)
            {
                value = value.Trim();
                record = null;
                if (value == "EOF") break;
                if (value == "SECTION") awaitingName = true;
                else if (value == "ENDSEC") (section, list) = (null, null);
                else if (value == "SEQEND") polyline = null;
                else if (list is not null)
                {
                    record = new Record(value);
                    if (value == "VERTEX" && polyline is not null) polyline.Vertices.Add(record);
                    else
                    {
                        list.Add(record);
                        polyline = value == "POLYLINE" ? record : null;
                    }
                }
            }
            else if (awaitingName && code == 2)
            {
                section = value.Trim();
                list = sections[section] = new List<Record>();
                awaitingName = false;
            }
            else if (section == "HEADER")
            {
                if (code == 9) variable = value.Trim();
                else if (code == 70 && variable == "$INSUNITS") insUnits = value.Trim();
            }
            else
            {
                record?.Codes.Add((code, value.Trim()));
            }
        }
        return (sections, insUnits);
    }

    private static void Convert(Drawing drawing, Record r, Matrix4 m, string layerName, Dictionary<string, Block> blocks,
        SortedDictionary<string, int> skipped, int depth)
    {
        if (r.Type == "INSERT")
        {
            if (!blocks.TryGetValue(r.Str(2), out var block) || depth >= MaxBlockDepth) { Skip(skipped, "INSERT"); return; }
            var insert = Matrix4.Translation(r.Num(10), r.Num(20), r.Num(30)) * Matrix4.RotationZ(r.Num(50))
                         * Matrix4.Scale(r.Num(41, 1), r.Num(42, 1), r.Num(43, 1))
                         * Matrix4.Translation(-block.Base.X, -block.Base.Y, -block.Base.Z);
            foreach (var inner in block.Entities)
                Convert(drawing, inner, m * insert, inner.Layer == "0" ? layerName : inner.Layer, blocks, skipped, depth + 1);
            return;
        }
        var entities = ToEntities(r);
        if (entities is null) { Skip(skipped, r.Type); return; }
        var layer = drawing.Layers.FirstOrDefault(l => l.Name == layerName) ?? drawing.AddLayer(layerName);
        foreach (var e in entities) drawing.AddEntity(m.IsIdentity ? e : EntityTransform.Bake(e, m), layer);
    }

    private static void Skip(SortedDictionary<string, int> skipped, string type) =>
        skipped[type] = skipped.GetValueOrDefault(type) + 1;

    /// <summary>The CutSense entities of a record in its own coordinates, or null when the type is not supported.</summary>
    private static List<Entity>? ToEntities(Record r)
    {
        switch (r.Type)
        {
            case "LINE":
                var line = new LineEntity();
                line.Points.Add(r.Point(10));
                line.Points.Add(r.Point(11));
                return new List<Entity> { line };
            case "CIRCLE":
                return new List<Entity> { new CircleEntity { Center = r.Point(), Diameter = r.Num(40) * 2 } };
            case "ARC":
                var sweep = r.Num(51) - r.Num(50);
                while (sweep <= 0) sweep += 360;
                return new List<Entity> { new ArcEntity { Center = r.Point(), Radius = r.Num(40), Start = r.Num(50), Sweep = sweep } };
            case "POINT":
                var point = new PointListEntity();
                point.Points.Add(r.Point());
                return new List<Entity> { point };
            case "LWPOLYLINE":
                return new List<Entity> { LightPolyline(r) };
            case "POLYLINE":
                return HeavyPolyline(r);
            case "SPLINE":
                return Spline(r);
            case "TEXT":
                return new List<Entity> { Text(r) };
            case "MTEXT":
                return new List<Entity> { MultilineText(r) };
            default:
                return null;
        }
    }

    private static PolylineEntity LightPolyline(Record r)
    {
        var entity = new PolylineEntity();
        entity.Shape.Closed = ((int)r.Num(70) & 1) != 0;
        var z = r.Num(38);
        double x = 0;
        var pending = false;
        foreach (var (code, value) in r.Codes)
        {
            if (code == 10)
            {
                x = Parse(value, 0);
                pending = true;
            }
            else if (code == 20 && pending)
            {
                entity.Shape.Points.Add(new PolyPoint(x, Parse(value, 0), z));
            }
            else if (code == 42 && entity.Shape.Points.Count > 0)
            {
                var last = entity.Shape.Points[^1];
                entity.Shape.Points[^1] = last with { Bulge = Parse(value, 0) };
            }
        }
        return entity;
    }

    private static List<Entity>? HeavyPolyline(Record r)
    {
        if (((int)r.Num(70) & (16 | 64)) != 0) return null; // polygon and polyface meshes are surfaces (P2)
        var entity = new PolylineEntity();
        entity.Shape.Closed = ((int)r.Num(70) & 1) != 0;
        foreach (var v in r.Vertices.Where(v => ((int)v.Num(70) & 16) == 0))
            entity.Shape.Points.Add(new PolyPoint(v.Num(10), v.Num(20), v.Num(30), v.Num(42)));
        return new List<Entity> { entity };
    }

    private static List<Entity> Spline(Record r)
    {
        var spline = new SplineEntity { Degree = (int)r.Num(71, 3) };
        var xs = r.All(10).ToList();
        var ys = r.All(20).ToList();
        var zs = r.All(30).ToList();
        var fit = xs.Count == 0;
        if (fit)
        {
            (xs, ys, zs) = (r.All(11).ToList(), r.All(21).ToList(), r.All(31).ToList());
            spline.Degree = 1;
        }
        for (var i = 0; i < Math.Min(xs.Count, ys.Count); i++)
            spline.ControlPoints.Add(new Point3(xs[i], ys[i], i < zs.Count ? zs[i] : 0));
        spline.Weights.AddRange(r.All(41));
        if (!fit) spline.Knots.AddRange(r.All(40));
        if (spline.Weights.Count != spline.ControlPoints.Count) spline.Weights.Clear();
        return new List<Entity> { spline };
    }

    private static TextEntity Text(Record r)
    {
        var horizontal = (int)r.Num(72);
        var vertical = (int)r.Num(73);
        var aligned = (horizontal != 0 || vertical != 0) && horizontal < 3;
        var location = aligned ? r.Point(11) : r.Point(10);
        var text = new TextEntity
        {
            Text = r.Str(1),
            Height = r.Num(40),
            Location = location,
            HorizontalAlignment = horizontal == 1 ? HorizontalAlign.Center : horizontal == 2 ? HorizontalAlign.Right : HorizontalAlign.Left,
            VerticalAlignment = vertical == 3 ? VerticalAlign.Top : vertical == 2 ? VerticalAlign.Center : VerticalAlign.Bottom,
        };
        Rotate(text, r.Num(50));
        return text;
    }

    private static TextEntity MultilineText(Record r)
    {
        var raw = string.Concat(r.Codes.Where(c => c.Code == 3).Select(c => c.Value)) + r.Str(1);
        raw = Regex.Replace(raw, @"\\[A-Za-z][^;\\]*;", "");
        raw = raw.Replace("\\P", "\n").Replace("\\~", " ").Replace("{", "").Replace("}", "").Replace("\\\\", "\\");
        var attachment = (int)r.Num(71, 1);
        var text = new TextEntity
        {
            Text = raw,
            Height = r.Num(40),
            Location = r.Point(),
            HorizontalAlignment = (attachment - 1) % 3 == 1 ? HorizontalAlign.Center : (attachment - 1) % 3 == 2 ? HorizontalAlign.Right : HorizontalAlign.Left,
            VerticalAlignment = (attachment - 1) / 3 == 1 ? VerticalAlign.Center : (attachment - 1) / 3 == 2 ? VerticalAlign.Bottom : VerticalAlign.Top,
        };
        var angle = r.Codes.Any(c => c.Code == 11) ? Math.Atan2(r.Num(21), r.Num(11)) * 180 / Math.PI : r.Num(50);
        Rotate(text, angle);
        return text;
    }

    private static void Rotate(TextEntity text, double degrees)
    {
        if (degrees == 0) return;
        var l = text.Location;
        text.Transform = Matrix4.Translation(l.X, l.Y, l.Z) * Matrix4.RotationZ(degrees) * Matrix4.Translation(-l.X, -l.Y, -l.Z);
    }

    private static double Parse(string value, double fallback) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback;
}
