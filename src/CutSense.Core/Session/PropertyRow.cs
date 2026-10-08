// WHAT: One line of the property grid, independent of any UI toolkit: category, name, help text, the
// kind of editor and the text value with its setter (ui-workspace.md, Drawing tab; document-model.md,
// property value states).
// HOW: Values travel as text so one grid control can edit every object. Set parses the text and applies
// it through the Workspace as an undoable change; it throws FormatException for text that is not a
// valid value. Rows of MOP properties also carry the own/inherited state (IsOwn, Reset), the inherited
// value as Placeholder, a unit, a visibility rule and the inspector section.
using System.Globalization;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public enum RowKind { Text, MultiLine, Number, Bool, Choice, Color, Readonly, Segmented, Info }

public sealed class PropertyRow
{
    public required string Category { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = "";
    public RowKind Kind { get; init; } = RowKind.Text;
    public IReadOnlyList<string> Choices { get; init; } = Array.Empty<string>();

    /// <summary>Hidden in the Basic view unless the value differs from its default.</summary>
    public bool Advanced { get; init; }

    public required Func<string> Get { get; init; }
    public Action<string>? Set { get; init; }

    public string Unit { get; init; } = "";

    /// <summary>Inspector section of a MOP row; empty for other rows.</summary>
    public string Section { get; init; } = "";

    /// <summary>The row is shown only while this returns true.</summary>
    public Func<bool>? Visible { get; init; }

    /// <summary>Text of the value the row falls back to when it is not own (preset or default).</summary>
    public Func<string>? Placeholder { get; init; }

    /// <summary>True when the row holds its own value instead of inheriting it.</summary>
    public Func<bool>? IsOwn { get; init; }

    /// <summary>Returns the row to the inherited value; null when the row cannot inherit.</summary>
    public Action? Reset { get; init; }

    public bool IsReadonly => Set is null || Kind is RowKind.Readonly or RowKind.Info;
    public bool IsShown => Visible?.Invoke() ?? true;
    public bool IsExplicit => IsOwn?.Invoke() ?? false;
}

/// <summary>Text forms of values used by the grid.</summary>
public static class RowText
{
    public static string Number(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    public static string Bool(bool v) => v ? "True" : "False";

    public static string Point(Point3 p) => $"{Number(p.X)}, {Number(p.Y)}, {Number(p.Z)}";

    public static string Points(IEnumerable<Point3> points) => string.Join("; ", points.Select(Point));

    public static double ParseNumber(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v : throw new FormatException($"'{text}' is not a number.");

    public static bool ParseBool(string text) => text.Trim().ToLowerInvariant() switch
    {
        "true" or "yes" or "1" or "on" => true,
        "false" or "no" or "0" or "off" => false,
        _ => throw new FormatException($"'{text}' is not True or False."),
    };

    public static Point3 ParsePoint(string text)
    {
        var parts = text.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3) throw new FormatException($"'{text}' is not a point (X, Y, Z).");
        return new Point3(ParseNumber(parts[0]), ParseNumber(parts[1]), parts.Length == 3 ? ParseNumber(parts[2]) : 0);
    }

    public static List<Point3> ParsePoints(string text) =>
        text.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(ParsePoint).ToList();

    public static List<int> ParseIds(string text) =>
        text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : throw new FormatException($"'{s}' is not an ID.")).ToList();

    public static string Color(Rgb c) => c.ToString();

    public static Rgb ParseColor(string text)
    {
        var s = text.Trim().TrimStart('#');
        if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            throw new FormatException($"'{text}' is not a colour (#RRGGBB).");
        return new Rgb(System.Convert.ToByte(s[..2], 16), System.Convert.ToByte(s[2..4], 16), System.Convert.ToByte(s[4..], 16));
    }
}
