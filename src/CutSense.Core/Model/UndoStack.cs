// WHAT: Undo and redo of document changes (document-model.md, "Undo and redo"): a bounded history
// of named commands, each a pair of do and undo actions, plus the commands of the P1 document model.
// HOW: Execute runs the command and clears the redo history; the oldest command is dropped when the
// depth is exceeded. Undo actions restore the very same objects (entities keep their IDs), so
// references held by MOPs stay valid. Callers mutate the document only through these commands.
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

public sealed class UndoStack
{
    private sealed record Command(string Name, string? Scope, Action Do, Action Undo);

    private readonly List<Command> _done = new();
    private readonly Stack<Command> _undone = new();
    private List<Command>? _group;

    public UndoStack(int depth = 100) => Depth = depth;

    public int Depth { get; set; }
    public bool CanUndo => _done.Count > 0;
    public bool CanRedo => _undone.Count > 0;
    public string? NextUndoName => CanUndo ? _done[^1].Name : null;

    /// <summary>Set by the UI on workspace change; each command records the value current when it executes.</summary>
    public string? Scope { get; set; }
    public string? NextUndoScope => CanUndo ? _done[^1].Scope : null;
    public string? NextRedoScope => CanRedo ? _undone.Peek().Scope : null;

    public void Execute(string name, Action @do, Action undo)
    {
        @do();
        var c = new Command(name, Scope, @do, undo);
        _group?.Add(c);
        _done.Add(c);
        _undone.Clear();
        if (_done.Count > Depth) _done.RemoveRange(0, _done.Count - Depth);
    }

    /// <summary>
    /// Runs `body` and merges the commands it executed into one undo step. If `body` throws, those
    /// commands are undone and the exception is rethrown, so a failed call leaves no partial effect.
    /// </summary>
    public void Group(string name, Action body)
    {
        var commands = _group = new List<Command>();
        try { body(); }
        catch
        {
            _group = null;
            for (var i = commands.Count - 1; i >= 0; i--) commands[i].Undo();
            _done.RemoveAll(commands.Contains);
            throw;
        }
        _group = null;
        if (commands.Count == 0) return;
        _done.RemoveAll(commands.Contains);
        _done.Add(new Command(name, commands[0].Scope,
            () => commands.ForEach(c => c.Do()),
            () => { for (var i = commands.Count - 1; i >= 0; i--) commands[i].Undo(); }));
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var c = _done[^1];
        _done.RemoveAt(_done.Count - 1);
        c.Undo();
        _undone.Push(c);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var c = _undone.Pop();
        c.Do();
        _done.Add(c);
    }

    public void Clear()
    {
        _done.Clear();
        _undone.Clear();
    }

    // ------------------------------------------------------------ commands

    public void AddEntity(Drawing d, Entity entity, Layer? layer = null)
    {
        layer ??= d.ActiveLayer;
        Execute($"Add {entity.TypeName}", () => d.AddEntity(entity, layer), () => layer.Entities.Remove(entity));
    }

    public void DeleteEntity(Drawing d, Entity entity)
    {
        var layer = d.Layers.First(l => l.Entities.Contains(entity));
        var index = layer.Entities.IndexOf(entity);
        Execute($"Delete {entity.TypeName}", () => layer.Entities.Remove(entity), () => layer.Entities.Insert(index, entity));
    }

    public void DeleteLayer(Drawing d, Layer layer)
    {
        var index = d.Layers.IndexOf(layer);
        var active = d.ActiveLayer;
        Execute("Delete layer", () => d.RemoveLayer(layer), () =>
        {
            d.InsertLayer(index, layer);
            d.SetActiveLayer(active);
        });
    }

    public void ClearLayer(Layer layer)
    {
        var entities = layer.Entities.ToList();
        Execute("Clear layer", () => layer.Entities.Clear(), () => layer.Entities.AddRange(entities));
    }

    public void SetTransform(Entity entity, Matrix4 transform)
    {
        var old = entity.Transform;
        Execute("Transform", () => entity.Transform = transform, () => entity.Transform = old);
    }

    /// <summary>Generic property change, e.g. <c>Set("Diameter", () => c.Diameter, v => c.Diameter = v, 12)</c>.</summary>
    public void Set<T>(string name, Func<T> get, Action<T> set, T value)
    {
        var old = get();
        Execute($"Set {name}", () => set(value), () => set(old));
    }
}
