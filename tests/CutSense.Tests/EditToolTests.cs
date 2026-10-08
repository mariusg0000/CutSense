// WHAT: Tests of the click-driven edit commands (cad-editing.md: Move, Rotate, Trim, Mirror).
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class EditToolTests
{
    private static (Workspace Ws, LineEntity Line) WithLine(double x1, double y1, double x2, double y2)
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var l = new LineEntity();
        l.Points.Add(new Point3(x1, y1, 0));
        l.Points.Add(new Point3(x2, y2, 0));
        ws.AddEntity(l);
        return (ws, l);
    }

    [Fact]
    public void MoveTool_SourceThenDestination()
    {
        var (ws, l) = WithLine(0, 0, 10, 0);
        var tool = new MoveTool(ws, new Entity[] { l });
        tool.Click(new Point3(0, 0, 0));
        Assert.False(tool.Done);
        tool.Click(new Point3(3, 4, 0));
        Assert.True(tool.Done);
        var moved = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(3, moved.Points[0].X, 9);
        Assert.Equal(4, moved.Points[0].Y, 9);
    }

    [Fact]
    public void MoveTool_CtrlClickAddsSecondSourcePoint()
    {
        var (ws, l) = WithLine(0, 0, 10, 0);
        var tool = new MoveTool(ws, new Entity[] { l });
        tool.Ctrl = true;
        tool.Click(new Point3(0, 0, 0));
        tool.Ctrl = false;
        tool.Click(new Point3(10, 0, 0));
        tool.Click(new Point3(0, 0, 0));
        Assert.False(tool.Done);
        tool.Click(new Point3(0, 10, 0));
        var moved = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(0, moved.Points[1].X, 9);
        Assert.Equal(10, moved.Points[1].Y, 9);
    }

    [Fact]
    public void RotateTool_ClickedAngleAndTypedAngle()
    {
        var (ws, l) = WithLine(0, 0, 10, 0);
        var tool = new RotateTool(ws, new Entity[] { l });
        tool.Click(new Point3(0, 0, 0));
        tool.Finish();
        tool.Click(new Point3(0, 5, 0));
        Assert.True(tool.Done);
        var r = (LineEntity)ws.Drawing.FindEntity(l.Id)!;
        Assert.Equal(10, r.Points[1].Y, 9);

        var (ws2, l2) = WithLine(0, 0, 10, 0);
        var typed = new RotateTool(ws2, new Entity[] { l2 });
        typed.Click(new Point3(0, 0, 0));
        typed.Finish();
        Assert.True(typed.Type("180"));
        Assert.Equal(-10, ((LineEntity)ws2.Drawing.FindEntity(l2.Id)!).Points[1].X, 9);
    }

    [Fact]
    public void RotateTool_EscLeavesEntitiesUnchanged()
    {
        var (ws, l) = WithLine(0, 0, 10, 0);
        var tool = new RotateTool(ws, new Entity[] { l });
        tool.Click(new Point3(0, 0, 0));
        tool.Cancel();
        Assert.True(tool.Done);
        Assert.Same(l, ws.Drawing.FindEntity(l.Id));
    }

    [Fact]
    public void RotateTool_RotationAxisY180Mirrors()
    {
        var (ws, l) = WithLine(0, 0, 10, 0);
        var tool = new RotateTool(ws, new Entity[] { l });
        tool.Click(new Point3(0, 0, 0));
        tool.Finish();
        Assert.True(tool.Type("y"));
        Assert.True(tool.Type("180"));
        Assert.Equal(-10, ((LineEntity)ws.Drawing.FindEntity(l.Id)!).Points[1].X, 9);
    }

    [Fact]
    public void TrimTool_DeletesClickedPieceOnly()
    {
        var (ws, l) = WithLine(-10, 0, 10, 0);
        var cutter = new LineEntity();
        cutter.Points.Add(new Point3(0, -5, 0));
        cutter.Points.Add(new Point3(0, 5, 0));
        ws.AddEntity(cutter);
        var tool = new TrimTool(ws, new Entity[] { cutter }) { PickTolerance = 0.5 };
        tool.Click(new Point3(5, 0, 0));
        var pieces = ws.Drawing.AllEntities.OfType<PolylineEntity>().ToList();
        Assert.Single(pieces);
        Assert.Equal(-10, pieces[0].Extents().Min.X, 9);
        Assert.Equal(0, pieces[0].Extents().Max.X, 9);
    }

    [Fact]
    public void PickPointsTool_ConstrainsMirrorLineWithShift()
    {
        var (ws, l) = WithLine(0, 0, 1, 0);
        IReadOnlyList<Point3>? got = null;
        var tool = new PickPointsTool(ws, "Mirror", new[] { "first", "second" }, p => got = p, constrain: true);
        tool.Click(new Point3(0, 0, 0));
        tool.Shift = true;
        tool.Click(new Point3(10, 0.4, 0));
        Assert.True(tool.Done);
        Assert.Equal(0, got![1].Y, 9);
    }
}
