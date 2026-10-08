// WHAT: Value resolution for one MOP (cam-parameters-presets.md, cam-operations-common.md): own value,
// else the preset value, else Auto (computed from the stock), else the schema default; the cache
// update of resolved values; the tool number, diameter, profile and library cascade.
// HOW: Resolve is read-only. UpdateCache stores the resolved value of every inherited property of
// the MOP in the document and asks about changes through PropertyCache. Auto Stock Surface is the
// stock top, Auto Target Depth cuts through the stock; with no stock defined Auto gives nothing and
// the schema default applies.
namespace CutSense.Core.Model;

public sealed class MopContext
{
    public MopContext(Machining machining, Part part, Mop mop, PresetResolver presets)
    {
        Machining = machining;
        Part = part;
        Mop = mop;
        Presets = presets;
    }

    public Machining Machining { get; }
    public Part Part { get; }
    public Mop Mop { get; }
    public PresetResolver Presets { get; }

    /// <summary>The Part's stock if defined, else the Machining stock.</summary>
    public Stock Stock => Part.Stock.IsDefined ? Part.Stock : Machining.Stock;

    public object Resolve(string name) => ResolveWithSource(name).Value;

    /// <summary>The resolved value and where it came from: "Own", "Preset:&lt;name&gt;", "Auto" or "Schema".</summary>
    public (object Value, string Source) ResolveWithSource(string name)
    {
        var def = MopSchema.Find(name) ?? throw new ArgumentException($"Unknown MOP property '{name}'.");
        var slot = Mop.Properties.Get(name);
        if (slot.State == PropState.Value && slot.Value is not null) return (slot.Value, "Own");
        return ResolveInherited(name);
    }

    /// <summary>The value the property falls back to when it has no own value: preset, Auto or schema default.</summary>
    public (object Value, string Source) ResolveInherited(string name)
    {
        var def = MopSchema.Find(name) ?? throw new ArgumentException($"Unknown MOP property '{name}'.");
        if (Presets.Value(Mop.Preset, name) is { } fromPreset) return (fromPreset, $"Preset:{Mop.Preset}");
        if (Auto(name) is { } auto) return (auto, "Auto");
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
    /// Stores the resolved value of every inherited property of the MOP's type in the MOP.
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

    public int ToolNumber => (int)GetDouble(MopProp.ToolNumber);

    public string ToolLibraryName(Units units) => ToolLookup.LibraryName(Machining.ToolLibrary, units);

    /// <summary>Tool data of the library entry chosen by the MOP's tool number; Entry is null when there is none.</summary>
    public ResolvedTool ResolveTool(ToolLibrary? library) => ToolLookup.Resolve(library, ToolNumber);

    /// <summary>Tool data of the library entry whose number is the value of `property` (0 = none).</summary>
    public ResolvedTool ResolveTool(ToolLibrary? library, string property) => ToolLookup.Resolve(library, (int)GetDouble(property));

    /// <summary>Error text when the MOP's tool is not in the library, else null.</summary>
    public string? ToolError(ToolLibrary? library)
    {
        if (ToolNumber == 0) return "Error: choose a tool from the library";
        return ResolveTool(library).Entry is null ? $"Error: tool T{ToolNumber} is not in library '{library?.Name ?? ToolLibraryName(Units.Mm)}'" : null;
    }
}
