// WHAT: The drawing document: general and display settings, units, layers and the entities on
// them, with entity ID assignment (document-model.md). Machining, Parts and MOPs join in a later task.
// HOW: Entity IDs are positive and never reused while the drawing exists (a counter only grows);
// an entity that already has an ID (undo, load) keeps it if it is free. A drawing always has at
// least one layer and exactly one active layer.
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

public enum Units { Mm, Inch }
public enum ToolpathVisibility { All, SelectedOnly }
public enum CacheConflictAction { Unspecified, UseNew, UseExisting, Cancel }

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

public sealed class Layer
{
    public Layer(string name) => Name = name;

    /// <summary>Stable ID, assigned by <see cref="Drawing.Register(Layer)"/>; kept by rename and undo, never reused.</summary>
    public int Id { get; set; }
    public string Name { get; set; }
    public Rgb Color { get; set; } = new(255, 255, 255);
    public double Alpha { get; set; } = 1;
    public double PenWidth { get; set; }
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public string Tag { get; set; } = "";

    /// <summary>Script text prepended to the scripts of the entities of this layer.</summary>
    public string Script { get; set; } = "";
    public List<Entity> Entities { get; } = new();
    public JsonObject Extra { get; set; } = new();
    public int EntityCount => Entities.Count;
}

public sealed class Drawing
{
    private int _lastId;

    public Drawing(string name = "")
    {
        Name = name;
        ActiveLayer = AddLayer("Default");
    }

    public string Name { get; set; }
    public string Tag { get; set; } = "";

    /// <summary>Script text prepended to every script entity of the drawing (helper functions).</summary>
    public string Script { get; set; } = "";
    public Units Units { get; set; } = Units.Mm;

    public bool ShowToolpaths { get; set; } = true;
    public bool ShowRapids { get; set; } = true;
    public bool ShowDirectionVectors { get; set; }
    public bool ShowToolpathNormals { get; set; }
    public bool ShowCutWidths { get; set; }
    public bool ShowNests { get; set; } = true;
    public bool ShowStock { get; set; } = true;
    public ToolpathVisibility ToolpathVisibility { get; set; } = ToolpathVisibility.All;
    public CacheConflictAction CacheConflictAction { get; set; } = CacheConflictAction.Unspecified;

    /// <summary>Properties of the file this version does not know; written back unchanged.</summary>
    public JsonObject Extra { get; set; } = new();

    /// <summary>Highest entity ID ever assigned; saved so IDs are not reused after a reload.</summary>
    public int LastEntityId
    {
        get => _lastId;
        set => _lastId = Math.Max(_lastId, value);
    }

    public Machining Machining { get; set; } = new();

    public List<Layer> Layers { get; } = new();
    public Layer ActiveLayer { get; private set; }

    public IEnumerable<Entity> AllEntities => Layers.SelectMany(l => l.Entities);

    /// <summary>Groups in creation order; ones without members are ignored (see <see cref="EntityGroup"/>).</summary>
    public List<EntityGroup> Groups { get; } = new();

    /// <summary>Highest group ID ever assigned; saved so IDs are not reused after a reload.</summary>
    public int LastGroupId { get; set; }

    /// <summary>Highest layer ID ever assigned; saved so IDs are not reused after a reload.</summary>
    public int LastLayerId { get; set; }

    /// <summary>Gives the layer an ID if it has none (an existing one is kept and the counter follows it).</summary>
    public void Register(Layer layer)
    {
        if (layer.Id == 0) layer.Id = ++LastLayerId;
        else LastLayerId = Math.Max(LastLayerId, layer.Id);
    }

    public EntityGroup? FindGroup(int id) => id == 0 ? null : Groups.FirstOrDefault(g => g.Id == id);

    public EntityGroup? GroupOf(Entity entity) => FindGroup(entity.GroupId);

    /// <summary>Members in drawing order.</summary>
    public IEnumerable<Entity> GroupMembers(EntityGroup group) => AllEntities.Where(e => e.GroupId == group.Id);

    public Entity? FindEntity(int id) => AllEntities.FirstOrDefault(e => e.Id == id);

    /// <summary>Adds a layer and makes it active.</summary>
    public Layer AddLayer(string name)
    {
        var layer = new Layer(name);
        Register(layer);
        Layers.Add(layer);
        ActiveLayer = layer;
        return layer;
    }

    /// <summary>Re-inserts a removed layer at its old position (undo).</summary>
    public void InsertLayer(int index, Layer layer) => Layers.Insert(index, layer);

    public void SetActiveLayer(Layer layer)
    {
        if (!Layers.Contains(layer)) throw new ArgumentException("Layer is not in this drawing.");
        ActiveLayer = layer;
    }

    public void RemoveLayer(Layer layer)
    {
        if (!Layers.Contains(layer)) throw new ArgumentException("Layer is not in this drawing.");
        if (Layers.Count == 1) throw new InvalidOperationException("The last layer cannot be removed.");
        Layers.Remove(layer);
        if (ActiveLayer == layer) ActiveLayer = Layers[0];
    }

    /// <summary>Adds an entity to a layer (default: the active one) and assigns its ID if it has none.</summary>
    public T AddEntity<T>(T entity, Layer? layer = null) where T : Entity
    {
        layer ??= ActiveLayer;
        if (!Layers.Contains(layer)) throw new ArgumentException("Layer is not in this drawing.");
        if (entity.Id == 0)
        {
            entity.Id = ++_lastId;
        }
        else
        {
            if (FindEntity(entity.Id) is not null) throw new InvalidOperationException($"Entity ID {entity.Id} is in use.");
            _lastId = Math.Max(_lastId, entity.Id);
        }
        layer.Entities.Add(entity);
        return entity;
    }

    /// <summary>Removes an entity; its ID stays on the entity so an undo can re-add it.</summary>
    public bool RemoveEntity(Entity entity) => Layers.Any(l => l.Entities.Remove(entity));

    public void MoveEntity(Entity entity, Layer target)
    {
        if (!Layers.Contains(target)) throw new ArgumentException("Layer is not in this drawing.");
        if (!RemoveEntity(entity)) throw new ArgumentException("Entity is not in this drawing.");
        target.Entities.Add(entity);
    }

    /// <summary>Visible entities of the visible layers.</summary>
    public IEnumerable<Entity> VisibleEntities => Layers.Where(l => l.Visible).SelectMany(l => l.Entities).Where(e => e.Visible);

    /// <summary>Extents of the visible entities (Zoom To Fit, extremas).</summary>
    public Box3 VisibleExtents(double tolerance = 0.01) =>
        VisibleEntities
            .Aggregate(Box3.Empty, (box, e) => box.Union(e.Extents(tolerance)));
}
