// WHAT: Tests of deleting and hiding tree nodes (ui-workspace.md: Del, Space).
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class WorkspaceNodeTests
{
    private static (Workspace Ws, Mop Mop) WithMop()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var c = new CircleEntity { Center = new CutSense.Core.Geometry.Point3(0, 0, 0), Diameter = 10 };
        ws.AddEntity(c);
        return (ws, ws.AddMop(MopType.Profile, new[] { c }));
    }

    [Fact]
    public void DeleteMop_RemovesAndUndoRestoresAtSamePosition()
    {
        var (ws, mop) = WithMop();
        var part = ws.Drawing.Machining.Parts[0];
        ws.DeleteNodes(new object[] { mop });
        Assert.Empty(part.Mops);
        ws.UndoLast();
        Assert.Same(mop, part.Mops.Single());
    }

    [Fact]
    public void DeleteLayer_NeverRemovesTheLast()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        ws.DeleteNodes(new object[] { ws.Drawing.Layers[0] });
        Assert.Single(ws.Drawing.Layers);
        var second = ws.Drawing.AddLayer("Other");
        ws.DeleteNodes(new object[] { second });
        Assert.Single(ws.Drawing.Layers);
        ws.UndoLast();
        Assert.Equal(2, ws.Drawing.Layers.Count);
    }

    [Fact]
    public void ToggleVisible_FlipsLayerOnly_ToggleEnabled_FlipsPartAndMopOnly()
    {
        var (ws, mop) = WithMop();
        var layer = ws.Drawing.Layers[0];
        var part = ws.Drawing.Machining.Parts[0];
        ws.ToggleVisible(new object[] { layer, part, mop });
        Assert.False(layer.Visible);
        Assert.True(part.Enabled && mop.Enabled);
        ws.UndoLast();
        Assert.True(layer.Visible);
        ws.ToggleEnabled(new object[] { layer, part, mop });
        Assert.True(layer.Visible);
        Assert.False(part.Enabled);
        Assert.False(mop.Enabled);
        ws.UndoLast();
        Assert.True(part.Enabled);
    }

    [Fact]
    public void ContentRevision_FollowsContentChanges_NotDisplayOrGeneration()
    {
        var (ws, mop) = WithMop();
        var content = ws.ContentRevision;
        var rev = ws.Revision;
        ws.TouchView();
        ws.SetView("Show Rapids", () => ws.Drawing.ShowRapids, v => ws.Drawing.ShowRapids = v, !ws.Drawing.ShowRapids);
        ws.GenerateToolpaths(mop);
        Assert.Equal(content, ws.ContentRevision);
        Assert.True(ws.Revision > rev);
        Assert.True(ws.Dirty);
        ws.Touch();
        Assert.Equal(content + 1, ws.ContentRevision);
    }
}
