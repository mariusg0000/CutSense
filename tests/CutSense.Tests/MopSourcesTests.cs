// WHAT: Tests of the MOP geometry pick mode (ui-stages.md, Properties panel): SetMopSources and PickSourcesTool.
// HOW: Plain Workspace; PickSourcesTool is driven by Click/Finish like the view does.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class MopSourcesTests
{
    private static RectangleEntity Rect(double x) => new() { LowerLeft = new Point3(x, 0, 0), Width = 10, Height = 10 };

    [Fact]
    public void SetMopSources_ReplacesIdsAndUndoRestoresThem()
    {
        var ws = new Workspace();
        var (a, b) = (Rect(0), Rect(20));
        ws.AddEntity(a);
        ws.AddEntity(b);
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a });
        var revision = ws.ContentRevision;
        ws.SetMopSources(mop, new Entity[] { b });
        Assert.Equal(new[] { b.Id }, mop.PrimitiveIds);
        Assert.True(ws.ContentRevision > revision);
        ws.Undo.Undo();
        Assert.Equal(new[] { a.Id }, mop.PrimitiveIds);
    }

    [Fact]
    public void SetMopSources_WholeGroupBecomesGroupSource_UndoRestoresGroups()
    {
        var ws = new Workspace();
        var (a, b) = (Rect(0), Rect(20));
        ws.AddEntity(a);
        ws.AddEntity(b);
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a });
        ws.SetMopSources(mop, new Entity[] { a, b });
        Assert.Equal(new[] { g.Id }, mop.GroupIds);
        Assert.Empty(mop.PrimitiveIds);
        ws.Undo.Undo();
        Assert.Empty(mop.GroupIds);
        Assert.Equal(new[] { a.Id }, mop.PrimitiveIds);
    }

    [Fact]
    public void PickSourcesTool_ClickTogglesAndFinishStores()
    {
        var ws = new Workspace();
        var (a, b) = (Rect(0), Rect(20));
        ws.AddEntity(a);
        ws.AddEntity(b);
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a });
        var tool = new PickSourcesTool(ws, mop) { PickTolerance = 0.5 };
        Assert.Equal(new[] { a }, tool.Picked);
        tool.Click(new Point3(20, 5, 0));
        tool.Click(new Point3(0, 5, 0));
        Assert.Equal(new[] { b }, tool.Picked);
        tool.Finish();
        Assert.True(tool.Done);
        Assert.Equal(new[] { b.Id }, mop.PrimitiveIds);
    }

    [Fact]
    public void PickSourcesTool_CancelKeepsSources()
    {
        var ws = new Workspace();
        var a = Rect(0);
        ws.AddEntity(a);
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a });
        var tool = new PickSourcesTool(ws, mop) { PickTolerance = 0.5 };
        tool.Click(new Point3(0, 5, 0));
        tool.Cancel();
        Assert.Equal(new[] { a.Id }, mop.PrimitiveIds);
    }
}
