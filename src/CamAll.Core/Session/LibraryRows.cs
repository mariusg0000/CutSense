// WHAT: Property grid rows and edit commands for the System tab libraries (cam-parameters-presets.md):
// preset libraries and their presets, tool libraries and their tools.
// HOW: Libraries are system-wide, so edits are applied directly (not undoable) and mark the library as
// modified on the Workspace; Tools - Save settings writes the modified ones. Preset property rows reuse
// the MOP row conventions (Inherit / Value state, Basic / Advanced) over the preset's PropertySet.
using CamAll.Core.Model;

namespace CamAll.Core.Session;

public static class LibraryRows
{
    public static List<PropertyRow> For(Workspace ws, object node) => node switch
    {
        PresetLibrary => new List<PropertyRow>(),
        Preset p when OwnerOf(ws, p) is { } lib => PresetRows(ws, lib, p),
        ToolLibrary t => ToolLibraryRows(ws, t),
        Tool t when OwnerOf(ws, t) is { } lib => ToolRows(ws, lib, t),
        _ => new List<PropertyRow>(),
    };

    public static PresetLibrary? OwnerOf(Workspace ws, Preset preset) => ws.Libraries.Presets.FirstOrDefault(l => l.Presets.Contains(preset));

    public static ToolLibrary? OwnerOf(Workspace ws, Tool tool) => ws.Libraries.Tools.FirstOrDefault(l => l.Tools.Contains(tool));

    // ---------------------------------------------------------------- commands

    public static Preset AddPreset(Workspace ws, PresetLibrary lib, string name)
    {
        var preset = lib.Add(name);
        ws.MarkLibraryModified(lib);
        return preset;
    }

    public static void RemovePreset(Workspace ws, PresetLibrary lib, Preset preset)
    {
        lib.Remove(preset);
        ws.MarkLibraryModified(lib);
    }

    /// <summary>Adds a tool with the next free index to `lib`.</summary>
    public static Tool AddTool(Workspace ws, ToolLibrary lib)
    {
        var tool = lib.Add(new Tool { Index = (lib.Tools.Count == 0 ? 0 : lib.Tools.Max(t => t.Index)) + 1, Diameter = 3, Flutes = 2 });
        ws.MarkLibraryModified(lib);
        return tool;
    }

    public static void RemoveTool(Workspace ws, ToolLibrary lib, Tool tool)
    {
        lib.Tools.Remove(tool);
        ws.MarkLibraryModified(lib);
    }

    // -------------------------------------------------------------- presets

    private static readonly List<PropDef> AllPresetProps = Enum.GetValues<MopType>()
        .SelectMany(MopSchema.For).DistinctBy(d => d.Name).ToList();

    private static List<PropertyRow> PresetRows(Workspace ws, PresetLibrary lib, Preset preset)
    {
        var rows = new List<PropertyRow>
        {
            new()
            {
                Category = "General", Name = "Name", Description = "Name of the preset.",
                Get = () => preset.Name,
                Set = t => { lib.Rename(preset, t.Trim()); ws.MarkLibraryModified(lib); },
            },
        };
        foreach (var def in AllPresetProps) rows.Add(PresetPropertyRow(ws, lib, preset, def));
        return rows;
    }

    private static PropertyRow PresetPropertyRow(Workspace ws, PresetLibrary lib, Preset preset, PropDef def)
    {
        var name = def.Name;
        var kind = def.Default switch
        {
            double => RowKind.Number,
            bool => RowKind.Bool,
            _ when PropertyRows.EnumProps.ContainsKey(name) || PropertyRows.TextChoices.ContainsKey(name) => RowKind.Choice,
            _ => RowKind.MultiLine,
        };
        var choices = PropertyRows.EnumProps.TryGetValue(name, out var enumType) ? Enum.GetNames(enumType)
            : PropertyRows.TextChoices.GetValueOrDefault(name) ?? Array.Empty<string>();
        return new PropertyRow
        {
            Category = PropertyRows.CategoryOf(name),
            Name = PropertyRows.Spaced(name),
            Description = MopHelp.Text(name),
            Kind = kind,
            Choices = choices,
            Advanced = PropertyRows.AdvancedMop.Contains(name),
            Get = () => preset.Properties.Get(name) is { State: PropState.Value, Value: { } v } ? PropertyRows.Format(v) : PropertyRows.Format(def.Default),
            Set = text => { preset.Properties.SetValue(name, PropertyRows.Parse(def.Default, text)); ws.MarkLibraryModified(lib); },
            GetState = () => preset.Properties.Get(name).State,
            SetState = state =>
            {
                if (state != PropState.Inherit) throw new ArgumentException("A Value needs a value.");
                preset.Properties.SetInherit(name);
                ws.MarkLibraryModified(lib);
            },
        };
    }

    // ---------------------------------------------------------------- tools

    private static List<PropertyRow> ToolLibraryRows(Workspace ws, ToolLibrary lib) => new()
    {
        new PropertyRow { Category = "General", Name = "Name", Description = "Name of the library (its file name).", Get = () => lib.Name },
        new PropertyRow
        {
            Category = "General", Name = "Name Format", Description = "Pattern for tool names: {$diameter}, {$profile}, {$flutes}, {$index}, {$length}, {$partcode}, {$veeangle}. Renames all tools.",
            Get = () => lib.NameFormat,
            Set = t => { lib.NameFormat = t; lib.RenameAll(); ws.MarkLibraryModified(lib); },
        },
    };

    private static PropertyRow ToolNum(Workspace ws, ToolLibrary lib, string name, string help, Func<double> get, Action<double> set, bool adv = false) => new()
    {
        Category = adv ? "Details" : "General", Name = name, Description = help, Kind = RowKind.Number, Advanced = adv,
        Get = () => RowText.Number(get()),
        Set = t => { set(RowText.ParseNumber(t)); ws.MarkLibraryModified(lib); },
    };

    private static PropertyRow ToolText(Workspace ws, ToolLibrary lib, string name, string help, Func<string> get, Action<string> set, bool adv = true) => new()
    {
        Category = adv ? "Details" : "General", Name = name, Description = help, Advanced = adv,
        Get = get,
        Set = t => { set(t); ws.MarkLibraryModified(lib); },
    };

    private static List<PropertyRow> ToolRows(Workspace ws, ToolLibrary lib, Tool t) => new()
    {
        ToolNum(ws, lib, "Index", "Tool number; the other tools shift up when it is taken.", () => t.Index, v => lib.Renumber(t, (int)v)),
        ToolText(ws, lib, "Name", "Tool name; Name Format of the library regenerates it.", () => t.Name, v => t.Name = v, adv: false),
        ToolNum(ws, lib, "Diameter", "Cutting diameter.", () => t.Diameter, v => t.Diameter = v),
        new PropertyRow
        {
            Category = "General", Name = "Profile", Description = "Tool shape.", Kind = RowKind.Choice, Choices = Enum.GetNames<ToolProfile>(),
            Get = () => t.Profile.ToString(),
            Set = v => { t.Profile = Enum.TryParse<ToolProfile>(v, true, out var p) ? p : throw new FormatException($"'{v}' is not a tool profile."); ws.MarkLibraryModified(lib); },
        },
        ToolNum(ws, lib, "Flutes", "Number of teeth.", () => t.Flutes, v => t.Flutes = (int)v),
        ToolNum(ws, lib, "Vee Angle", "Included angle of a V cutter, degrees.", () => t.VeeAngle, v => t.VeeAngle = v),
        ToolNum(ws, lib, "Tooth Load", "Feed per tooth, used by the speeds and feeds calculator.", () => t.ToothLoad, v => t.ToothLoad = v),
        ToolNum(ws, lib, "Axial Depth Of Cut", "Recommended depth of cut.", () => t.AxialDepthOfCut, v => t.AxialDepthOfCut = v, adv: true),
        ToolNum(ws, lib, "Radial Depth Of Cut", "Recommended width of cut.", () => t.RadialDepthOfCut, v => t.RadialDepthOfCut = v, adv: true),
        ToolNum(ws, lib, "Flute Length", "Length of the cutting flutes.", () => t.FluteLength, v => t.FluteLength = v, adv: true),
        ToolNum(ws, lib, "Helix Angle", "Helix angle in degrees.", () => t.HelixAngle, v => t.HelixAngle = v, adv: true),
        ToolNum(ws, lib, "Length", "Overall tool length.", () => t.Length, v => t.Length = v, adv: true),
        ToolNum(ws, lib, "Max Ramp Angle", "Largest plunge angle in degrees.", () => t.MaxRampAngle, v => t.MaxRampAngle = v, adv: true),
        ToolNum(ws, lib, "Shank Diameter", "Shank diameter.", () => t.ShankDiameter, v => t.ShankDiameter = v, adv: true),
        ToolText(ws, lib, "Tool Change", "Text emitted at a tool change, replacing the post processor default.", () => t.ToolChange, v => t.ToolChange = v),
        ToolText(ws, lib, "Coating", "Coating of the tool.", () => t.Coating, v => t.Coating = v),
        ToolText(ws, lib, "Material", "Tool material.", () => t.Material, v => t.Material = v),
        ToolText(ws, lib, "Part Code", "Supplier part code.", () => t.PartCode, v => t.PartCode = v),
        ToolText(ws, lib, "Comment", "Short comment.", () => t.Comment, v => t.Comment = v),
        ToolText(ws, lib, "Notes", "Free notes.", () => t.Notes, v => t.Notes = v),
    };
}
