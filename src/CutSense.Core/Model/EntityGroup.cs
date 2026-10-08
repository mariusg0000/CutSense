// WHAT: A named set of entities that is selected, hidden and machined as one unit (document-model.md, Groups).
// HOW: Membership lives on the entity (`Entity.GroupId`, 0 = none), so an entity is in at most one group and
// undo/redo of edits needs no group bookkeeping. A group without members is ignored and not saved.
namespace CutSense.Core.Model;

public sealed class EntityGroup
{
    public EntityGroup(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }
    public string Name { get; set; }
}
