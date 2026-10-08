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
    public void ToggleEnabled_FlipsLayerPartAndMop_AndUndoes()
    {
        var (ws, mop) = WithMop();
        var layer = ws.Drawing.Layers[0];
        var part = ws.Drawing.Machining.Parts[0];
        ws.ToggleEnabled(new object[] { layer, part, mop });
        Assert.False(layer.Visible);
        Assert.False(part.Enabled);
        Assert.False(mop.Enabled);
        ws.UndoLast();
        Assert.True(layer.Visible && part.Enabled && mop.Enabled);
    }
}
