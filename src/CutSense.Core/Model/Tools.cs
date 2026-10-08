// WHAT: Tools, tool libraries, tool numbering and the lookup of tool data for a MOP
// (cam-styles-libraries.md, "Tool library", "Tool properties", "Tool name format").
// HOW: A tool library is a list of tools with unique Index values and a Tool Name Format with
// macros. Lookup gives explicit MOP values precedence over the library entry: a diameter of 0 or an
// Unspecified profile takes the library value. A tool number without a library entry is valid; the
// MOP then has to define diameter and profile itself.
using System.Globalization;

namespace CutSense.Core.Model;

public enum ToolProfile { Unspecified, EndMill, BullNose, BallNose, VCutter, Drill, Lathe }

public sealed class Tool
{
    public int Index { get; set; }
    public string Name { get; set; } = "";
    public double Diameter { get; set; }
    public ToolProfile Profile { get; set; } = ToolProfile.EndMill;
    public string ToolChange { get; set; } = "";
    public string Comment { get; set; } = "";

    // Informational in P1, used by the speeds and feeds calculator in P2.
    public double AxialDepthOfCut { get; set; }
    public double RadialDepthOfCut { get; set; }
    public string Coating { get; set; } = "";
    public double FluteLength { get; set; }
    public int Flutes { get; set; }
    public double HelixAngle { get; set; }
    public double Length { get; set; }
    public string Material { get; set; } = "";
    public double MaxRampAngle { get; set; }
    public string Notes { get; set; } = "";
    public string PartCode { get; set; } = "";
    public double ShankDiameter { get; set; }
    public double ToothLoad { get; set; }

    /// <summary>Included angle of a V cutter in degrees.</summary>
    public double VeeAngle { get; set; }
}

public sealed class ToolLibrary
{
    public ToolLibrary(string name) => Name = name;

    public string Name { get; set; }
    public string NameFormat { get; set; } = "{$diameter} mm - {$profile} - z={$flutes}";
    public List<Tool> Tools { get; } = new();

    public Tool? Find(int index) => Tools.FirstOrDefault(t => t.Index == index);

    public Tool Add(Tool tool)
    {
        if (Find(tool.Index) is not null) throw new ArgumentException($"Tool {tool.Index} exists in library '{Name}'.");
        if (tool.Name == "") tool.Name = FormatName(tool);
        Tools.Add(tool);
        Tools.Sort((a, b) => a.Index.CompareTo(b.Index));
        return tool;
    }

    /// <summary>Gives `tool` a new Index; following tools shift up while the number is taken.</summary>
    public void Renumber(Tool tool, int newIndex)
    {
        tool.Index = newIndex;
        var taken = newIndex;
        foreach (var t in Tools.Where(t => t != tool && t.Index >= newIndex).OrderBy(t => t.Index).ToList())
        {
            if (t.Index <= taken) t.Index = taken + 1;
            taken = t.Index;
        }
        Tools.Sort((a, b) => a.Index.CompareTo(b.Index));
    }

    public string FormatName(Tool t) => NameFormat
        .Replace("{$diameter}", Number(t.Diameter))
        .Replace("{$flutes}", t.Flutes.ToString(CultureInfo.InvariantCulture))
        .Replace("{$index}", t.Index.ToString(CultureInfo.InvariantCulture))
        .Replace("{$length}", Number(t.Length))
        .Replace("{$partcode}", t.PartCode)
        .Replace("{$profile}", ProfileName(t.Profile))
        .Replace("{$veeangle}", Number(t.VeeAngle));

    /// <summary>Rename all tools: applies the current format to every tool.</summary>
    public void RenameAll()
    {
        foreach (var t in Tools) t.Name = FormatName(t);
    }

    private static string Number(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    public static string ProfileName(ToolProfile p) => p switch
    {
        ToolProfile.EndMill => "End Mill",
        ToolProfile.BullNose => "Bull Nose",
        ToolProfile.BallNose => "Ball Nose",
        ToolProfile.VCutter => "V-Cutter",
        _ => p.ToString(),
    };
}

public readonly record struct ResolvedTool(double Diameter, ToolProfile Profile, Tool? Entry);

public static class ToolLookup
{
    /// <summary>Library name in force: the Machining's, else `Default-mm` or `Default-in`.</summary>
    public static string LibraryName(string machining, Units units) =>
        machining != "" ? machining : units == Units.Mm ? "Default-mm" : "Default-in";

    public static ResolvedTool Resolve(ToolLibrary? library, int number)
    {
        var entry = number != 0 ? library?.Find(number) : null;
        return new ResolvedTool(entry?.Diameter ?? 0, entry?.Profile ?? ToolProfile.Unspecified, entry);
    }
}

/// <summary>Which library tools a MOP type offers: V-Carve the V-cutters, Lathe the lathe tools, the rest all but lathe.</summary>
public static class ToolFilter
{
    public static bool Matches(MopType type, Tool tool) => type switch
    {
        MopType.VCarve => tool.Profile == ToolProfile.VCutter,
        MopType.Lathe => tool.Profile == ToolProfile.Lathe,
        _ => tool.Profile != ToolProfile.Lathe,
    };

    public static Tool? First(MopType type, ToolLibrary? library) => library?.Tools.FirstOrDefault(t => Matches(type, t));
}
