// WHAT: Group, ungroup and group expansion of entities (document-model.md, Groups). Each command is one undo step.
// HOW: Membership is `Entity.GroupId`; commands snapshot the old ids and restore them on undo. A group left
// without members stays in `Drawing.Groups` but is ignored and dropped when saved.
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public static class GroupCommands
{
    /// <summary>Puts at least two entities into a new group "Group N"; returns null when fewer are given.</summary>
    public static EntityGroup? Group(Workspace ws, IEnumerable<Entity> entities)
    {
        var members = entities.Distinct().ToList();
        if (members.Count < 2) return null;
        var d = ws.Drawing;
        var id = d.LastGroupId + 1;
        var group = new EntityGroup(id, $"Group {id}");
        var old = members.Select(e => e.GroupId).ToList();
        ws.Do("Group", () =>
        {
            d.LastGroupId = Math.Max(d.LastGroupId, id);
            d.Groups.Add(group);
            foreach (var e in members) e.GroupId = id;
        }, () =>
        {
            d.Groups.Remove(group);
            for (var i = 0; i < members.Count; i++) members[i].GroupId = old[i];
        });
        return group;
    }

    /// <summary>Dissolves every group that has a member among `entities`.</summary>
    public static void Ungroup(Workspace ws, IEnumerable<Entity> entities)
    {
        var ids = entities.Select(e => e.GroupId).Where(g => g != 0).ToHashSet();
        if (ids.Count == 0) return;
        var members = ws.Drawing.AllEntities.Where(e => ids.Contains(e.GroupId)).ToList();
        var old = members.Select(e => e.GroupId).ToList();
        ws.Do("Ungroup", () =>
        {
            foreach (var e in members) e.GroupId = 0;
        }, () =>
        {
            for (var i = 0; i < members.Count; i++) members[i].GroupId = old[i];
        });
    }

    /// <summary>The entities plus all other members of their groups, without duplicates (given ones first).</summary>
    public static List<Entity> Expand(Drawing drawing, IEnumerable<Entity> entities)
    {
        var list = entities.Distinct().ToList();
        var ids = list.Select(e => e.GroupId).Where(g => g != 0).ToHashSet();
        if (ids.Count == 0) return list;
        var known = list.ToHashSet();
        list.AddRange(drawing.AllEntities.Where(e => ids.Contains(e.GroupId) && known.Add(e)));
        return list;
    }
}
