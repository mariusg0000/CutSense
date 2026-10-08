// WHAT: Tests of entity groups (document-model.md, Groups): grouping, undo, expansion, persistence.
// HOW: Membership is Entity.GroupId; commands are undoable; memberless groups are not saved.
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class GroupTests
{
    private static (Workspace Ws, RectangleEntity A, RectangleEntity B, CircleEntity C) Sample()
    {
        var ws = new Workspace();
        var a = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 10, Height = 10 };
        var b = new RectangleEntity { LowerLeft = new Point3(20, 0, 0), Width = 10, Height = 10 };
        var c = new CircleEntity { Center = new Point3(50, 5, 0), Diameter = 6 };
        ws.AddEntity(a);
        ws.AddEntity(b);
        ws.AddEntity(c);
        return (ws, a, b, c);
    }

    [Fact]
    public void Group_UndoRedo()
    {
        var (ws, a, b, c) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        Assert.Equal(g.Id, a.GroupId);
        Assert.Equal(g.Id, b.GroupId);
        Assert.Equal(0, c.GroupId);
        Assert.Equal(new Entity[] { a, b }, ws.Drawing.GroupMembers(g).ToArray());
        ws.UndoLast();
        Assert.Equal(0, a.GroupId);
        Assert.Null(ws.Drawing.FindGroup(g.Id));
        ws.RedoLast();
        Assert.Same(g, ws.Drawing.GroupOf(b));
    }

    [Fact]
    public void Group_NeedsTwoEntities()
    {
        var (ws, a, _, _) = Sample();
        Assert.Null(GroupCommands.Group(ws, new Entity[] { a }));
        Assert.Equal(0, a.GroupId);
    }

    [Fact]
    public void Ungroup_DissolvesWholeGroupAndUndoes()
    {
        var (ws, a, b, _) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        GroupCommands.Ungroup(ws, new Entity[] { a });
        Assert.Equal(0, a.GroupId);
        Assert.Equal(0, b.GroupId);
        ws.UndoLast();
        Assert.Equal(g.Id, a.GroupId);
        Assert.Equal(g.Id, b.GroupId);
    }

    [Fact]
    public void RegroupingMovesEntityOutOfOldGroup()
    {
        var (ws, a, b, c) = Sample();
        var g1 = GroupCommands.Group(ws, new Entity[] { a, b })!;
        var g2 = GroupCommands.Group(ws, new Entity[] { b, c })!;
        Assert.NotEqual(g1.Id, g2.Id);
        Assert.Equal(new Entity[] { a }, ws.Drawing.GroupMembers(g1).ToArray());
        ws.UndoLast();
        Assert.Equal(g1.Id, b.GroupId);
    }

    [Fact]
    public void Expand_AddsMembersAcrossLayers_NoDuplicates()
    {
        var (ws, a, b, c) = Sample();
        ws.Drawing.AddLayer("Other");
        var far = new LineEntity();
        far.Points.Add(new Point3(0, 0, 0));
        far.Points.Add(new Point3(1, 1, 0));
        ws.AddEntity(far);
        GroupCommands.Group(ws, new Entity[] { a, far });
        var expanded = GroupCommands.Expand(ws.Drawing, new Entity[] { a, c });
        Assert.Equal(new Entity[] { a, c, far }, expanded);
        ws.SelectExpanded(new Entity[] { far });
        Assert.Equal(2, ws.Selection.Count);
        Assert.DoesNotContain(b, ws.Selection);
    }

    [Fact]
    public void SaveLoad_KeepsGroups_AndDropsMemberless()
    {
        var (ws, a, b, c) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        var empty = GroupCommands.Group(ws, new Entity[] { c, a })!; // takes a from g
        ws.Drawing.Groups.First(x => x.Id == g.Id).Name = "Pair";
        ws.DeleteEntities(new Entity[] { a, c }); // empty has no members now
        var back = DrawingFile.FromJson(DrawingFile.ToJson(ws.Drawing));
        var only = Assert.Single(back.Groups);
        Assert.Equal("Pair", only.Name);
        Assert.Equal(g.Id, only.Id);
        Assert.Equal(only.Id, back.FindEntity(b.Id)!.GroupId);
        Assert.Equal(empty.Id, back.LastGroupId);
    }

    [Fact]
    public void Clones_AreUngrouped_ReplacementsKeepGroup()
    {
        var (ws, a, b, _) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        Assert.Equal(0, EntityTransform.Copy(a).GroupId);
        EditCommands.Move(ws, new Entity[] { a }, 5, 0);
        var moved = ws.Drawing.FindEntity(a.Id)!;
        Assert.NotSame(a, moved);
        Assert.Equal(g.Id, moved.GroupId);
    }

    [Fact]
    public void UnknownGroupIdInFile_ReadsUngrouped()
    {
        var (ws, a, b, _) = Sample();
        GroupCommands.Group(ws, new Entity[] { a, b });
        var json = DrawingFile.ToJson(ws.Drawing).Replace("\"groups\": [", "\"groups\": [], \"x\": [");
        var back = DrawingFile.FromJson(json);
        Assert.Equal(0, back.FindEntity(a.Id)!.GroupId);
    }

    [Fact]
    public void ToggleEnabled_GroupNode_HidesMembers_UndoRestores()
    {
        var (ws, a, b, c) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        ws.ToggleEnabled(new object[] { g });
        Assert.False(a.Visible);
        Assert.False(b.Visible);
        Assert.True(c.Visible);
        ws.UndoLast();
        Assert.True(a.Visible && b.Visible);
    }

    [Fact]
    public void ToggleSelection_AddsAndRemovesWholeGroup()
    {
        var (ws, a, b, c) = Sample();
        GroupCommands.Group(ws, new Entity[] { a, b });
        ws.ToggleSelection(a);
        Assert.Equal(2, ws.Selection.Count);
        ws.ToggleSelection(c);
        Assert.Equal(3, ws.Selection.Count);
        ws.ToggleSelection(b);
        Assert.Equal(new Entity[] { c }, ws.Selection.ToArray());
    }

    [Fact]
    public void Rename_Group_And_Rows()
    {
        var (ws, a, b, _) = Sample();
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        TreeCommands.Rename(ws, g, "Frame");
        Assert.Equal("Frame", TreeCommands.NameOf(g));
        var rows = PropertyRows.For(ws, g);
        Assert.Equal("2", rows.First(r => r.Name == "Number of Entities").Get());
        Assert.Equal("Yes", rows.First(r => r.Name == "Visible").Get());
    }
}
