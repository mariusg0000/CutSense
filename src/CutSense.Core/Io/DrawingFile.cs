// WHAT: Reads and writes the native `.cts` file: UTF-8 JSON with a format version, the drawing
// properties, layers and entities (document-model.md, "Native file format"). Machining content
// joins the file with the MOP model.
// HOW: Output is deterministic: keys sorted at every level, invariant number format, "\n" newlines,
// so two saves of an unchanged drawing are byte-identical. Properties this version does not know
// stay in `Extra` objects and are written back. A newer major format version is rejected.
using System.Text.Json;
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using static CutSense.Core.Io.JsonUtil;

namespace CutSense.Core.Io;

public sealed class FileFormatException : Exception
{
    public FileFormatException(string message) : base(message) { }
}

public static class DrawingFile
{
    public const int MajorVersion = 1;
    public const int MinorVersion = 0;

    // ---------------------------------------------------------------- write

    public static string ToJson(Drawing d)
    {
        var root = Merge(d.Extra, new JsonObject
        {
            ["formatVersion"] = $"{MajorVersion}.{MinorVersion}",
            ["name"] = d.Name,
            ["tag"] = d.Tag,
            ["script"] = d.Script,
            ["units"] = d.Units.ToString(),
            ["showToolpaths"] = d.ShowToolpaths,
            ["showRapids"] = d.ShowRapids,
            ["showDirectionVectors"] = d.ShowDirectionVectors,
            ["showToolpathNormals"] = d.ShowToolpathNormals,
            ["showCutWidths"] = d.ShowCutWidths,
            ["showNests"] = d.ShowNests,
            ["showStock"] = d.ShowStock,
            ["toolpathVisibility"] = d.ToolpathVisibility.ToString(),
            ["cacheConflictAction"] = d.CacheConflictAction.ToString(),
            ["lastEntityId"] = d.LastEntityId,
            ["lastGroupId"] = d.LastGroupId,
            ["lastLayerId"] = d.LastLayerId,
            ["groups"] = new JsonArray(d.Groups.Where(g => d.GroupMembers(g).Any()).Select(g => (JsonNode)new JsonObject { ["id"] = g.Id, ["name"] = g.Name }).ToArray()),
            ["activeLayer"] = d.Layers.IndexOf(d.ActiveLayer),
            ["layers"] = new JsonArray(d.Layers.Select(LayerToJson).ToArray()),
            ["machining"] = MachiningJson.ToJson(d.Machining),
        });
        return Sorted(root)!.ToJsonString(Options) + "\n";
    }

    private static JsonNode LayerToJson(Layer l) => Merge(l.Extra, new JsonObject
    {
        ["id"] = l.Id,
        ["name"] = l.Name,
        ["color"] = l.Color.ToString(),
        ["alpha"] = l.Alpha,
        ["penWidth"] = l.PenWidth,
        ["visible"] = l.Visible,
        ["locked"] = l.Locked,
        ["tag"] = l.Tag,
        ["script"] = l.Script,
        ["entities"] = new JsonArray(l.Entities.Select(EntityToJson).ToArray()),
    });

    internal static JsonNode EntityToJson(Entity e)
    {
        var o = new JsonObject { ["id"] = e.Id, ["type"] = e.TypeName, ["tag"] = e.Tag };
        if (!e.Visible) o["visible"] = false;
        if (e.GroupId != 0) o["group"] = e.GroupId;
        if (!e.Transform.IsIdentity) o["transform"] = new JsonArray(e.Transform.ToArray().Select(v => (JsonNode)v).ToArray());
        switch (e)
        {
            case LineEntity x: o["points"] = Points(x.Points); break;
            case PointListEntity x: o["points"] = Points(x.Points); break;
            case SurfaceEntity x: o["vertices"] = Points(x.Vertices); o["faces"] = new JsonArray(x.Faces.Select(v => (JsonNode)v).ToArray()); break;
            case PolylineEntity x: o["closed"] = x.Shape.Closed; o["points"] = PolyPoints(x.Shape); break;
            case CircleEntity x: o["center"] = Pt(x.Center); o["diameter"] = x.Diameter; break;
            case ArcEntity x: o["center"] = Pt(x.Center); o["radius"] = x.Radius; o["start"] = x.Start; o["sweep"] = x.Sweep; break;
            case RectangleEntity x:
                o["lowerLeft"] = Pt(x.LowerLeft); o["width"] = x.Width; o["height"] = x.Height; o["cornerRadius"] = x.CornerRadius; break;
            case TextEntity x:
                o["text"] = x.Text; o["font"] = x.Font; o["regular"] = x.Regular; o["bold"] = x.Bold; o["italic"] = x.Italic;
                o["height"] = x.Height; o["charSpace"] = x.CharSpace; o["lineSpace"] = x.LineSpace; o["location"] = Pt(x.Location);
                o["horizontalAlignment"] = x.HorizontalAlignment.ToString(); o["verticalAlignment"] = x.VerticalAlignment.ToString(); break;
            case RegionEntity x:
                o["outer"] = PolyPoints(x.Outer);
                o["holes"] = new JsonArray(x.Holes.Select(PolyPoints).ToArray()); break;
            case SplineEntity x:
                o["controlPoints"] = Points(x.ControlPoints);
                o["weights"] = new JsonArray(x.Weights.Select(v => (JsonNode)v).ToArray());
                o["degree"] = x.Degree;
                o["knots"] = new JsonArray(x.Knots.Select(v => (JsonNode)v).ToArray());
                break;
            case BitmapEntity x:
                o["source"] = x.Source; o["position"] = Pt(x.Position); o["width"] = x.Width; o["height"] = x.Height;
                o["threshold"] = x.Threshold; o["invert"] = x.Invert; o["smoothing"] = x.Smoothing; o["smoothPixels"] = x.SmoothPixels;
                o["displayBitmap"] = x.DisplayBitmap; o["displayVectors"] = x.DisplayVectors; break;
            case ScriptEntity x: o["script"] = x.Script; o["executeOnUpdate"] = x.ExecuteOnUpdate; break;
            default: throw new NotSupportedException(e.GetType().Name);
        }
        return Merge(e.Extra, o);
    }

    private static JsonArray Pt(Point3 p) => new(p.X, p.Y, p.Z);
    private static JsonArray Points(IEnumerable<Point3> pts) => new(pts.Select(Pt).ToArray<JsonNode?>());
    private static JsonArray PolyPoints(Polyline pl) =>
        new(pl.Points.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z, p.Bulge)).ToArray());

    // ----------------------------------------------------------------- read

    public static Drawing FromJson(string json)
    {
        var root = ParseFile(json, MajorVersion);

        var d = new Drawing(Str(root, "name", ""));
        d.Layers.Clear();
        d.Tag = Str(root, "tag", "");
        d.Script = Str(root, "script", "");
        d.Units = Enum.Parse<Units>(Str(root, "units", nameof(Units.Mm)));
        d.ShowToolpaths = Bool(root, "showToolpaths", true);
        d.ShowRapids = Bool(root, "showRapids", true);
        d.ShowDirectionVectors = Bool(root, "showDirectionVectors", false);
        d.ShowToolpathNormals = Bool(root, "showToolpathNormals", false);
        d.ShowCutWidths = Bool(root, "showCutWidths", false);
        d.ShowNests = Bool(root, "showNests", true);
        d.ShowStock = Bool(root, "showStock", true);
        d.ToolpathVisibility = Enum.Parse<ToolpathVisibility>(Str(root, "toolpathVisibility", nameof(ToolpathVisibility.All)));
        d.CacheConflictAction = Enum.Parse<CacheConflictAction>(Str(root, "cacheConflictAction", nameof(CacheConflictAction.Unspecified)));
        var lastId = Int(root, "lastEntityId", 0);
        var active = Int(root, "activeLayer", 0);
        var layers = Take(root, "layers") as JsonArray ?? throw new FileFormatException("The file has no layers.");
        foreach (var node in layers) ReadLayer(d, node as JsonObject ?? throw new FileFormatException("Invalid layer."));
        if (d.Layers.Count == 0) throw new FileFormatException("The file has no layers.");
        d.SetActiveLayer(d.Layers[Math.Clamp(active, 0, d.Layers.Count - 1)]);
        if (Take(root, "machining") is JsonObject machining) d.Machining = MachiningJson.FromJson(machining);
        d.LastEntityId = lastId;
        d.LastGroupId = Int(root, "lastGroupId", 0);
        d.LastLayerId = Math.Max(d.LastLayerId, Int(root, "lastLayerId", 0));
        if (Take(root, "groups") is JsonArray groups)
            foreach (var g in groups.OfType<JsonObject>()) d.Groups.Add(new EntityGroup(Int(g, "id", 0), Str(g, "name", "")));
        foreach (var e in d.AllEntities.Where(e => d.FindGroup(e.GroupId) is null)) e.GroupId = 0;
        d.LastGroupId = Math.Max(d.LastGroupId, d.Groups.Select(g => g.Id).DefaultIfEmpty().Max());
        d.Extra = root;
        return d;
    }

    private static void ReadLayer(Drawing d, JsonObject o)
    {
        var layer = new Layer(Str(o, "name", ""))
        {
            Id = Int(o, "id", 0),
            Color = ParseColor(Str(o, "color", "#FFFFFF")),
            Alpha = Num(o, "alpha", 1),
            PenWidth = Num(o, "penWidth", 0),
            Visible = Bool(o, "visible", true),
            Locked = Bool(o, "locked", false),
            Tag = Str(o, "tag", ""),
            Script = Str(o, "script", ""),
        };
        var entities = Take(o, "entities") as JsonArray ?? new JsonArray();
        layer.Extra = o;
        d.Register(layer);
        d.Layers.Add(layer);
        foreach (var node in entities)
            d.AddEntity(ReadEntity(node as JsonObject ?? throw new FileFormatException("Invalid entity.")), layer);
    }

    internal static Entity EntityFromJson(JsonObject o) => ReadEntity(o);

    private static Entity ReadEntity(JsonObject o)
    {
        var id = Int(o, "id", 0);
        var type = Str(o, "type", "");
        Entity e;
        switch (type)
        {
            case "Line": { var x = new LineEntity(); x.Points.AddRange(ReadPoints(o, "points")); e = x; break; }
            case "Point list": { var x = new PointListEntity(); x.Points.AddRange(ReadPoints(o, "points")); e = x; break; }
            case "Surface":
                {
                    var x = new SurfaceEntity();
                    x.Vertices.AddRange(ReadPoints(o, "vertices"));
                    foreach (var f in Take(o, "faces") as JsonArray ?? new JsonArray()) x.Faces.Add(f!.GetValue<int>());
                    e = x;
                    break;
                }
            case "Polyline": { var x = new PolylineEntity(); ReadPolyline(x.Shape, Take(o, "points"), Bool(o, "closed", false)); e = x; break; }
            case "Circle": e = new CircleEntity { Center = ReadPt(o, "center"), Diameter = Num(o, "diameter", 0) }; break;
            case "Arc": e = new ArcEntity { Center = ReadPt(o, "center"), Radius = Num(o, "radius", 0), Start = Num(o, "start", 0), Sweep = Num(o, "sweep", 0) }; break;
            case "Rectangle":
                e = new RectangleEntity { LowerLeft = ReadPt(o, "lowerLeft"), Width = Num(o, "width", 0), Height = Num(o, "height", 0), CornerRadius = Num(o, "cornerRadius", 0) };
                break;
            case "Text":
                e = new TextEntity
                {
                    Text = Str(o, "text", ""), Font = Str(o, "font", ""), Regular = Bool(o, "regular", true), Bold = Bool(o, "bold", false),
                    Italic = Bool(o, "italic", false), Height = Num(o, "height", 0), CharSpace = Num(o, "charSpace", 1), LineSpace = Num(o, "lineSpace", 1),
                    Location = ReadPt(o, "location"),
                    HorizontalAlignment = Enum.Parse<HorizontalAlign>(Str(o, "horizontalAlignment", nameof(HorizontalAlign.Left))),
                    VerticalAlignment = Enum.Parse<VerticalAlign>(Str(o, "verticalAlignment", nameof(VerticalAlign.Bottom))),
                };
                break;
            case "Region":
                {
                    var x = new RegionEntity();
                    ReadPolyline(x.Outer, Take(o, "outer"), true);
                    foreach (var h in Take(o, "holes") as JsonArray ?? new JsonArray())
                    {
                        var hole = new Polyline();
                        ReadPolyline(hole, h, true);
                        x.Holes.Add(hole);
                    }
                    e = x;
                    break;
                }
            case "Spline":
                {
                    var x = new SplineEntity();
                    x.ControlPoints.AddRange(ReadPoints(o, "controlPoints"));
                    foreach (var w in Take(o, "weights") as JsonArray ?? new JsonArray()) x.Weights.Add(w!.GetValue<double>());
                    x.Degree = Int(o, "degree", 3);
                    foreach (var knot in Take(o, "knots") as JsonArray ?? new JsonArray()) x.Knots.Add(knot!.GetValue<double>());
                    e = x;
                    break;
                }
            case "Bitmap":
                e = new BitmapEntity
                {
                    Source = Str(o, "source", ""), Position = ReadPt(o, "position"), Width = Num(o, "width", 0), Height = Num(o, "height", 0),
                    Threshold = Num(o, "threshold", 0.5), Invert = Bool(o, "invert", false), Smoothing = Bool(o, "smoothing", true),
                    SmoothPixels = Num(o, "smoothPixels", 2), DisplayBitmap = Bool(o, "displayBitmap", true), DisplayVectors = Bool(o, "displayVectors", true),
                };
                break;
            case "Script":
                e = new ScriptEntity { Script = Str(o, "script", ""), ExecuteOnUpdate = Bool(o, "executeOnUpdate", true) };
                break;
            default: throw new FileFormatException($"Unknown entity type '{type}'.");
        }
        e.Id = id;
        e.Tag = Str(o, "tag", "");
        e.Visible = Bool(o, "visible", true);
        e.GroupId = Int(o, "group", 0);
        if (Take(o, "transform") is JsonArray t) e.Transform = new Matrix4(t.Select(v => v!.GetValue<double>()).ToArray());
        e.Extra = o;
        return e;
    }

    private static void ReadPolyline(Polyline pl, JsonNode? points, bool closed)
    {
        pl.Closed = closed;
        foreach (var p in points as JsonArray ?? new JsonArray())
        {
            var a = p as JsonArray ?? throw new FileFormatException("Invalid point: expected [x,y], [x,y,z] or [x,y,z,bulge].");
            if (a.Count is < 2 or > 4) throw new FileFormatException($"Invalid point: expected [x,y], [x,y,z] or [x,y,z,bulge], got {a.Count} element(s).");
            pl.Points.Add(new PolyPoint(a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a.Count > 2 ? a[2]!.GetValue<double>() : 0, a.Count > 3 ? a[3]!.GetValue<double>() : 0));
        }
    }

    private static IEnumerable<Point3> ReadPoints(JsonObject o, string key) =>
        (Take(o, key) as JsonArray ?? new JsonArray()).Select(p => ToPoint(p as JsonArray ?? throw new FileFormatException("Invalid point: expected [x,y] or [x,y,z]."))).ToList();

    private static Point3 ReadPt(JsonObject o, string key) =>
        Take(o, key) is JsonArray a ? ToPoint(a) : Point3.Origin;

    // WHAT: Plain points are [x,y] or [x,y,z] (missing z = 0; Polyline points are [x,y], [x,y,z] or
    // [x,y,z,bulge] in ReadPolyline, missing z/bulge = 0); any other element count is a format error
    // naming the expected form, not a silent truncation or index error.
    private static Point3 ToPoint(JsonArray a)
    {
        if (a.Count is < 2 or > 3) throw new FileFormatException($"Invalid point: expected [x,y] or [x,y,z], got {a.Count} element(s).");
        return new Point3(a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a.Count > 2 ? a[2]!.GetValue<double>() : 0);
    }

    private static Rgb ParseColor(string s) =>
        new(Convert.ToByte(s.Substring(1, 2), 16), Convert.ToByte(s.Substring(3, 2), 16), Convert.ToByte(s.Substring(5, 2), 16));

    // ---------------------------------------------------------------- files

    /// <summary>Writes the drawing, keeping `backups` older versions as `file.b1` (newest) to `file.bN`.</summary>
    public static void Save(Drawing d, string path, int backups = 2)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, ToJson(d), new System.Text.UTF8Encoding(false));
        Backups.Rotate(path, backups);
        File.Move(temp, path, overwrite: true);
    }

    public static Drawing Load(string path) => FromJson(File.ReadAllText(path));
}

public static class Backups
{
    /// <summary>Moves `path` to `path.b1` and shifts older backups up; the oldest beyond `count` is dropped.</summary>
    public static void Rotate(string path, int count)
    {
        if (count <= 0 || !File.Exists(path)) return;
        File.Delete($"{path}.b{count}");
        for (var i = count - 1; i >= 1; i--)
            if (File.Exists($"{path}.b{i}")) File.Move($"{path}.b{i}", $"{path}.b{i + 1}");
        File.Copy(path, $"{path}.b1");
    }
}
