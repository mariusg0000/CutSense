// WHAT: Presets and preset libraries (cam-parameters-presets.md): a preset is a named set of MOP values
// chosen on the MOP; a library is a named list of presets stored as one file.
// HOW: Only slots in state Value count. A preset name is looked up across all libraries, first library
// first; a MOP that names a missing preset keeps its cached values.
namespace CutSense.Core.Model;

public sealed class Preset
{
    public Preset(string name) => Name = name;

    public string Name { get; set; }

    public PropertySet Properties { get; set; } = new();
}

public sealed class PresetLibrary
{
    public PresetLibrary(string name) => Name = name;

    public string Name { get; set; }
    public List<Preset> Presets { get; } = new();

    public Preset? Find(string name) => Presets.FirstOrDefault(p => p.Name == name);

    public Preset Add(string name)
    {
        if (name == "") throw new ArgumentException("A preset needs a name.");
        if (Find(name) is not null) throw new ArgumentException($"Preset '{name}' exists in library '{Name}'.");
        var preset = new Preset(name);
        Presets.Add(preset);
        return preset;
    }

    public void Rename(Preset preset, string newName)
    {
        if (newName == "") throw new ArgumentException("A preset needs a name.");
        if (Find(newName) is not null) throw new ArgumentException($"Preset '{newName}' exists in library '{Name}'.");
        preset.Name = newName;
    }

    public void Remove(Preset preset) => Presets.Remove(preset);
}

public sealed class PresetResolver
{
    private readonly IReadOnlyList<PresetLibrary> _libraries;

    public PresetResolver(IReadOnlyList<PresetLibrary> libraries) => _libraries = libraries;

    public Preset? Find(string name) => name == "" ? null : _libraries.Select(l => l.Find(name)).FirstOrDefault(p => p is not null);

    /// <summary>True when `name` is blank or exists; false flags a missing preset.</summary>
    public bool Has(string name) => name == "" || Find(name) is not null;

    /// <summary>The value the named preset sets for `property`, or null.</summary>
    public object? Value(string name, string property) =>
        Find(name)?.Properties.Get(property) is { State: PropState.Value, Value: { } v } ? v : null;
}
