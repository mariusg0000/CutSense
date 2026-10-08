// WHAT: A bag of named property slots with the Inherit / Value state and the cached resolved value
// (cam-parameters-presets.md, "Two value states"; document-model.md, "Property cache"). MOPs and
// presets hold their properties in one, so a preset can set any MOP property.
// HOW: A missing slot is Inherit with no cache. Values are normalised to double, bool or string
// (numbers to double, enums to their name) so equality and JSON round trips are exact. State Value
// uses Value; Inherit uses Cached, the last resolved value.
namespace CutSense.Core.Model;

public enum PropState { Inherit, Value }

public sealed record PropSlot(PropState State, object? Value, object? Cached);

public sealed class PropertySet
{
    private readonly SortedDictionary<string, PropSlot> _slots = new(StringComparer.Ordinal);

    public IEnumerable<KeyValuePair<string, PropSlot>> Slots => _slots;

    public PropSlot Get(string name) => _slots.TryGetValue(name, out var s) ? s : new PropSlot(PropState.Inherit, null, null);

    public void SetValue(string name, object value) =>
        _slots[name] = new PropSlot(PropState.Value, Normalize(value), null);

    public void SetInherit(string name) => _slots[name] = Get(name) with { State = PropState.Inherit, Value = null };

    public void SetCached(string name, object? cached) => _slots[name] = Get(name) with { Cached = Normalize(cached) };

    /// <summary>The value in force: the explicit value for State Value, otherwise the cached one.</summary>
    public object? Effective(string name)
    {
        var s = Get(name);
        return s.State == PropState.Value ? s.Value : s.Cached;
    }

    public double? GetDouble(string name) => Effective(name) as double?;
    public bool? GetBool(string name) => Effective(name) as bool?;
    public string? GetString(string name) => Effective(name) as string;

    public T? GetEnum<T>(string name) where T : struct, Enum =>
        Effective(name) is string s && Enum.TryParse<T>(s, out var v) ? v : null;

    public PropertySet Clone()
    {
        var copy = new PropertySet();
        foreach (var (name, slot) in _slots) copy._slots[name] = slot;
        return copy;
    }

    /// <summary>Adds a slot read from a file without touching its content.</summary>
    internal void Put(string name, PropSlot slot) => _slots[name] = slot with { Value = Normalize(slot.Value), Cached = Normalize(slot.Cached) };

    public static object? Normalize(object? v) => v switch
    {
        null => null,
        double or bool or string => v,
        Enum e => e.ToString(),
        int or long or short or byte or float or decimal => Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture),
        _ => throw new ArgumentException($"Unsupported property value type {v.GetType().Name}."),
    };

    /// <summary>Equality for cache comparison; numbers match within a relative 1e-9.</summary>
    public static bool SameValue(object? a, object? b) =>
        a is double x && b is double y ? Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y))) : Equals(a, b);
}
