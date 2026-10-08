// WHAT: JSON form of the Machining folder, its Parts and MOPs inside the drawing file
// (document-model.md, "Native file format"): explicit values, value states, cached resolved values
// and primitive IDs, so a drawing reproduces its toolpaths without the style libraries.
// HOW: Same conventions as DrawingFile: sorted keys, unknown properties kept in Extra and written back.
using System.Text.Json.Nodes;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using static CamAll.Core.Io.JsonUtil;

namespace CamAll.Core.Io;

internal static class MachiningJson
{
    public static JsonObject ToJson(Machining m) => Merge(m.Extra, new JsonObject
    {
        ["origin"] = Pt(m.MachiningOrigin),
        ["stock"] = StockToJson(m.Stock),
        ["style"] = m.Style,
        ["styleLibrary"] = m.StyleLibrary,
        ["toolLibrary"] = m.ToolLibrary,
        ["toolNumber"] = m.ToolNumber,
        ["toolDiameter"] = m.ToolDiameter,
        ["toolProfile"] = m.ToolProfile.ToString(),
        ["outFile"] = m.OutFile,
        ["postProcessor"] = m.PostProcessor,
        ["postProcessorMacros"] = m.PostProcessorMacros,
        ["customFileHeader"] = m.CustomFileHeader,
        ["customFileFooter"] = m.CustomFileFooter,
        ["arcCenterMode"] = m.ArcCenterMode.ToString(),
        ["fastPlungeHeight"] = m.FastPlungeHeight,
        ["velocityMode"] = m.VelocityMode,
        ["numberFormat"] = m.NumberFormat,
        ["innerTabScale"] = m.InnerTabScale,
        ["outerTabScale"] = m.OuterTabScale,
        ["rebuildToolpathBeforePost"] = m.RebuildToolpathBeforePost.ToString(),
        ["lastPartId"] = m.LastPartId,
        ["lastMopId"] = m.LastMopId,
        ["activePart"] = m.ActivePart is null ? -1 : m.Parts.IndexOf(m.ActivePart),
        ["parts"] = new JsonArray(m.Parts.Select(PartToJson).ToArray()),
    });

    private static JsonNode PartToJson(Part p)
    {
        var o = new JsonObject
        {
            ["id"] = p.Id, ["name"] = p.Name, ["enabled"] = p.Enabled, ["tag"] = p.Tag, ["outFile"] = p.OutFile,
            ["stock"] = StockToJson(p.Stock), ["style"] = p.Style, ["styleLibrary"] = p.StyleLibrary,
            ["toolLibrary"] = p.ToolLibrary, ["toolNumber"] = p.ToolNumber, ["toolDiameter"] = p.ToolDiameter,
            ["toolProfile"] = p.ToolProfile.ToString(),
            ["mops"] = new JsonArray(p.Mops.Select(MopToJson).ToArray()),
        };
        if (p.MachiningOrigin is { } origin) o["origin"] = Pt(origin);
        if (p.Nesting.Method != NestMethod.None) o["nesting"] = NestingToJson(p.Nesting);
        return Merge(p.Extra, o);
    }

    private static JsonObject NestingToJson(Nesting n) => new()
    {
        ["method"] = n.Method.ToString(), ["rows"] = n.Rows, ["columns"] = n.Columns, ["spacing"] = n.Spacing,
        ["order"] = n.Order.ToString(), ["alternate"] = n.Alternate, ["pointListId"] = n.PointListId,
        ["gcodeOrder"] = n.GcodeOrder.ToString(), ["items"] = new JsonArray(n.Items.Select(i => (JsonNode)Pt(i)).ToArray()),
    };

    private static Nesting ReadNesting(JsonObject? o)
    {
        var n = new Nesting();
        if (o is null) return n;
        n.Method = Enum.Parse<NestMethod>(Str(o, "method", nameof(NestMethod.None)));
        n.Rows = Int(o, "rows", 1); n.Columns = Int(o, "columns", 1); n.Spacing = Num(o, "spacing", 0);
        n.Order = Enum.Parse<GridOrder>(Str(o, "order", nameof(GridOrder.RightUp)));
        n.Alternate = Bool(o, "alternate", false); n.PointListId = Int(o, "pointListId", 0);
        n.GcodeOrder = Enum.Parse<NestGcodeOrder>(Str(o, "gcodeOrder", nameof(NestGcodeOrder.Auto)));
        foreach (var t in Take(o, "items") as JsonArray ?? new JsonArray())
            n.Items.Add(new Point3(t![0]!.GetValue<double>(), t[1]!.GetValue<double>(), t[2]!.GetValue<double>()));
        return n;
    }

    internal static JsonNode MopToJson(Mop m)
    {
        var o = new JsonObject
        {
            ["id"] = m.Id, ["type"] = m.Type.ToString(), ["name"] = m.Name, ["enabled"] = m.Enabled, ["style"] = m.Style, ["tag"] = m.Tag,
            ["primitiveIds"] = new JsonArray(m.PrimitiveIds.Select(i => (JsonNode)i).ToArray()),
            ["properties"] = PropertySetJson.ToJson(m.Properties),
        };
        if (m.GroupIds.Count > 0) o["groupIds"] = new JsonArray(m.GroupIds.Select(i => (JsonNode)i).ToArray());
        if (m.StartPoint is { } start) o["startPoint"] = Pt(start);
        if (m.TabPoints.Count > 0) o["tabPoints"] = new JsonArray(m.TabPoints.Select(p => (JsonNode)Pt(p)).ToArray());
        return Merge(m.Extra, o);
    }

    private static JsonObject StockToJson(Stock s) => new()
    {
        ["material"] = s.Material, ["offsetX"] = s.OffsetX, ["offsetY"] = s.OffsetY, ["surface"] = s.Surface,
        ["sizeX"] = s.SizeX, ["sizeY"] = s.SizeY, ["sizeZ"] = s.SizeZ, ["color"] = s.Color.ToString(),
    };

    // ------------------------------------------------------------------ read

    public static Machining FromJson(JsonObject o)
    {
        var m = new Machining
        {
            MachiningOrigin = ReadPt(o, "origin") ?? Point3.Origin,
            Stock = ReadStock(Take(o, "stock") as JsonObject),
            Style = Str(o, "style", ""), StyleLibrary = Str(o, "styleLibrary", ""), ToolLibrary = Str(o, "toolLibrary", ""),
            ToolNumber = Int(o, "toolNumber", 0), ToolDiameter = Num(o, "toolDiameter", 0),
            ToolProfile = Enum.Parse<ToolProfile>(Str(o, "toolProfile", nameof(ToolProfile.Unspecified))),
            OutFile = Str(o, "outFile", ""), PostProcessor = Str(o, "postProcessor", ""),
            PostProcessorMacros = Str(o, "postProcessorMacros", ""),
            CustomFileHeader = Str(o, "customFileHeader", ""), CustomFileFooter = Str(o, "customFileFooter", ""),
            ArcCenterMode = Enum.Parse<ArcCenterMode>(Str(o, "arcCenterMode", nameof(ArcCenterMode.Default))),
            FastPlungeHeight = Num(o, "fastPlungeHeight", -1), VelocityMode = Str(o, "velocityMode", "Default"),
            NumberFormat = Str(o, "numberFormat", ""), InnerTabScale = Num(o, "innerTabScale", 1), OuterTabScale = Num(o, "outerTabScale", 1),
            RebuildToolpathBeforePost = Enum.Parse<RebuildMode>(Str(o, "rebuildToolpathBeforePost", nameof(RebuildMode.Always))),
        };
        m.LastPartId = Int(o, "lastPartId", 0);
        m.LastMopId = Int(o, "lastMopId", 0);
        var active = Int(o, "activePart", -1);
        foreach (var node in Take(o, "parts") as JsonArray ?? new JsonArray())
        {
            var part = ReadPart(node as JsonObject ?? throw new FileFormatException("Invalid part."));
            m.Register(part);
            m.Parts.Add(part);
        }
        m.ActivePart = active >= 0 && active < m.Parts.Count ? m.Parts[active] : null;
        m.Extra = o;
        return m;
    }

    private static Part ReadPart(JsonObject o)
    {
        var p = new Part(Str(o, "name", ""))
        {
            Id = Int(o, "id", 0),
            Enabled = Bool(o, "enabled", true), Tag = Str(o, "tag", ""), OutFile = Str(o, "outFile", ""),
            MachiningOrigin = ReadPt(o, "origin"), Stock = ReadStock(Take(o, "stock") as JsonObject),
            Nesting = ReadNesting(Take(o, "nesting") as JsonObject),
            Style = Str(o, "style", ""), StyleLibrary = Str(o, "styleLibrary", ""), ToolLibrary = Str(o, "toolLibrary", ""),
            ToolNumber = Int(o, "toolNumber", 0), ToolDiameter = Num(o, "toolDiameter", 0),
            ToolProfile = Enum.Parse<ToolProfile>(Str(o, "toolProfile", nameof(ToolProfile.Unspecified))),
        };
        foreach (var node in Take(o, "mops") as JsonArray ?? new JsonArray())
            p.Mops.Add(ReadMop(node as JsonObject ?? throw new FileFormatException("Invalid MOP.")));
        p.Extra = o;
        return p;
    }

    internal static Mop ReadMop(JsonObject o)
    {
        var m = new Mop(Enum.Parse<MopType>(Str(o, "type", "")), Str(o, "name", ""))
        {
            Id = Int(o, "id", 0),
            Enabled = Bool(o, "enabled", true), Style = Str(o, "style", ""), Tag = Str(o, "tag", ""),
            StartPoint = ReadPt(o, "startPoint"),
        };
        foreach (var t in Take(o, "tabPoints") as JsonArray ?? new JsonArray())
            m.TabPoints.Add(new Point3(t![0]!.GetValue<double>(), t[1]!.GetValue<double>(), t[2]!.GetValue<double>()));
        foreach (var id in Take(o, "primitiveIds") as JsonArray ?? new JsonArray()) m.PrimitiveIds.Add(id!.GetValue<int>());
        foreach (var id in Take(o, "groupIds") as JsonArray ?? new JsonArray()) m.GroupIds.Add(id!.GetValue<int>());
        m.Properties = PropertySetJson.FromJson(Take(o, "properties") as JsonObject ?? new JsonObject());
        m.Extra = o;
        return m;
    }

    private static Stock ReadStock(JsonObject? o)
    {
        if (o is null) return new Stock();
        var c = Str(o, "color", "#B48C5A");
        return new Stock
        {
            Material = Str(o, "material", ""), OffsetX = Num(o, "offsetX", 0), OffsetY = Num(o, "offsetY", 0),
            Surface = Num(o, "surface", 0), SizeX = Num(o, "sizeX", 0), SizeY = Num(o, "sizeY", 0), SizeZ = Num(o, "sizeZ", 0),
            Color = new Rgb(Convert.ToByte(c.Substring(1, 2), 16), Convert.ToByte(c.Substring(3, 2), 16), Convert.ToByte(c.Substring(5, 2), 16)),
        };
    }

    private static JsonArray Pt(Point3 p) => new(p.X, p.Y, p.Z);

    private static Point3? ReadPt(JsonObject o, string key) =>
        Take(o, key) is JsonArray a ? new Point3(a[0]!.GetValue<double>(), a[1]!.GetValue<double>(), a[2]!.GetValue<double>()) : null;
}
