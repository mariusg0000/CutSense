// WHAT: The colour tokens of the three UI themes (ui-theme.md): every colour the UI and the drawing
// view use is a named token with one value per theme. Options with a value override the view tokens.
// HOW: Pure data, so the contrast rules are testable without the UI toolkit. Each theme defines the same
// token set (checked by tests). The view background is dark in every theme because thin coloured
// geometry reads best on a dark field.
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public enum Theme { Dark, Warm, Cool }

public static class Palette
{
    public static readonly string[] Tokens =
    {
        "Background", "Surface", "SurfaceRaised", "Overlay", "Border", "Divider",
        "Text", "TextMuted", "TextDisabled", "TextOnAccent",
        "Accent", "AccentHover", "AccentPressed", "AccentSubtle", "Hover", "FocusRing",
        "Success", "Warning", "Error", "Info",
        "ViewBackground", "ViewGrid", "ViewGridMajor", "ViewText", "ViewSelection", "ViewHover",
        "ViewToolpathLine", "ViewToolpathArc", "ViewRapid", "ViewCutWidth", "ViewStock",
        "ViewAxisX", "ViewAxisY", "ViewAxisZ", "ViewMarker",
    };

    public static IReadOnlyDictionary<string, Rgb> For(Theme theme) => theme switch
    {
        Theme.Warm => WarmTokens,
        Theme.Cool => CoolTokens,
        _ => DarkTokens,
    };

    /// <summary>True for themes with light panels (the toolkit then uses its light base variant).</summary>
    public static bool IsLight(Theme theme) => theme != Theme.Dark;

    /// <summary>The colour of a view token: the option value when set, else the theme's.</summary>
    public static Rgb View(Options options, string token) => token switch
    {
        "ViewBackground" => options.ViewBackgroundColor,
        "ViewText" => options.ViewTextColor,
        "ViewGrid" => options.GridColor,
        "ViewSelection" => options.SelectColor,
        "ViewCutWidth" => options.CutWidthColor,
        "ViewStock" => options.DefaultStockColor,
        "ViewToolpathLine" => options.ToolpathLineColor,
        "ViewToolpathArc" => options.ToolpathArcColor,
        "ViewRapid" => options.ToolpathRapidColor,
        _ => null,
    } ?? For(options.Theme)[token];

    private static Rgb C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);

    private static readonly Dictionary<string, Rgb> DarkTokens = new()
    {
        ["Background"] = C(24, 26, 31), ["Surface"] = C(30, 33, 39), ["SurfaceRaised"] = C(38, 42, 50), ["Overlay"] = C(44, 48, 57),
        ["Border"] = C(110, 118, 135), ["Divider"] = C(48, 53, 62),
        ["Text"] = C(226, 229, 235), ["TextMuted"] = C(154, 161, 175), ["TextDisabled"] = C(98, 105, 118), ["TextOnAccent"] = C(15, 23, 42),
        ["Accent"] = C(96, 165, 250), ["AccentHover"] = C(125, 181, 251), ["AccentPressed"] = C(74, 148, 234), ["AccentSubtle"] = C(33, 52, 82),
        ["Hover"] = C(44, 49, 58), ["FocusRing"] = C(96, 165, 250),
        ["Success"] = C(74, 222, 128), ["Warning"] = C(251, 191, 36), ["Error"] = C(248, 113, 113), ["Info"] = C(96, 165, 250),
        ["ViewBackground"] = C(22, 24, 28), ["ViewGrid"] = C(50, 55, 64), ["ViewGridMajor"] = C(70, 77, 90), ["ViewText"] = C(220, 224, 230),
        ["ViewSelection"] = C(255, 214, 64), ["ViewHover"] = C(120, 200, 255),
        ["ViewToolpathLine"] = C(60, 220, 120), ["ViewToolpathArc"] = C(240, 140, 60), ["ViewRapid"] = C(220, 80, 80),
        ["ViewCutWidth"] = C(90, 160, 220), ["ViewStock"] = C(180, 140, 90),
        ["ViewAxisX"] = C(205, 92, 92), ["ViewAxisY"] = C(80, 200, 120), ["ViewAxisZ"] = C(100, 149, 237), ["ViewMarker"] = C(255, 200, 0),
    };

    private static readonly Dictionary<string, Rgb> WarmTokens = new()
    {
        ["Background"] = C(244, 239, 230), ["Surface"] = C(251, 248, 242), ["SurfaceRaised"] = C(238, 231, 219), ["Overlay"] = C(255, 252, 247),
        ["Border"] = C(150, 138, 118), ["Divider"] = C(222, 213, 198),
        ["Text"] = C(43, 36, 29), ["TextMuted"] = C(107, 96, 82), ["TextDisabled"] = C(160, 150, 135), ["TextOnAccent"] = C(255, 255, 255),
        ["Accent"] = C(178, 84, 28), ["AccentHover"] = C(196, 98, 40), ["AccentPressed"] = C(150, 68, 20), ["AccentSubtle"] = C(247, 226, 208),
        ["Hover"] = C(232, 224, 210), ["FocusRing"] = C(178, 84, 28),
        ["Success"] = C(46, 125, 50), ["Warning"] = C(176, 106, 0), ["Error"] = C(192, 57, 43), ["Info"] = C(30, 100, 170),
        ["ViewBackground"] = C(36, 28, 24), ["ViewGrid"] = C(62, 52, 46), ["ViewGridMajor"] = C(84, 72, 64), ["ViewText"] = C(236, 226, 214),
        ["ViewSelection"] = C(255, 214, 64), ["ViewHover"] = C(120, 200, 255),
        ["ViewToolpathLine"] = C(60, 220, 120), ["ViewToolpathArc"] = C(240, 140, 60), ["ViewRapid"] = C(220, 80, 80),
        ["ViewCutWidth"] = C(90, 160, 220), ["ViewStock"] = C(180, 140, 90),
        ["ViewAxisX"] = C(205, 92, 92), ["ViewAxisY"] = C(80, 200, 120), ["ViewAxisZ"] = C(100, 149, 237), ["ViewMarker"] = C(255, 200, 0),
    };

    private static readonly Dictionary<string, Rgb> CoolTokens = new()
    {
        ["Background"] = C(232, 238, 244), ["Surface"] = C(244, 247, 250), ["SurfaceRaised"] = C(223, 231, 240), ["Overlay"] = C(250, 252, 254),
        ["Border"] = C(120, 138, 160), ["Divider"] = C(205, 214, 225),
        ["Text"] = C(24, 34, 48), ["TextMuted"] = C(80, 96, 116), ["TextDisabled"] = C(140, 152, 168), ["TextOnAccent"] = C(255, 255, 255),
        ["Accent"] = C(8, 120, 140), ["AccentHover"] = C(12, 140, 160), ["AccentPressed"] = C(6, 98, 116), ["AccentSubtle"] = C(209, 238, 243),
        ["Hover"] = C(214, 224, 236), ["FocusRing"] = C(8, 120, 140),
        ["Success"] = C(30, 120, 70), ["Warning"] = C(170, 100, 0), ["Error"] = C(190, 50, 50), ["Info"] = C(30, 100, 170),
        ["ViewBackground"] = C(20, 28, 40), ["ViewGrid"] = C(44, 56, 72), ["ViewGridMajor"] = C(64, 80, 100), ["ViewText"] = C(220, 230, 240),
        ["ViewSelection"] = C(255, 214, 64), ["ViewHover"] = C(120, 200, 255),
        ["ViewToolpathLine"] = C(60, 220, 120), ["ViewToolpathArc"] = C(240, 140, 60), ["ViewRapid"] = C(220, 80, 80),
        ["ViewCutWidth"] = C(90, 160, 220), ["ViewStock"] = C(180, 140, 90),
        ["ViewAxisX"] = C(205, 92, 92), ["ViewAxisY"] = C(80, 200, 120), ["ViewAxisZ"] = C(100, 149, 237), ["ViewMarker"] = C(255, 200, 0),
    };
}
