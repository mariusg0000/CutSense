// WHAT: Builds the property grid rows of every object the tree can select: the drawing, layers, the
// entity types, the Machining folder, Parts and MOPs (document-model.md, cad-entities.md,
// cam-operations-common.md). Each row has category, help text, Basic/Advanced flag and an undoable setter.
// HOW: Rows capture the object and the Workspace; setters go through Workspace.Set / Do so every edit
// is one undo step. MOP property rows come from MopSchema and read the resolved value (own, preset,
// auto or default) through the MopContext; editing one stores an own Value and clearing the text (or
// Reset) returns to the inherited one. The Advanced set, sections, units and visibility rules of MOP
// properties are fixed here; the Tool rows list the library tools the MOP type accepts.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public static class PropertyRows
{
    public static List<PropertyRow> For(Workspace ws, object node) => node switch
    {
        Drawing d => DrawingRows(ws, d),
        Layer l => LayerRows(ws, l),
        EntityGroup g => GroupRows(ws, g),
        Entity e => EntityRows(ws, e),
        Machining m => MachiningRows(ws, m),
        Part p => PartRows(ws, p),
        Mop m => MopRows(ws, m, ws.Drawing.Machining.PartOf(m)),
        _ => new List<PropertyRow>(),
    };

    /// <summary>The rows to show: all in the Advanced view; in Basic only non-advanced ones and those with an explicit value.</summary>
    public static IEnumerable<PropertyRow> Visible(IEnumerable<PropertyRow> rows, bool advanced) =>
        rows.Where(r => r.IsShown && (advanced || !r.Advanced || r.IsExplicit));

    /// <summary>Rows whose name or category contains the text (case-insensitive); empty text keeps all.</summary>
    public static IEnumerable<PropertyRow> Filter(IEnumerable<PropertyRow> rows, string text)
    {
        text = text.Trim();
        return text.Length == 0 ? rows
            : rows.Where(r => r.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || r.Category.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Rows shared by several objects of one type (same category and name): the value is blank where the
    /// objects differ, and an edit is applied to every object.
    /// </summary>
    public static List<PropertyRow> Common(IReadOnlyList<List<PropertyRow>> sets)
    {
        var common = new List<PropertyRow>();
        foreach (var first in sets[0])
        {
            var same = sets.Select(s => s.FirstOrDefault(r => r.Category == first.Category && r.Name == first.Name)).ToList();
            if (same.Any(r => r is null)) continue;
            var all = same.OfType<PropertyRow>().ToList();
            common.Add(new PropertyRow
            {
                Category = first.Category, Name = first.Name, Description = first.Description, Kind = first.Kind,
                Choices = first.Choices, Advanced = first.Advanced, Unit = first.Unit, Section = first.Section,
                Visible = first.Visible, Placeholder = first.Placeholder,
                IsOwn = first.IsOwn is null ? null : () => all.Any(r => r.IsOwn!()),
                Reset = all.Any(r => r.Reset is null) ? null : () => { foreach (var r in all) r.Reset!(); },
                Get = () => all.Select(r => r.Get()).Distinct().Count() == 1 ? first.Get() : "",
                Set = all.Any(r => r.IsReadonly) ? null : t => { foreach (var r in all) r.Set!(t); },
            });
        }
        return common;
    }

    // ---------------------------------------------------------------- row builders

    private static PropertyRow Num(Workspace ws, string cat, string name, string help, Func<double> get, Action<double> set, bool adv = false) => new()
    {
        Category = cat, Name = name, Description = help, Kind = RowKind.Number, Advanced = adv,
        Get = () => RowText.Number(get()),
        Set = t => ws.Set(name, get, set, RowText.ParseNumber(t)),
    };

    private static PropertyRow Str(Workspace ws, string cat, string name, string help, Func<string> get, Action<string> set, bool adv = false, bool multi = false, string section = "") => new()
    {
        Category = cat, Name = name, Description = help, Kind = multi ? RowKind.MultiLine : RowKind.Text, Advanced = adv, Section = section,
        Get = get, Set = t => ws.Set(name, get, set, t),
    };

    private static PropertyRow Flag(Workspace ws, string cat, string name, string help, Func<bool> get, Action<bool> set, bool adv = false, string section = "") => new()
    {
        Category = cat, Name = name, Description = help, Kind = RowKind.Bool, Advanced = adv, Section = section,
        Get = () => RowText.Bool(get()),
        Set = t => SetFor(ws, cat, name, get, set, RowText.ParseBool(t)),
    };

    /// <summary>Display rows change what is drawn, not what is machined, so they leave the content revision alone.</summary>
    private static void SetFor<T>(Workspace ws, string cat, string name, Func<T> get, Action<T> set, T value)
    {
        if (cat == "Display") ws.SetView(name, get, set, value);
        else ws.Set(name, get, set, value);
    }

    private static PropertyRow Pick<T>(Workspace ws, string cat, string name, string help, Func<T> get, Action<T> set, bool adv = false) where T : struct, Enum => new()
    {
        Category = cat, Name = name, Description = help, Kind = RowKind.Choice, Advanced = adv, Choices = Enum.GetNames<T>(),
        Get = () => get().ToString(),
        Set = t => SetFor(ws, cat, name, get, set, Enum.TryParse<T>(t, true, out var v) ? v : throw new FormatException($"'{t}' is not a valid {name}.")),
    };

    private static PropertyRow Choice(Workspace ws, string cat, string name, string help, IReadOnlyList<string> choices, Func<string> get, Action<string> set, bool adv = false, string section = "") => new()
    {
        Category = cat, Name = name, Description = help, Kind = RowKind.Choice, Advanced = adv, Choices = choices, Section = section,
        Get = get, Set = t => ws.Set(name, get, set, t),
    };

    private static PropertyRow Spot(Workspace ws, string cat, string name, string help, Func<Point3> get, Action<Point3> set, bool adv = false) => new()
    {
        Category = cat, Name = name, Description = help, Advanced = adv,
        Get = () => RowText.Point(get()),
        Set = t => ws.Set(name, get, set, RowText.ParsePoint(t)),
    };

    private static PropertyRow Info(string cat, string name, string help, Func<string> get) =>
        new() { Category = cat, Name = name, Description = help, Kind = RowKind.Readonly, Get = get };

    // ---------------------------------------------------------------- drawing and layers

    private static List<PropertyRow> DrawingRows(Workspace ws, Drawing d) => new()
    {
        Str(ws, "General", "Name", "Name of the drawing; saved files are named after it.", () => d.Name, v => d.Name = v),
        Str(ws, "General", "Tag", "Free notes stored with the drawing.", () => d.Tag, v => d.Tag = v, multi: true),
        Str(ws, "Script", "Script", "C# script text available to every script entity (helper functions).", () => d.Script, v => { d.Script = v; ws.RunScripts(); }, multi: true),
        Pick<Units>(ws, "General", "Drawing Units", "Unit of all coordinates (Mm or Inch). Changing it never alters the numbers.", () => d.Units, v => d.Units = v),
        Flag(ws, "Display", "Show Toolpaths", "Draw the generated toolpaths.", () => d.ShowToolpaths, v => d.ShowToolpaths = v),
        Flag(ws, "Display", "Show Rapids", "Draw rapid moves as dotted lines.", () => d.ShowRapids, v => d.ShowRapids = v),
        Flag(ws, "Display", "Show Direction Vectors", "Draw a small arrow at the start of each toolpath.", () => d.ShowDirectionVectors, v => d.ShowDirectionVectors = v),
        Flag(ws, "Display", "Show Toolpath Normals", "Draw the side the tool is offset to.", () => d.ShowToolpathNormals, v => d.ShowToolpathNormals = v, adv: true),
        Flag(ws, "Display", "Show Cut Widths", "Shade the width of the tool along the toolpaths to spot uncut stock.", () => d.ShowCutWidths, v => d.ShowCutWidths = v),
        Flag(ws, "Display", "Show Nests", "Draw nest outlines.", () => d.ShowNests, v => d.ShowNests = v, adv: true),
        Flag(ws, "Display", "Show Stock", "Draw the stock block.", () => d.ShowStock, v => d.ShowStock = v),
        Pick<ToolpathVisibility>(ws, "Display", "Toolpath Visibility", "All shows every toolpath; SelectedOnly only those of the selected MOPs and Parts.", () => d.ToolpathVisibility, v => d.ToolpathVisibility = v),
        Pick<CacheConflictAction>(ws, "Machining", "Cache Conflict Action", "Preset answer when a regenerated value differs from the value stored in the file.", () => d.CacheConflictAction, v => d.CacheConflictAction = v, adv: true),
    };

    private static List<PropertyRow> LayerRows(Workspace ws, Layer l) => new()
    {
        Str(ws, "General", "Name", "Name of the layer.", () => l.Name, v => l.Name = v),
        Str(ws, "General", "Colour", "Display colour of the layer, #RRGGBB.", () => RowText.Color(l.Color), v => l.Color = RowText.ParseColor(v)),
        Num(ws, "General", "Alpha", "Opacity of the layer from 0 (transparent) to 1.", () => l.Alpha, v => l.Alpha = Math.Clamp(v, 0, 1)),
        Str(ws, "Script", "Script", "C# script text prepended to the script entities of this layer.", () => l.Script, v => { l.Script = v; ws.RunScripts(); }, multi: true),
        Num(ws, "General", "Pen Width", "Line width used for printing.", () => l.PenWidth, v => l.PenWidth = v, adv: true),
        Flag(ws, "General", "Visible", "Hidden layers are neither drawn nor selectable.", () => l.Visible, v => l.Visible = v),
        Flag(ws, "General", "Locked", "Entities of a locked layer cannot be picked in the drawing view.", () => l.Locked, v => l.Locked = v),
        Info("General", "Number of Entities", "How many entities the layer holds.", () => l.EntityCount.ToString()),
        Str(ws, "General", "Tag", "Free notes stored with the layer.", () => l.Tag, v => l.Tag = v, multi: true),
    };

    private static List<PropertyRow> GroupRows(Workspace ws, EntityGroup g) => new()
    {
        Str(ws, "General", "Name", "Name of the group.", () => g.Name, v => g.Name = v),
        Info("General", "ID", "Identifier MOPs use to refer to this group.", () => g.Id.ToString()),
        Info("General", "Visible", "Yes when at least one member is shown.", () => ws.Drawing.GroupMembers(g).Any(e => e.Visible) ? "Yes" : "No"),
        Info("General", "Number of Entities", "How many entities the group holds.", () => ws.Drawing.GroupMembers(g).Count().ToString()),
    };

    // ---------------------------------------------------------------- entities

    private static List<PropertyRow> EntityRows(Workspace ws, Entity e)
    {
        var rows = new List<PropertyRow> { Info("General", "ID", "Identifier MOPs use to refer to this entity.", () => e.Id.ToString()) };
        rows.AddRange(e switch
        {
            LineEntity x => new[] { Str(ws, "Geometry", "Points", "Points of the line as X, Y, Z separated by semicolons.", () => RowText.Points(x.Points), v => SetPoints(x.Points, v)) },
            PolylineEntity x => new[]
            {
                Flag(ws, "Geometry", "Closed", "A closed polyline has an extra segment from the last point to the first.", () => x.Shape.Closed, v => x.Shape.Closed = v),
                Info("Geometry", "Number of Points", "How many vertices the polyline has.", () => x.Shape.Points.Count.ToString()),
                Info("Geometry", "Length", "Length of the outline in drawing units.", () => RowText.Number(x.Shape.Length)),
            },
            CircleEntity x => new[]
            {
                Spot(ws, "Geometry", "Center", "Centre of the circle.", () => x.Center, v => x.Center = v),
                Num(ws, "Geometry", "Diameter", "Diameter of the circle.", () => x.Diameter, v => x.Diameter = v),
            },
            ArcEntity x => new[]
            {
                Spot(ws, "Geometry", "Center", "Centre of the arc.", () => x.Center, v => x.Center = v),
                Num(ws, "Geometry", "Radius", "Radius of the arc.", () => x.Radius, v => x.Radius = v),
                Num(ws, "Geometry", "Start", "Start angle in degrees, counter-clockwise from +X.", () => x.Start, v => x.Start = v),
                Num(ws, "Geometry", "Sweep", "Angle covered in degrees; negative runs clockwise.", () => x.Sweep, v => x.Sweep = v),
            },
            RectangleEntity x => new[]
            {
                Spot(ws, "Geometry", "Lower Left", "Lower left corner.", () => x.LowerLeft, v => x.LowerLeft = v),
                Num(ws, "Geometry", "Width", "Size along X.", () => x.Width, v => x.Width = v),
                Num(ws, "Geometry", "Height", "Size along Y.", () => x.Height, v => x.Height = v),
                Num(ws, "Geometry", "Corner Radius", "Radius of rounded corners; 0 gives square corners.", () => x.CornerRadius, v => x.CornerRadius = v),
            },
            PointListEntity x => new[] { Str(ws, "Geometry", "Points", "Points as X, Y, Z separated by semicolons.", () => RowText.Points(x.Points), v => SetPoints(x.Points, v)) },
            TextEntity x => new[]
            {
                Str(ws, "Text", "Text", "The text; lines are separated by line breaks.", () => x.Text, v => x.Text = v, multi: true),
                Str(ws, "Text", "Font", "Font family name; blank uses the default font.", () => x.Font, v => x.Font = v),
                Flag(ws, "Text", "Bold", "Bold style.", () => x.Bold, v => x.Bold = v),
                Flag(ws, "Text", "Italic", "Italic style.", () => x.Italic, v => x.Italic = v),
                Num(ws, "Text", "Height", "Height of the em square in drawing units.", () => x.Height, v => x.Height = v),
                Num(ws, "Text", "Char Space", "Scale of the width reserved per character; 2 doubles the gaps, not the glyphs.", () => x.CharSpace, v => x.CharSpace = v),
                Num(ws, "Text", "Line Space", "Scale of the distance between lines.", () => x.LineSpace, v => x.LineSpace = v),
                Spot(ws, "Text", "Location", "Alignment point of the text.", () => x.Location, v => x.Location = v),
                Pick<HorizontalAlign>(ws, "Text", "Horizontal Alignment", "Left, Center or Right of the Location.", () => x.HorizontalAlignment, v => x.HorizontalAlignment = v),
                Pick<VerticalAlign>(ws, "Text", "Vertical Alignment", "Top, Center or Bottom (the baseline) of the Location.", () => x.VerticalAlignment, v => x.VerticalAlignment = v),
            },
            BitmapEntity x => new[]
            {
                Str(ws, "Bitmap", "Source File", "Image file; stored relative to the drawing file when possible.", () => x.Source, v => x.Source = v),
                Spot(ws, "Geometry", "Position", "Lower left corner of the image.", () => x.Position, v => x.Position = v),
                Num(ws, "Geometry", "Width", "Size along X; the aspect ratio is kept.", () => x.Width, v => { if (x.Width > 0) x.Height *= v / x.Width; x.Width = v; }),
                Num(ws, "Geometry", "Height", "Size along Y; the aspect ratio is kept.", () => x.Height, v => { if (x.Height > 0) x.Width *= v / x.Height; x.Height = v; }),
                Num(ws, "Bitmap", "Threshold", "Brightness from 0 (black) to 1 (white) that decides if a pixel is set.", () => x.Threshold, v => x.Threshold = v),
                Flag(ws, "Bitmap", "Invert", "True traces lighter pixels, false traces darker pixels.", () => x.Invert, v => x.Invert = v),
                Flag(ws, "Bitmap", "Smoothing", "True simplifies the pixel outline; false keeps the raw edges.", () => x.Smoothing, v => x.Smoothing = v),
                Num(ws, "Bitmap", "Smooth Pixels", "Maximum error in pixels of the simplified outline.", () => x.SmoothPixels, v => x.SmoothPixels = v),
                Flag(ws, "Bitmap", "Display Bitmap", "Show the image.", () => x.DisplayBitmap, v => x.DisplayBitmap = v),
                Flag(ws, "Bitmap", "Display Vectors", "Show the traced outlines.", () => x.DisplayVectors, v => x.DisplayVectors = v),
            },
            ScriptEntity x => new[]
            {
                Str(ws, "Script", "Script", "C# script; add generated entities to Self.Entities. Doc is the drawing.", () => x.Script,
                    v => { x.Script = v; if (x.ExecuteOnUpdate) ws.RunScript(x); }, multi: true),
                Flag(ws, "Script", "Execute On Update", "True runs the script when it changes; false runs it only on demand (Script - Run).", () => x.ExecuteOnUpdate, v => x.ExecuteOnUpdate = v),
                Info("Script", "Entities", "Number of entities the script generated.", () => x.Entities.Count.ToString()),
            },
            RegionEntity x => new[] { Info("Geometry", "Holes", "Number of inner outlines.", () => x.Holes.Count.ToString()) },
            SplineEntity x => new[]
            {
                Num(ws, "Geometry", "Degree", "Degree of the curve.", () => x.Degree, v => x.Degree = (int)v),
                Str(ws, "Geometry", "Control Points", "Control points as X, Y, Z separated by semicolons.", () => RowText.Points(x.ControlPoints), v => SetPoints(x.ControlPoints, v)),
            },
            _ => Array.Empty<PropertyRow>(),
        });
        rows.Add(Flag(ws, "General", "Visible", "Hidden entities are neither drawn nor selectable; they are still machined.", () => e.Visible, v => e.Visible = v));
        rows.Add(Info("General", "Transform", "Matrix applied to the geometry.", () => e.Transform.IsIdentity ? "Identity" : "Custom"));
        rows.Add(Str(ws, "General", "Tag", "Free notes stored with the entity.", () => e.Tag, v => e.Tag = v, multi: true));
        return rows;
    }

    private static void SetPoints(List<Point3> target, string text)
    {
        var points = RowText.ParsePoints(text);
        target.Clear();
        target.AddRange(points);
    }

    // ---------------------------------------------------------------- machining and parts

    private static List<PropertyRow> StockRows(Workspace ws, Func<Stock> stock) => new()
    {
        Str(ws, "Stock", "Stock Material", "Material name; material name stored with the stock.", () => stock().Material, v => stock().Material = v),
        Num(ws, "Stock", "Stock Surface", "Z of the top of the stock.", () => stock().Surface, v => stock().Surface = v),
        Num(ws, "Stock", "Stock Size X", "Stock size along X; all three sizes 0 means no stock defined.", () => stock().SizeX, v => stock().SizeX = v),
        Num(ws, "Stock", "Stock Size Y", "Stock size along Y.", () => stock().SizeY, v => stock().SizeY = v),
        Num(ws, "Stock", "Stock Size Z", "Stock thickness; Auto Target Depth cuts through it.", () => stock().SizeZ, v => stock().SizeZ = v),
        Num(ws, "Stock", "Stock Offset X", "X of the stock corner.", () => stock().OffsetX, v => stock().OffsetX = v),
        Num(ws, "Stock", "Stock Offset Y", "Y of the stock corner.", () => stock().OffsetY, v => stock().OffsetY = v),
        Str(ws, "Stock", "Stock Colour", "Display colour of the stock, #RRGGBB.", () => RowText.Color(stock().Color), v => stock().Color = RowText.ParseColor(v), adv: true),
    };

    private static List<string> PresetNames(Workspace ws) =>
        new[] { "" }.Concat(ws.Libraries.Presets.SelectMany(l => l.Presets.Select(p => p.Name))).Distinct().ToList();

    private static List<PropertyRow> MachiningRows(Workspace ws, Machining m)
    {
        var rows = new List<PropertyRow>
        {
            Spot(ws, "Machining", "Machining Origin", "Drawing point that becomes X=0, Y=0 in the gcode.", () => m.MachiningOrigin, v => m.MachiningOrigin = v),
            Str(ws, "Defaults", "Tool Library", "Tool library; blank uses Default-mm or Default-in.", () => m.ToolLibrary, v => m.ToolLibrary = v, adv: true),
        };
        rows.AddRange(StockRows(ws, () => m.Stock));
        rows.AddRange(new[]
        {
            Str(ws, "Gcode", "Out File", "File the gcode is written to; blank asks every time.", () => m.OutFile, v => m.OutFile = v),
            Choice(ws, "Gcode", "Post Processor", "Post processor that formats the gcode; blank uses the default one.", new[] { "" }.Concat(ws.Libraries.Posts.Select(p => p.Name)).ToList(), () => m.PostProcessor, v => m.PostProcessor = v),
            Str(ws, "Gcode", "Post Processor Macros", "Values for post processor macros, one $name=value per line.", () => m.PostProcessorMacros, v => m.PostProcessorMacros = v, adv: true, multi: true),
            Str(ws, "Gcode", "Custom File Header", "Text written at the start of the gcode file.", () => m.CustomFileHeader, v => m.CustomFileHeader = v, adv: true, multi: true),
            Str(ws, "Gcode", "Custom File Footer", "Text written at the end of the gcode file.", () => m.CustomFileFooter, v => m.CustomFileFooter = v, adv: true, multi: true),
            Pick<ArcCenterMode>(ws, "Gcode", "Arc Center Mode", "How I and J of arcs are written; Default follows the post processor.", () => m.ArcCenterMode, v => m.ArcCenterMode = v, adv: true),
            Num(ws, "Gcode", "Fast Plunge Height", "Height above the cut where a rapid plunge turns into a feed plunge; 0 feeds all the way; -1 uses a small default.", () => m.FastPlungeHeight, v => m.FastPlungeHeight = v, adv: true),
            Choice(ws, "Gcode", "Velocity Mode", "Default, ConstantVelocity or ExactStop.", new[] { "Default", "ConstantVelocity", "ExactStop" }, () => m.VelocityMode, v => m.VelocityMode = v, adv: true),
            Str(ws, "Gcode", "Number Format", "Number pattern such as 0.0### ; blank uses the post processor's.", () => m.NumberFormat, v => m.NumberFormat = v, adv: true),
            Num(ws, "Gcode", "Inner Tab Scale", "Scale of holding tabs on inner shapes.", () => m.InnerTabScale, v => m.InnerTabScale = v, adv: true),
            Pick<RebuildMode>(ws, "Gcode", "Rebuild Toolpath Before Post", "Whether toolpaths are regenerated before gcode is produced.", () => m.RebuildToolpathBeforePost, v => m.RebuildToolpathBeforePost = v, adv: true),
        });
        return rows;
    }

    private static List<PropertyRow> PartRows(Workspace ws, Part p)
    {
        var rows = new List<PropertyRow>
        {
            Str(ws, "General", "Name", "Name of the Part.", () => p.Name, v => p.Name = v),
            Flag(ws, "General", "Enabled", "Disabled Parts produce no gcode.", () => p.Enabled, v => p.Enabled = v),
            Str(ws, "General", "Tag", "Free notes stored with the Part.", () => p.Tag, v => p.Tag = v, multi: true),
            Str(ws, "Gcode", "Out File", "File the Part's gcode is written to; blank uses the Machining one.", () => p.OutFile, v => p.OutFile = v, adv: true),
            Str(ws, "Gcode", "Machining Origin", "Drawing point used as X=0, Y=0 for this Part; blank uses the Machining origin.",
                () => p.MachiningOrigin is { } o ? RowText.Point(o) : "", v => p.MachiningOrigin = string.IsNullOrWhiteSpace(v) ? null : RowText.ParsePoint(v), adv: true),
        };
        rows.AddRange(StockRows(ws, () => p.Stock));
        rows.AddRange(NestingRows(ws, p.Nesting));
        return rows;
    }

    private static IEnumerable<PropertyRow> NestingRows(Workspace ws, Nesting n) => new[]
    {
        Pick<NestMethod>(ws, "Nesting", "Nest Method", "How the Part's MOPs are repeated on the table.", () => n.Method, v => n.Method = v),
        Num(ws, "Nesting", "Rows", "Copies in Y (Grid, Iso Grid).", () => n.Rows, v => n.Rows = Math.Max(1, (int)v)),
        Num(ws, "Nesting", "Columns", "Copies in X (Grid, Iso Grid).", () => n.Columns, v => n.Columns = Math.Max(1, (int)v)),
        Num(ws, "Nesting", "Nest Spacing", "Gap between the outermost toolpaths of neighbouring copies.", () => n.Spacing, v => n.Spacing = v),
        Pick<GridOrder>(ws, "Nesting", "Grid Order", "Direction of the layout: first direction, then the second to the next line.", () => n.Order, v => n.Order = v, adv: true),
        Flag(ws, "Nesting", "Grid Alternate", "Reverse the first direction on every other line.", () => n.Alternate, v => n.Alternate = v, adv: true),
        Num(ws, "Nesting", "Point List ID", "ID of the point list that gives the copy offsets (Point List).", () => n.PointListId, v => n.PointListId = (int)v),
        Pick<NestGcodeOrder>(ws, "Nesting", "Nest GCode Order", "Auto groups MOPs with the same tool; Nest Each MOP; All MOPs Per Copy.", () => n.GcodeOrder, v => n.GcodeOrder = v),
        Str(ws, "Nesting", "Nesting Items", "Copy offsets of the Manual method as x,y; x,y ...", () => RowText.Points(n.Items),
            v => { n.Items.Clear(); n.Items.AddRange(RowText.ParsePoints(v)); }, adv: true, multi: true),
    };

    // ---------------------------------------------------------------- MOPs

    internal static readonly Dictionary<string, Type> EnumProps = new()
    {
        [MopProp.CutOrdering] = typeof(CutOrdering), [MopProp.InsideOutside] = typeof(InsideOutside),
        [MopProp.MillingDirection] = typeof(MillingDirection), [MopProp.OptimisationMode] = typeof(OptimisationMode),
        [MopProp.LeadInType] = typeof(LeadMoveType), [MopProp.LeadOutType] = typeof(LeadMoveType),
        [MopProp.TabMethod] = typeof(TabMethod), [MopProp.TabStyle] = typeof(TabStyle),
        [MopProp.RegionFillStyle] = typeof(RegionFillStyle), [MopProp.DrillingMethod] = typeof(DrillingMethod),
        [MopProp.VCarveMode] = typeof(VCarveMode), [MopProp.InlayMode] = typeof(InlayMode),
        [MopProp.Profile3DMethod] = typeof(Profile3DMethod), [MopProp.StartCorner] = typeof(StartCorner),
        [MopProp.RoughingFinishing] = typeof(RoughingFinishing), [MopProp.SideProfileMethod] = typeof(SideProfileMethod), [MopProp.BoundaryMethod] = typeof(BoundaryMethod), [MopProp.FlipAxis] = typeof(FlipAxis), [MopProp.ArcCenterMode] = typeof(NcArcCenterMode), [MopProp.DistanceMode] = typeof(NcDistanceMode), [MopProp.LatheCutDirection] = typeof(LatheCutDirection),
    };

    internal static readonly Dictionary<string, string[]> TextChoices = new()
    {
        [MopProp.WorkPlane] = new[] { "XY", "XZ", "YZ" },
        [MopProp.SpindleDirection] = new[] { "CW", "CCW", "Off" },
        [MopProp.VelocityMode] = new[] { "Default", "ConstantVelocity", "ExactStop" },
    };

    internal static readonly HashSet<string> AdvancedMop = new()
    {
        MopProp.ClearancePlane, MopProp.WorkPlane, MopProp.FinalDepthIncrement, MopProp.StepoverFeedrate, MopProp.CutOrdering,
        MopProp.CollisionDetection, MopProp.MaxCrossoverDistance, MopProp.OptimisationMode, MopProp.VelocityMode,
        MopProp.SpindleDirection, MopProp.SpindleRange, MopProp.LeadInSpiralAngle, MopProp.LeadInTangentRadius, MopProp.LeadInFeedrate,
        MopProp.LeadOutSpiralAngle, MopProp.LeadOutTangentRadius, MopProp.LeadOutFeedrate, MopProp.TabDistance, MopProp.TabMinimum,
        MopProp.TabMaximum, MopProp.TabSizeThreshold, MopProp.TabStyle, MopProp.TabUseLeadIns, MopProp.FinishStepoverAtTargetDepth,
        MopProp.SpiralFlatBase, MopProp.DrillLeadOut, MopProp.DrillLeadOutLength, MopProp.CustomScript, MopProp.Tolerance,
        MopProp.CustomMopHeader, MopProp.CustomMopFooter,
        MopProp.RoughingClearance,
    };

    internal static string CategoryOf(string name) => name switch
    {
        MopProp.ClearancePlane or MopProp.StockSurface or MopProp.TargetDepth or MopProp.WorkPlane or MopProp.DepthIncrement or MopProp.FinalDepthIncrement => "Depth",
        MopProp.CutFeedrate or MopProp.PlungeFeedrate or MopProp.StepoverFeedrate or MopProp.SpindleDirection or MopProp.SpindleSpeed or MopProp.SpindleRange or MopProp.VelocityMode => "Feeds and speeds",
        MopProp.ToolNumber => "Tool",
        _ when name.StartsWith("LeadIn") || name.StartsWith("LeadOut") => "Lead moves",
        _ when name.StartsWith("Tab") => "Holding tabs",
        _ when name.StartsWith("Custom") => "Custom gcode",
        MopProp.DrillingMethod or MopProp.HoleDiameter or MopProp.PeckDistance or MopProp.RetractHeight or MopProp.Dwell or MopProp.SpiralFlatBase or MopProp.DrillLeadOut or MopProp.DrillLeadOutLength => "Drilling",
        MopProp.VCarveMode or MopProp.FlatClearingTool or MopProp.FlatClearingStepOver or MopProp.FlatClearingDepthIncrement or MopProp.InlayMode or MopProp.InlayMargin or MopProp.InlayGap or MopProp.Tolerance => "V-Carve",
        MopProp.Profile3DMethod or MopProp.Resolution or MopProp.StartCorner or MopProp.ScanlineGradientThreshold or MopProp.RoughingFinishing => "3D Profile",
        MopProp.SideProfileMethod or MopProp.SideProfileValue or MopProp.AdjustCutWidth => "Side profile",
        MopProp.BoundaryMethod or MopProp.BoundaryMargin or MopProp.ClipMinX or MopProp.ClipMinY or MopProp.ClipMaxX or MopProp.ClipMaxY => "Boundary",
        MopProp.SourceFile or MopProp.ArcCenterMode or MopProp.DistanceMode => "NC File",
        MopProp.LatheCutDirection or MopProp.LatheLeadInLength or MopProp.LatheLeadOutLength => "Lathe",
        MopProp.Mold or MopProp.BackFace or MopProp.BackFaceZeroZ or MopProp.FlipAxis => "3D Profile",
        _ => "Cutting",
    };

    private static readonly string[] SectionOrder = { "Header", "Tool", "Depth" };

    private static int SectionRank(string section) =>
        section switch { "Feeds and speeds" => 98, "More" => 99, _ => Array.IndexOf(SectionOrder, section) is var i and >= 0 ? i : 50 };

    /// <summary>Grid row label of a MOP schema property: "ToolNumber" is shown as "Tool", the flat clearing tool spelled out.</summary>
    internal static string MopRowLabel(string defName) => defName switch
    {
        MopProp.ToolNumber => "Tool",
        MopProp.FlatClearingTool => "Flat Clearing Tool",
        _ => Spaced(defName),
    };

    // WHAT: MOP rows for `mop` in `part`; a null part (MOP outside every part) gets only the header rows.
    // Callers describing a MOP type pass any part without adding the MOP to it, so building rows never
    // touches the document collections.
    internal static List<PropertyRow> MopRows(Workspace ws, Mop mop, Part? part)
    {
        var rows = new List<PropertyRow>
        {
            Str(ws, "General", "Name", "Name of the MOP; it appears in the tree and in gcode comments.", () => mop.Name, v => mop.Name = v, section: "Header"),
            Flag(ws, "General", "Enabled", "Disabled MOPs produce no toolpath and no gcode.", () => mop.Enabled, v => mop.Enabled = v, section: "Header"),
            Choice(ws, "General", "Preset", "Preset that supplies the properties left inherited.", PresetNames(ws), () => mop.Preset, v => mop.Preset = v, section: "Header"),
            Str(ws, "General", "Primitive IDs", "IDs of the source entities, comma separated.", () => string.Join(", ", mop.PrimitiveIds),
                v => SetIds(mop.PrimitiveIds, v), adv: true, section: "More"),
            Str(ws, "General", "Group IDs", "IDs of the source groups, comma separated; members are machined and membership changes are followed.", () => string.Join(", ", mop.GroupIds),
                v => SetIds(mop.GroupIds, v), adv: true, section: "More"),
            Str(ws, "General", "Start Point", "Requested start of the operation as X, Y, Z; blank lets the generator choose.",
                () => mop.StartPoint is { } s ? RowText.Point(s) : "", v => mop.StartPoint = string.IsNullOrWhiteSpace(v) ? null : RowText.ParsePoint(v), adv: true, section: "More"),
            Str(ws, "General", "Tag", "Free notes stored with the MOP.", () => mop.Tag, v => mop.Tag = v, adv: true, multi: true, section: "More"),
        };
        if (part is null) return rows;
        var ctx = ws.ContextFor(part, mop);
        var library = ws.ToolsFor(ctx);
        foreach (var def in MopSchema.For(mop.Type))
        {
            if (def.Name == MopProp.ToolNumber || def.Name == MopProp.FlatClearingTool)
                rows.Add(ToolRow(ws, mop, ctx, def, library, MopRowLabel(def.Name)));
            else rows.Add(MopPropertyRow(ws, mop, ctx, def));
        }
        rows.Add(new PropertyRow
        {
            Category = "Tool", Section = "Tool", Name = "Tool Info", Kind = RowKind.Info,
            Description = "Size and shape of the chosen tool, read from the tool library.",
            Get = () => ToolInfo(ctx.ResolveTool(library).Entry),
        });
        return rows.Select((r, i) => (r, i)).OrderBy(x => SectionRank(x.r.Section)).ThenBy(x => x.i).Select(x => x.r).ToList();
    }

    private static string ToolInfo(Tool? t) => t is null ? "" : t.Profile == ToolProfile.VCutter
        ? $"Ø{RowText.Number(t.Diameter)} · V {RowText.Number(t.VeeAngle)}°"
        : $"Ø{RowText.Number(t.Diameter)} · {ToolLibrary.ProfileName(t.Profile)}";

    /// <summary>A tool number property shown as a dropdown of library tool names; the flat clearing tool also offers None.</summary>
    private static PropertyRow ToolRow(Workspace ws, Mop mop, MopContext ctx, PropDef def, ToolLibrary? library, string label)
    {
        var name = def.Name;
        var optional = name == MopProp.FlatClearingTool;
        var tools = (library?.Tools ?? new List<Tool>())
            .Where(t => optional ? t.Profile is not (ToolProfile.VCutter or ToolProfile.Lathe or ToolProfile.Drill) : ToolFilter.Matches(mop.Type, t)).ToList();
        string NameOf(object number) => (int)(double)number is var n && n != 0 && library?.Find(n) is { } t ? t.Name : optional ? "None" : "";
        return new PropertyRow
        {
            Category = CategoryOf(name), Section = CategoryOf(name), Name = label, Description = MopHelp.Text(name), Kind = RowKind.Choice,
            Choices = (optional ? new[] { "None" } : Array.Empty<string>()).Concat(tools.Select(t => t.Name)).ToList(),
            Get = () => NameOf(ctx.Resolve(name)),
            Placeholder = () => NameOf(ctx.ResolveInherited(name).Value),
            Set = text =>
            {
                if (string.IsNullOrWhiteSpace(text)) { SetSlot(ws, mop, name, PropState.Inherit, label); return; }
                var number = optional && text == "None" ? 0
                    : (tools.FirstOrDefault(t => t.Name == text || t.Index.ToString() == text.Trim()) ?? throw new FormatException($"'{text}' is not a tool of the library.")).Index;
                SetSlot(ws, mop, name, new PropSlotValue((double)number), label);
            },
            IsOwn = () => mop.Properties.Get(name).State == PropState.Value,
            Reset = () => SetSlot(ws, mop, name, PropState.Inherit, label),
        };
    }

    private static void SetIds(List<int> target, string text)
    {
        var ids = RowText.ParseIds(text);
        target.Clear();
        target.AddRange(ids);
    }

    private static PropertyRow MopPropertyRow(Workspace ws, Mop mop, MopContext ctx, PropDef def)
    {
        var name = def.Name;
        var choices = EnumProps.TryGetValue(name, out var enumType) ? Enum.GetNames(enumType) : TextChoices.GetValueOrDefault(name) ?? Array.Empty<string>();
        var kind = def.Default switch
        {
            double => RowKind.Number,
            bool => RowKind.Bool,
            _ when choices.Length > 0 => choices.Length <= 3 ? RowKind.Segmented : RowKind.Choice,
            _ => RowKind.MultiLine,
        };
        var label = MopRowLabel(name);
        var adv = AdvancedMop.Contains(name);
        return new PropertyRow
        {
            Category = CategoryOf(name),
            Section = adv ? "More" : CategoryOf(name),
            Name = label,
            Description = MopHelp.Text(name),
            Kind = kind,
            Choices = choices,
            Advanced = adv,
            Unit = UnitOf(name, ws.Drawing.Units),
            Visible = VisibleRule(ctx, name),
            Get = () => Format(ctx.Resolve(name)),
            Placeholder = () => Format(ctx.ResolveInherited(name).Value),
            Set = text => SetSlot(ws, mop, name, string.IsNullOrWhiteSpace(text) && kind != RowKind.Bool ? PropState.Inherit : new PropSlotValue(Parse(def.Default, text)), label),
            IsOwn = () => mop.Properties.Get(name).State == PropState.Value,
            Reset = () => SetSlot(ws, mop, name, PropState.Inherit, label),
        };
    }

    private static readonly HashSet<string> LengthProps = new()
    {
        MopProp.ClearancePlane, MopProp.StockSurface, MopProp.TargetDepth, MopProp.DepthIncrement, MopProp.FinalDepthIncrement,
        MopProp.CutWidth, MopProp.RoughingClearance, MopProp.LeadInTangentRadius, MopProp.LeadOutTangentRadius, MopProp.TabDistance,
        MopProp.TabSizeThreshold, MopProp.TabHeight, MopProp.TabWidth, MopProp.FinishStepover, MopProp.HoleDiameter, MopProp.PeckDistance,
        MopProp.RetractHeight, MopProp.DrillLeadOutLength, MopProp.Tolerance, MopProp.InlayMargin, MopProp.InlayGap, MopProp.FlatClearingDepthIncrement, MopProp.Resolution,
        MopProp.BoundaryMargin, MopProp.ClipMinX, MopProp.ClipMinY, MopProp.ClipMaxX, MopProp.ClipMaxY, MopProp.LatheLeadInLength, MopProp.LatheLeadOutLength,
    };

    private static string UnitOf(string name, Units units) => name switch
    {
        _ when LengthProps.Contains(name) => units == Units.Mm ? "mm" : "in",
        MopProp.CutFeedrate or MopProp.PlungeFeedrate or MopProp.StepoverFeedrate or MopProp.LeadInFeedrate or MopProp.LeadOutFeedrate => units == Units.Mm ? "mm/min" : "in/min",
        MopProp.LeadInSpiralAngle or MopProp.LeadOutSpiralAngle => "°",
        MopProp.SpindleSpeed => "rpm",
        MopProp.Dwell => "s",
        MopProp.StepOver or MopProp.FlatClearingStepOver or MopProp.MaxCrossoverDistance => "× Ø",
        _ => "",
    };

    /// <summary>Rows that apply only while another property has a given value; null means always shown.</summary>
    private static Func<bool>? VisibleRule(MopContext ctx, string name) => name switch
    {
        MopProp.InlayMargin or MopProp.InlayGap => () => ctx.GetString(MopProp.InlayMode) != nameof(InlayMode.None),
        MopProp.FlatClearingStepOver or MopProp.FlatClearingDepthIncrement => () => ctx.GetDouble(MopProp.FlatClearingTool) > 0,
        MopProp.LeadInSpiralAngle => () => ctx.GetString(MopProp.LeadInType) == nameof(LeadMoveType.Spiral),
        MopProp.LeadInTangentRadius => () => ctx.GetString(MopProp.LeadInType) == nameof(LeadMoveType.Tangent),
        MopProp.LeadInFeedrate => () => ctx.GetString(MopProp.LeadInType) != nameof(LeadMoveType.None),
        MopProp.LeadOutSpiralAngle => () => ctx.GetString(MopProp.LeadOutType) == nameof(LeadMoveType.Spiral),
        MopProp.LeadOutTangentRadius => () => ctx.GetString(MopProp.LeadOutType) == nameof(LeadMoveType.Tangent),
        MopProp.LeadOutFeedrate => () => ctx.GetString(MopProp.LeadOutType) != nameof(LeadMoveType.None),
        MopProp.TabDistance or MopProp.TabMinimum or MopProp.TabMaximum or MopProp.TabSizeThreshold or MopProp.TabHeight or MopProp.TabWidth
            or MopProp.TabStyle or MopProp.TabUseLeadIns => () => ctx.GetString(MopProp.TabMethod) != nameof(TabMethod.None),
        _ => null,
    };

    private sealed record PropSlotValue(object Value);

    private static void SetSlot(Workspace ws, Mop mop, string name, object change, string label)
    {
        var old = mop.Properties.Get(name);
        void Apply()
        {
            if (change is PropSlotValue v) mop.Properties.SetValue(name, v.Value);
            else if ((PropState)change == PropState.Inherit) mop.Properties.SetInherit(name);
            else throw new ArgumentException("A Value needs a value.");
        }
        ws.Do($"Set {label}", Apply, () => mop.Properties.Put(name, old));
    }

    internal static object Parse(object template, string text) => template switch
    {
        double => RowText.ParseNumber(text),
        bool => RowText.ParseBool(text),
        _ => text,
    };

    internal static string Format(object v) => v switch
    {
        double d => RowText.Number(d),
        bool b => RowText.Bool(b),
        _ => v.ToString() ?? "",
    };

    /// <summary>"ClearancePlane" becomes "Clearance Plane".</summary>
    public static string Spaced(string name) => System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
}
