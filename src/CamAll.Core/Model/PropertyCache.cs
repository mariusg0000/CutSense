// WHAT: Property cache update with conflict handling (document-model.md, "Property cache"): the
// freshly resolved or computed value of a Default or Auto property is stored in the document, and a
// change against the stored value is a conflict the user decides.
// HOW: A property in state Value is never touched. The first value of a property is stored without
// asking. A preset in the drawing's Cache Conflict Action answers without calling `ask`. The caller
// (UI) implements "same action for all conflicts" by remembering the answer.
namespace CamAll.Core.Model;

public enum ConflictChoice { UseNew, UseExisting, Cancel }

public sealed record CacheConflict(string Property, string? StyleName, object? Cached, object? Fresh);

public static class PropertyCache
{
    /// <returns>False when the user cancelled: the property stays Default with its old cache.</returns>
    public static bool Update(PropertySet props, string name, object? fresh, string? styleName,
        CacheConflictAction preset, Func<CacheConflict, ConflictChoice> ask)
    {
        var slot = props.Get(name);
        if (slot.State == PropState.Value) return true;
        fresh = PropertySet.Normalize(fresh);
        if (slot.Cached is null || PropertySet.SameValue(slot.Cached, fresh))
        {
            props.SetCached(name, fresh);
            return true;
        }
        var choice = preset switch
        {
            CacheConflictAction.UseNew => ConflictChoice.UseNew,
            CacheConflictAction.UseExisting => ConflictChoice.UseExisting,
            CacheConflictAction.Cancel => ConflictChoice.Cancel,
            _ => ask(new CacheConflict(name, styleName, slot.Cached, fresh)),
        };
        switch (choice)
        {
            case ConflictChoice.UseNew:
                props.SetCached(name, fresh);
                return true;
            case ConflictChoice.UseExisting:
                props.SetValue(name, slot.Cached);
                return true;
            default:
                return false;
        }
    }
}
