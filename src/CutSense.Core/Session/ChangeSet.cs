// WHAT: A batch of entity changes (replace, remove, add, new selection) that the Workspace applies as
// one undoable step; the building block of all edit commands (cad-editing.md).
// HOW: A replacement keeps the old entity's ID, layer and position, so MOPs that reference the ID
// follow it. Added entities go to the given layer (default: active) and get new IDs.
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public sealed class ChangeSet
{
    public List<(Entity Old, Entity New)> Replaced { get; } = new();
    public List<Entity> Removed { get; } = new();
    public List<Entity> Added { get; } = new();

    /// <summary>Layer for added entities; null means the active layer.</summary>
    public Layer? Layer { get; set; }

    /// <summary>The selection after the change; null keeps the selection (replaced entities are swapped in it).</summary>
    public List<Entity>? Select { get; set; }

    public bool IsEmpty => Replaced.Count == 0 && Removed.Count == 0 && Added.Count == 0;

    public void Replace(Entity old, Entity @new) => Replaced.Add((old, @new));
    public void Remove(Entity e) => Removed.Add(e);
    public void Add(Entity e) => Added.Add(e);
}
