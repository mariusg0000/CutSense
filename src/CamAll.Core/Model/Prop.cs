// WHAT: The three-state property value of the specs (Default / Auto / Value) with the cached
// resolved value that every Default or Auto property stores in the document (document-model.md).
// HOW: This type only holds the state. Resolution through the style chain and cache conflict
// handling live with the style library (cam-styles-libraries.md).
namespace CamAll.Core.Model;

public enum PropState { Default, Auto, Value }

public readonly record struct Prop<T>(PropState State, T? Explicit, T? Cached)
{
    public static Prop<T> OfDefault(T? cached = default) => new(PropState.Default, default, cached);
    public static Prop<T> OfAuto(T? cached = default) => new(PropState.Auto, default, cached);
    public static Prop<T> OfValue(T value) => new(PropState.Value, value, default);

    /// <summary>The value in force: the explicit value for State Value, otherwise the cached one.</summary>
    public T? Effective => State == PropState.Value ? Explicit : Cached;
}
