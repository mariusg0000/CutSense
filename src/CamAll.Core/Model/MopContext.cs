// WHAT: Value resolution for one MOP (document-model.md, cam-styles-libraries.md, cam-operations-common.md):
// explicit Value, else the style chain, else Auto (computed from the stock), else the schema default;
// the cache update of resolved values; the tool number, diameter, profile and library cascade.
// HOW: Resolve is read-only. UpdateCache stores the resolved value of every Default and Auto
// property of the MOP in the document and asks about changes through PropertyCache. Auto
// Stock Surface is the stock top, Auto Target Depth cuts through the stock; with no stock defined an
// Auto property falls back to the schema default.
namespace CamAll.Core.Model;

public sealed class MopContext
{
    public MopContext(Machining machining, Part part, Mop mop, StyleResolver styles)
    {
        Machining = machining;
        Part = part;
        Mop = mop;
        Styles = styles;
    }

    public Machining Machining { get; }
    public Part Part { get; }
    public Mop Mop { get; }
    public StyleResolver Styles { get; }

    /// <summary>The Part's stock if defined, else the Machining stock.</summary>
    public Stock Stock => Part.Stock.IsDefined ? Part.Stock : Machining.Stock;

    public object Resolve(string name) => ResolveWithSource(name).Value;

    /// <summary>The resolved value and where it came from (style name and level, "Auto", or "Value"/"Schema").</summary>
    public (object Value, string Source) ResolveWithSource(string name)
    {
        var def = MopSchema.Find(name) ?? throw new ArgumentException($"Unknown MOP property '{name}'.");
        var slot = Mop.Properties.Get(name);
        if (slot.State == PropState.Value && slot.Value is not null) return (slot.Value, "Value");
        var state = slot.State;
        object? styleValue = null;
        string? styleName = null;
        if (state == PropState.Default)
        {
            var r = Styles.Resolve(name, Mop.Style, Part.Style, Machining.Style);
            state = r.State;
            styleValue = r.Value;
            styleName = r.Level is null ? null : $"{r.Level}:{r.StyleName}";
            if (state == PropState.Value && styleValue is not null) return (styleValue, styleName!);
        }
        if (state == PropState.Auto && Auto(name) is { } auto) return (auto, "Auto");
        return (def.Default, "Schema");
    }

    public double GetDouble(string name) => (double)Resolve(name);
    public string GetString(string name) => (string)Resolve(name);
    public bool GetBool(string name) => (bool)Resolve(name);
    public T GetEnum<T>(string name) where T : struct, Enum => Enum.Parse<T>(GetString(name));

    private object? Auto(string name) => name switch
    {
        MopProp.StockSurface when Stock.IsDefined && Mop.Type == MopType.Lathe => Stock.SizeY / 2,
        MopProp.StockSurface when Stock.IsDefined => Stock.Surface,
        MopProp.TargetDepth when Stock.IsDefined => Stock.Surface - Stock.SizeZ,
        _ => null,
    };

    /// <summary>
    /// Stores the resolved value of every Default or Auto property of the MOP's type in the MOP.
    /// Returns false when the user cancelled a conflict; the other properties are still updated.
    /// </summary>
    public bool UpdateCache(CacheConflictAction preset, Func<CacheConflict, ConflictChoice> ask)
    {
        var all = true;
        foreach (var def in MopSchema.For(Mop.Type))
        {
            if (Mop.Properties.Get(def.Name).State == PropState.Value) continue;
            var (value, source) = ResolveWithSource(def.Name);
            all &= PropertyCache.Update(Mop.Properties, def.Name, value, source, preset, ask);
        }
        return all;
    }

    // ------------------------------------------------------------------ tool

    public int ToolNumber => ToolLookup.ToolNumber((int)GetDouble(MopProp.ToolNumber), Part.ToolNumber, Machining.ToolNumber);

    public string ToolLibraryName(Units units) => ToolLookup.LibraryName(Part.ToolLibrary, Machining.ToolLibrary, units);

    /// <summary>Tool data: explicit MOP values, then the Part's, then the Machining's, then the library entry.</summary>
    public ResolvedTool ResolveTool(ToolLibrary? library)
    {
        var diameter = FirstPositive(GetDouble(MopProp.ToolDiameter), Part.ToolDiameter, Machining.ToolDiameter);
        var profile = Enum.Parse<ToolProfile>(GetString(MopProp.ToolProfile));
        if (profile == ToolProfile.Unspecified) profile = Part.ToolProfile;
        if (profile == ToolProfile.Unspecified) profile = Machining.ToolProfile;
        return ToolLookup.Resolve(library, ToolNumber, diameter, profile);
    }

    private static double FirstPositive(params double[] values) => values.FirstOrDefault(v => v > 0);
}
