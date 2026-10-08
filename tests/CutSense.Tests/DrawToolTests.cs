// WHAT: Tests of the Draw command state machines (cad-entities.md Draw lines, ui-workspace.md prompts).
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class DrawToolTests
{
    private static Workspace NewWs()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        return ws;
    }

    private static Point3 P(double x, double y) => new(x, y, 0);

    [Fact]
    public void Polyline_ClicksThenEnter_CreatesOpenPolyline()
    {
        var ws = NewWs();
        var t = new PolylineTool(ws);
        t.Click(P(0, 0)); t.Click(P(10, 0)); t.Click(P(10, 5));
        Assert.False(t.Done);
        t.Finish();
        Assert.True(t.Done);
        var e = Assert.IsType<PolylineEntity>(ws.Drawing.Layers.SelectMany(l => l.Entities).Single());
        Assert.Equal(3, e.Shape.Points.Count);
        Assert.False(e.Shape.Closed);
    }

    [Fact]
    public void Polyline_CKeyOrClickOnFirstPoint_Closes()
    {
        var ws = NewWs();
        var t = new PolylineTool(ws);
        t.Click(P(0, 0)); t.Click(P(10, 0)); t.Click(P(10, 5));
        t.Close();
        Assert.True(((PolylineEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single()).Shape.Closed);

        var ws2 = NewWs();
        var t2 = new PolylineTool(ws2);
        t2.Click(P(0, 0)); t2.Click(P(10, 0)); t2.Click(P(10, 5)); t2.Click(P(0, 0));
        Assert.True(((PolylineEntity)ws2.Drawing.Layers.SelectMany(l => l.Entities).Single()).Shape.Closed);
    }

    [Fact]
    public void Polyline_EscCancels_NothingAdded()
    {
        var ws = NewWs();
        var t = new PolylineTool(ws);
        t.Click(P(0, 0)); t.Click(P(10, 0));
        t.Cancel();
        Assert.True(t.Done);
        Assert.Empty(ws.Drawing.Layers.SelectMany(l => l.Entities));
    }

    [Fact]
    public void Polyline_TypedAbsoluteAndRelative()
    {
        var ws = NewWs();
        var t = new PolylineTool(ws);
        Assert.True(t.Type("5, 5"));
        Assert.True(t.Type("@10, 0"));
        Assert.False(t.Type("abc"));
        t.Finish();
        var e = (PolylineEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single();
        Assert.Equal(15, e.Shape.Points[1].X, 9);
        Assert.Equal(5, e.Shape.Points[1].Y, 9);
    }

    [Fact]
    public void Polyline_PreviewFollowsCursor()
    {
        var t = new PolylineTool(NewWs());
        Assert.Empty(t.Preview());
        t.Click(P(0, 0));
        t.Move(P(3, 4));
        Assert.Equal(2, ((LineEntity)t.Preview().Single()).Points.Count);
    }

    [Fact]
    public void Circle_CentreThenRadiusClickOrTyped()
    {
        var ws = NewWs();
        var t = new CircleTool(ws);
        t.Click(P(1, 2)); t.Click(P(4, 6));
        Assert.True(t.Done);
        var c = (CircleEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single();
        Assert.Equal(10, c.Diameter, 9);

        var ws2 = NewWs();
        var t2 = new CircleTool(ws2);
        t2.Click(P(0, 0));
        Assert.True(t2.Type("2.5"));
        Assert.Equal(5, ((CircleEntity)ws2.Drawing.Layers.SelectMany(l => l.Entities).Single()).Diameter, 9);
    }

    [Fact]
    public void Arc_TwoEndsThenCentre_PassesThroughBothEnds()
    {
        var ws = NewWs();
        var t = new ArcTool(ws);
        t.Click(P(10, 0)); t.Click(P(-10, 0)); t.Click(P(0, 0));
        var a = (ArcEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single();
        Assert.Equal(10, a.Radius, 9);
        Assert.Equal(0, a.Start, 9);
        Assert.Equal(180, a.Sweep, 9);
    }

    [Fact]
    public void Arc_ShiftInvertsDirection()
    {
        var ws = NewWs();
        var t = new ArcTool(ws) { Shift = true };
        t.Click(P(10, 0)); t.Click(P(-10, 0)); t.Click(P(0, 0));
        var a = (ArcEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single();
        Assert.Equal(-180, a.Sweep, 9);
    }

    [Fact]
    public void Rectangle_AnyDiagonalOrder_NormalisedLowerLeft()
    {
        var ws = NewWs();
        var t = new RectangleTool(ws);
        t.Click(P(10, 8)); t.Click(P(2, 3));
        var r = (RectangleEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single();
        Assert.Equal(2, r.LowerLeft.X, 9);
        Assert.Equal(3, r.LowerLeft.Y, 9);
        Assert.Equal(8, r.Width, 9);
        Assert.Equal(5, r.Height, 9);
    }

    [Fact]
    public void PointList_ClicksThenEnter()
    {
        var ws = NewWs();
        var t = new PointListTool(ws);
        t.Click(P(1, 1)); t.Click(P(2, 2));
        t.Finish();
        Assert.Equal(2, ((PointListEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single()).Points.Count);
    }

    [Fact]
    public void Spline_NeedsTwoControlPoints()
    {
        var ws = NewWs();
        var t = new SplineTool(ws);
        t.Click(P(0, 0));
        t.Finish();
        Assert.Empty(ws.Drawing.Layers.SelectMany(l => l.Entities));
        var t2 = new SplineTool(ws);
        t2.Click(P(0, 0)); t2.Click(P(5, 5)); t2.Click(P(10, 0));
        t2.Finish();
        Assert.Equal(3, ((SplineEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single()).ControlPoints.Count);
    }

    [Fact]
    public void Text_ClickRequestsText_PlaceAddsEntity_EmptyAddsNothing()
    {
        var ws = NewWs();
        var asked = new List<Point3>();
        var t = new TextTool(ws, asked.Add);
        t.Click(P(0, 0)); t.Click(P(0, 20));
        Assert.Equal(2, asked.Count);
        t.Place(asked[0], "AB");
        t.Place(asked[1], "");
        Assert.False(t.Done);
        Assert.Equal("AB", ((TextEntity)ws.Drawing.Layers.SelectMany(l => l.Entities).Single()).Text);
        t.Cancel();
        Assert.True(t.Done);
    }

    [Fact]
    public void Tool_CreatesSingleUndoStep()
    {
        var ws = NewWs();
        var t = new CircleTool(ws);
        t.Click(P(0, 0)); t.Click(P(5, 0));
        ws.UndoLast();
        Assert.Empty(ws.Drawing.Layers.SelectMany(l => l.Entities));
    }
}
