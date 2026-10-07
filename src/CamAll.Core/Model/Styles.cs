// WHAT: CAM styles, style libraries and the style resolution chain (cam-styles-libraries.md):
// a style is a named PropertySet with an optional parent; a library holds styles including the
// always-present default style with the empty name.
// HOW: A Default property of a MOP is looked up in the MOP's style, the Part's style and the
// Machining style, in this order, each followed along its explicit parent chain, and finally in the
// default style. The first slot that is not Default decides (Value, or Auto = compute). Styles named
// in several libraries come from the first library of the search order. Cycles in parent links stop the walk.
namespace CamAll.Core.Model;

public sealed class Style
{
    public Style(string name) => Name = name;

    public string Name { get; set; }

    /// <summary>Name of the style this one is based on; empty means no explicit parent (the default style still applies last).</summary>
    public string ParentName { get; set; } = "";

    public PropertySet Properties { get; set; } = new();
}

public sealed class StyleLibrary
{
    public StyleLibrary(string name)
    {
        Name = name;
        Styles.Add(new Style(""));
    }

    public string Name { get; set; }
    public List<Style> Styles { get; } = new();

    /// <summary>The default style: empty name, never renamed or removed.</summary>
    public Style DefaultStyle => Styles.First(s => s.Name == "");

    public Style? Find(string name) => Styles.FirstOrDefault(s => s.Name == name);

    public Style Add(string name)
    {
        if (Find(name) is not null) throw new ArgumentException($"Style '{name}' exists in library '{Name}'.");
        var style = new Style(name);
        Styles.Add(style);
        return style;
    }

    /// <summary>New CAM style variant: a style that inherits from `parent`.</summary>
    public Style AddVariant(Style parent, string name)
    {
        var style = Add(name);
        style.ParentName = parent.Name;
        return style;
    }

    public void Rename(Style style, string newName)
    {
        if (style.Name == "") throw new InvalidOperationException("The default style cannot be renamed.");
        if (Find(newName) is not null) throw new ArgumentException($"Style '{newName}' exists in library '{Name}'.");
        foreach (var s in Styles.Where(s => s.ParentName == style.Name)) s.ParentName = newName;
        style.Name = newName;
    }

    public void Remove(Style style)
    {
        if (style.Name == "") throw new InvalidOperationException("The default style cannot be removed.");
        Styles.Remove(style);
    }
}

/// <summary>Where a Default property gets its value: State Value or Auto from the named style at the named level.</summary>
public readonly record struct Resolution(PropState State, object? Value, string? StyleName, string? Level);

public sealed class StyleResolver
{
    private readonly IReadOnlyList<StyleLibrary> _libraries;

    /// <param name="libraries">Libraries in search order (see <see cref="LibrarySearch"/>).</param>
    public StyleResolver(IReadOnlyList<StyleLibrary> libraries) => _libraries = libraries;

    public Style? Find(string name) => _libraries.Select(l => l.Find(name)).FirstOrDefault(s => s is not null);

    /// <summary>True when `name` is blank or exists; false flags a missing style (cached values stay in force).</summary>
    public bool HasStyle(string name) => name == "" || Find(name) is not null;

    public Resolution Resolve(string property, string mopStyle, string partStyle, string machiningStyle)
    {
        foreach (var (level, name) in new[] { ("MOP", mopStyle), ("Part", partStyle), ("Machining", machiningStyle) })
        {
            if (name == "") continue;
            var visited = new HashSet<string>();
            for (var style = Find(name); style is not null && visited.Add(style.Name); style = style.ParentName == "" ? null : Find(style.ParentName))
            {
                var slot = style.Properties.Get(property);
                if (slot.State != PropState.Default) return new Resolution(slot.State, slot.Value, style.Name, level);
            }
        }
        var fallback = _libraries.Count > 0 ? _libraries[0].DefaultStyle.Properties.Get(property) : null;
        return fallback is { State: not PropState.Default }
            ? new Resolution(fallback.State, fallback.Value, "", "Default")
            : new Resolution(PropState.Default, null, null, null);
    }
}

public static class LibrarySearch
{
    /// <summary>
    /// Style libraries to search, in order. An empty `styleLibrary` property gives
    /// `{Material}-{Units}` (when a material is set) then `Standard-{Units}`; otherwise the named
    /// library alone, with `{$Material}` and `{$Units}` expanded.
    /// </summary>
    public static List<string> Names(string styleLibrary, string material, Units units)
    {
        var u = units == Units.Mm ? "mm" : "in";
        if (styleLibrary != "")
            return new List<string> { styleLibrary.Replace("{$Material}", material).Replace("{$Units}", u) };
        var names = new List<string>();
        if (material != "") names.Add($"{material}-{u}");
        names.Add($"Standard-{u}");
        return names;
    }
}
