// WHAT: The global configuration (config-system.md): display, interaction, geometry and file options
// with their defaults, saved as one JSON file in the system folder, and the property rows the
// Options dialog and the System tab show.
// HOW: Each option is a public property with an [Option] attribute giving its category and help text.
// Load reads the file over the defaults and keeps unknown keys, which are written back unchanged;
// an unreadable file yields defaults and a message. Rows are generated from the attributes by
// reflection, so adding an option is one property. Values are applied immediately (no undo).
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CutSense.Core.Io;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

[AttributeUsage(AttributeTargets.Property)]
public sealed class OptionAttribute : Attribute
{
    public OptionAttribute(string category, string description)
    {
        Category = category;
        Description = description;
    }

    public string Category { get; }
    public string Description { get; }
}

public enum RotationMode { AltLeft, LeftMiddle, LeftRight }

public enum OutFilePrompt { IfExists, Always, Never }

public enum ProjectionMode { Orthographic, Perspective }

public enum PrintColor { Colour, Monochrome, BlackAndWhite }

public enum PrintOrientation { Landscape, Portrait }

public sealed class GridInfo
{
    public double MinX { get; set; }
    public double MinY { get; set; }
    public double MaxX { get; set; }
    public double MaxY { get; set; }
    public double Major { get; set; }
    public double Minor { get; set; }
}

public sealed class Options
{
    public const string FileName = "settings.json";

    // ------------------------------------------------------------------ display

    [Option("Display", "Orthographic keeps dimensions independent of depth; Perspective shrinks distant objects.")]
    public ProjectionMode ViewProjectionMode { get; set; } = ProjectionMode.Orthographic;

    [Option("Display", "Perspective eye distance as a multiple of the viewport height; smaller gives a stronger effect.")]
    public double ViewFocalLengthScale { get; set; } = 2;

    [Option("Display", "Colour theme of the application: Dark, Warm or Cool.")]
    public Theme Theme { get; set; } = Theme.Dark;

    [Option("Display", "Language of the user interface: English or the name of a file in the translations folder of the system folder; applied at the next start.")]
    public string Language { get; set; } = "English";

    [Option("Display", "Background colour of the drawing view; empty uses the theme colour (so for the other view colours below).")]
    public Rgb? ViewBackgroundColor { get; set; }

    [Option("Display", "Colour of text drawn in the view.")]
    public Rgb? ViewTextColor { get; set; }

    [Option("Display", "Colour of the grid.")]
    public Rgb? GridColor { get; set; }

    [Option("Display", "Colour of selected shapes.")]
    public Rgb? SelectColor { get; set; }

    [Option("Display", "Percent by which unselected shapes fade while a selection exists.")]
    public double SelectFade { get; set; } = 50;

    [Option("Display", "Colour of the cut width region along toolpaths.")]
    public Rgb? CutWidthColor { get; set; }

    [Option("Display", "Colour of the stock block of a new drawing.")]
    public Rgb? DefaultStockColor { get; set; }

    [Option("Display", "Colour of straight toolpath feed moves.")]
    public Rgb? ToolpathLineColor { get; set; }

    [Option("Display", "Colour of toolpath arc moves.")]
    public Rgb? ToolpathArcColor { get; set; }

    [Option("Display", "Colour of rapid moves.")]
    public Rgb? ToolpathRapidColor { get; set; }

    [Option("Display", "Angle in degrees between the display segments of arcs; smaller is smoother.")]
    public double ArcDisplayDegrees { get; set; } = 3;

    [Option("Display", "Draw surfaces as wireframe instead of shaded faces.")]
    public bool View3DWireframe { get; set; }

    [Option("Display", "Do not draw surface faces whose normal points away from the viewer (right-hand rule).")]
    public bool BackfaceCulling { get; set; } = true;

    [Option("Display", "Show the grid.")]
    public bool ShowGrid { get; set; } = true;

    [Option("Display", "Grid of metric drawings; Major and Minor are units per step.")]
    public GridInfo GridMetric { get; set; } = new() { MinX = -500, MinY = -500, MaxX = 500, MaxY = 500, Major = 10, Minor = 1 };

    [Option("Display", "Grid of inch drawings; Major and Minor are units per step.")]
    public GridInfo GridInch { get; set; } = new() { MinX = -20, MinY = -20, MaxX = 20, MaxY = 20, Major = 1, Minor = 0.0625 };

    [Option("Display", "Text shown in the message area while calculating.")]
    public string ThinkingMessage { get; set; } = "Thinking...";

    // ------------------------------------------------------------------ print

    [Option("Print", "Colour prints layer colours (a colour equal to the white page prints black); Monochrome prints grey levels; BlackAndWhite prints black.")]
    public PrintColor PrintColor { get; set; } = PrintColor.Colour;

    [Option("Print", "Width in mm of the border around the page content; 0 disables it.")]
    public double PrintBorderSize { get; set; }

    [Option("Print", "Top margin in mm.")]
    public double PrintMarginTop { get; set; } = 10;

    [Option("Print", "Bottom margin in mm.")]
    public double PrintMarginBottom { get; set; } = 10;

    [Option("Print", "Left margin in mm.")]
    public double PrintMarginLeft { get; set; } = 10;

    [Option("Print", "Right margin in mm.")]
    public double PrintMarginRight { get; set; } = 10;

    [Option("Print", "Orientation of the A4 page.")]
    public PrintOrientation PrintPageOrientation { get; set; } = PrintOrientation.Landscape;

    [Option("Print", "Multiplier of the layer pen widths; with pen width 0 lines print as hairlines.")]
    public double PrintLineWidthScale { get; set; } = 1;

    // ------------------------------------------------------------------ interaction

    [Option("Interaction", "Points snap to the minor grid units.")]
    public bool SnapToGrid { get; set; }

    [Option("Interaction", "Points snap to control points, centres and intersections.")]
    public bool SnapToPoints { get; set; } = true;

    [Option("Interaction", "View rotation gesture: Alt+left drag, hold middle then drag left, or hold right then drag left.")]
    public RotationMode RotationMode { get; set; } = RotationMode.AltLeft;

    [Option("Interaction", "Selecting an object in the view expands and scrolls the tree to it.")]
    public bool SelectedEntityFocus { get; set; } = true;

    [Option("Interaction", "Rotate, move, resize and array copies are baked into the entity and the transform is reset where possible.")]
    public bool AutoApplyTransformations { get; set; } = true;

    [Option("Interaction", "Property changes regenerate toolpaths at once; when off, press Ctrl+T.")]
    public bool AutoRegenerateToolpaths { get; set; } = true;

    [Option("Interaction", "Number of undo steps kept.")]
    public int UndoDepth { get; set; } = 100;

    // ------------------------------------------------------------------ geometry

    [Option("Geometry", "Maximum error, in drawing units, when splines are converted for operations.")]
    public double SplineToPolylineTolerance { get; set; } = 0.01;

    [Option("Geometry", "Maximum error of text outlines converted to polylines, in drawing units.")]
    public double TextCurveTolerance { get; set; } = 0.01;

    [Option("Geometry", "Tolerance when arcs are fitted to line segments; 0 computes it automatically.")]
    public double ArcFitTolerance { get; set; }

    // ------------------------------------------------------------------ files

    [Option("Files", "Native file used for new drawings and for non-native files opened.")]
    public string DrawingTemplate { get; set; } = "";

    [Option("Files", "STEP import: chord deviation of curved faces, in drawing units.")]
    public double StepResolution { get; set; } = 0.05;

    [Option("Files", "Gerber import: merge all files into one unioned layer.")]
    public bool GerberFlatten { get; set; }

    [Option("Files", "Gerber import: subtract clear-polarity shapes from the shapes before them.")]
    public bool GerberSubtractLayers { get; set; } = true;

    [Option("Files", "Gerber import: union the shapes of each layer.")]
    public bool GerberUnionLayers { get; set; }

    [Option("Files", "Gerber import: union each trace into an outline; off keeps traces as line and arc sections.")]
    public bool GerberUnionTraces { get; set; }

    [Option("Files", "Units of new drawings; a template overrides it.")]
    public Units DrawingUnits { get; set; } = Units.Mm;

    [Option("Files", "Number of .b1, .b2, ... backups kept when saving.")]
    public int FileBackups { get; set; } = 2;

    [Option("Files", "Extension suggested for gcode files.")]
    public string DefaultGcodeExtension { get; set; } = ".nc";

    [Option("Files", "External editor command for Edit gcode; empty uses the system default.")]
    public string GcodeEditor { get; set; } = "";

    [Option("Files", "When the gcode destination is asked: IfExists, Always or Never.")]
    public OutFilePrompt OutFilePrompt { get; set; } = OutFilePrompt.IfExists;

    [Option("Files", "Font of text entities without a font.")]
    public string DefaultFontFamily { get; set; } = "Sans";

    [Option("Files", "Colour of new layers.")]
    public Rgb DefaultLayerColor { get; set; } = new(255, 255, 255);

    [Option("Files", "Message verbosity: 0 errors only, 1 plus warnings, 2 plus statistics, 3 and 4 information.")]
    public int DiagnosticLevel { get; set; } = 1;

    [Option("Agent", "Let an external AI agent (MCP client) edit the open document; listens on 127.0.0.1 only. Applied at the next start.")]
    public bool AgentServerEnabled { get; set; }

    [Option("Agent", "TCP port of the agent server on 127.0.0.1.")]
    public int AgentServerPort { get; set; } = 21345;

    [Option("Files", "Save the settings when the application exits.")]
    public bool SaveSettingsOnExit { get; set; } = true;

    [Option("Files", "Root folder of libraries, post processors, templates and samples; accepts {$user}, {$common} and {$home}.")]
    public string SystemPath { get; set; } = SystemFolder.DefaultPath;

    /// <summary>Most recently used drawing files, newest first (File menu); not shown in the options grid.</summary>
    public List<string> RecentFiles { get; set; } = new();

    /// <summary>Folder of the last file dialog; used as the last resort start folder.</summary>
    public string LastFolder { get; set; } = "";

    public void AddRecent(string path)
    {
        RecentFiles.RemoveAll(p => p == path);
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 8) RecentFiles.RemoveRange(8, RecentFiles.Count - 8);
    }

    // Window layout restored at the next start (ui-stages.md, Project and Properties panels); not shown as options.
    public int ActiveWorkspace { get; set; }
    public bool ProjectPanelOpen { get; set; } = true;
    public double ProjectPanelWidth { get; set; } = 260;
    public bool PropertiesPanelOpen { get; set; } = true;
    public double PropertiesPanelWidth { get; set; } = 340;
    public bool MessagesOpen { get; set; }
    public double MessagesHeight { get; set; } = 180;

    /// <summary>Main window bounds; a null position means not stored yet.</summary>
    public double? WindowX { get; set; }
    public double? WindowY { get; set; }
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 820;
    public bool WindowMaximized { get; set; }
    public Dictionary<string, List<string>> Toolboxes { get; set; } = ToolboxLayout.NewToolboxes();

    /// <summary>Keys of the file this version does not know; written back unchanged.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    // ------------------------------------------------------------------ persistence

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        IncludeFields = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(), new RgbConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static Options FromJson(string json) => JsonSerializer.Deserialize<Options>(json, Json) ?? new Options();

    /// <summary>Reads the file; a missing file gives defaults silently, a corrupt one defaults and a message.</summary>
    public static Options Load(string path, out string? problem)
    {
        problem = null;
        if (!File.Exists(path)) return new Options();
        try { return FromJson(File.ReadAllText(path)); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            problem = $"Settings file {path} could not be read ({e.Message}); defaults are used.";
            return new Options();
        }
    }

    public void Save(string path, int backups)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        Backups.Rotate(path, backups);
        File.WriteAllText(path, ToJson());
    }

    public GridInfo GridFor(Units units) => units == Units.Inch ? GridInch : GridMetric;

    // ------------------------------------------------------------------ rows

    /// <summary>One row per option for the Options dialog and the System tab; `onChange` runs after each edit.</summary>
    public List<PropertyRow> Rows(Action? onChange = null)
    {
        var rows = new List<PropertyRow>();
        foreach (var p in typeof(Options).GetProperties())
        {
            if (p.GetCustomAttribute<OptionAttribute>() is not { } attr) continue;
            var prop = p;
            var nullable = Nullable.GetUnderlyingType(p.PropertyType);
            var type = nullable ?? p.PropertyType;
            if (type == typeof(GridInfo))
            {
                var grid = (GridInfo)p.GetValue(this)!;
                rows.Add(new PropertyRow
                {
                    Category = attr.Category,
                    Name = PropertyRows.Spaced(p.Name),
                    Description = attr.Description + " Format: MinX, MinY, MaxX, MaxY, Major, Minor.",
                    Get = () => string.Join(", ", new[] { grid.MinX, grid.MinY, grid.MaxX, grid.MaxY, grid.Major, grid.Minor }.Select(RowText.Number)),
                    Set = text =>
                    {
                        var v = text.Split(',').Select(RowText.ParseNumber).ToArray();
                        if (v.Length != 6 || v[4] <= 0 || v[5] <= 0) throw new FormatException("Expected six numbers; Major and Minor must be above 0.");
                        (grid.MinX, grid.MinY, grid.MaxX, grid.MaxY, grid.Major, grid.Minor) = (v[0], v[1], v[2], v[3], v[4], v[5]);
                        onChange?.Invoke();
                    },
                });
                continue;
            }
            rows.Add(new PropertyRow
            {
                Category = attr.Category,
                Name = PropertyRows.Spaced(p.Name),
                Description = attr.Description,
                Kind = type == typeof(bool) ? RowKind.Bool : type == typeof(Rgb) ? RowKind.Color
                    : type.IsEnum ? RowKind.Choice : type == typeof(double) || type == typeof(int) ? RowKind.Number : RowKind.Text,
                Choices = type.IsEnum ? Enum.GetNames(type) : Array.Empty<string>(),
                Get = () => prop.GetValue(this) is { } v ? Format(v) : "",
                Set = text =>
                {
                    // An empty text clears an optional value (view colours then follow the theme).
                    prop.SetValue(this, nullable is not null && text.Trim().Length == 0 ? null : Parse(type, text));
                    onChange?.Invoke();
                },
            });
        }
        return rows;
    }

    private static string Format(object v) => v switch
    {
        double d => RowText.Number(d),
        bool b => RowText.Bool(b),
        Rgb c => RowText.Color(c),
        _ => v.ToString() ?? "",
    };

    private static object Parse(Type type, string text)
    {
        if (type == typeof(double)) return RowText.ParseNumber(text);
        if (type == typeof(int)) return (int)Math.Round(RowText.ParseNumber(text));
        if (type == typeof(bool)) return RowText.ParseBool(text);
        if (type == typeof(Rgb)) return RowText.ParseColor(text);
        if (type.IsEnum) return Enum.TryParse(type, text.Trim(), true, out var e) ? e! : throw new FormatException($"'{text}' is not one of {string.Join(", ", Enum.GetNames(type))}.");
        return text;
    }

    private sealed class RgbConverter : JsonConverter<Rgb>
    {
        public override Rgb Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            RowText.ParseColor(reader.GetString() ?? "");

        public override void Write(Utf8JsonWriter writer, Rgb value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
