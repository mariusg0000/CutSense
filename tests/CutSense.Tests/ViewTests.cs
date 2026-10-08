// WHAT: Tests of the view camera, picking and snapping (T17, T18), derived from the acceptance criteria
// of ui-viewport.md (zoom keeps the cursor point fixed, orientation reset, rectangle selection, snap to object).
// HOW: Pure geometry on small drawings; screen positions are computed through the camera.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class ViewTests
{
    private static ViewCamera Camera() => new() { Width = 800, Height = 600, Scale = 4, Target = new Point3(10, 5, 0) };

    [Fact]
    public void TopViewProjectsXyWithYUp()
    {
        var c = Camera();
        var (x, y, _) = c.Project(new Point3(10, 5, 0));
        Assert.Equal((400, 300), (x, y));
        var (x2, y2, _) = c.Project(new Point3(11, 6, 0));
        Assert.Equal((404, 296), (x2, y2));
        Assert.True(c.IsTopView);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnprojectInvertsProject(bool perspective)
    {
        var c = Camera();
        c.Perspective = perspective;
        c.Rotate(20, -35);
        var p = new Point3(13, 2, 0);
        var (sx, sy, _) = c.Project(p);
        var back = c.Unproject(sx, sy)!.Value;
        Assert.Equal(p.X, back.X, 6);
        Assert.Equal(p.Y, back.Y, 6);
    }

    [Fact]
    public void ZoomKeepsPointUnderCursorFixed()
    {
        var c = Camera();
        var before = c.Unproject(123, 456)!.Value;
        c.ZoomAt(123, 456, 1.7);
        var after = c.Unproject(123, 456)!.Value;
        Assert.Equal(before.X, after.X, 9);
        Assert.Equal(before.Y, after.Y, 9);
        Assert.Equal(4 * 1.7, c.Scale, 9);
    }

    [Fact]
    public void PanMovesDrawingWithMouse()
    {
        var c = Camera();
        var p = new Point3(12, 7, 0);
        var s0 = c.Project(p);
        c.Pan(30, -10);
        var s1 = c.Project(p);
        Assert.Equal(s0.X + 30, s1.X, 9);
        Assert.Equal(s0.Y - 10, s1.Y, 9);
    }

    [Fact]
    public void StandardPlanesShowZVertically()
    {
        var c = Camera();
        c.Target = Point3.Origin;
        c.SetPlane(ViewPlane.XZ);
        var up = c.Project(new Point3(0, 0, 5));
        Assert.Equal(300 - 20, up.Y, 9);
        Assert.False(c.IsTopView);
        Assert.Null(c.Unproject(400, 300, 0)); // the XY plane is seen edge-on
        c.SetPlane(ViewPlane.YZ);
        var side = c.Project(new Point3(0, 3, 0));
        Assert.Equal(400 + 12, side.X, 9);
        c.SetPlane(ViewPlane.XY);
        Assert.True(c.IsTopView);
    }

    [Fact]
    public void FitFramesBoxWithMargin()
    {
        var c = Camera();
        c.Fit(new Box3(new Point3(0, 0, 0), new Point3(100, 50, 0)), 0.05);
        Assert.Equal(50, c.Target.X);
        var a = c.Project(new Point3(0, 0, 0));
        var b = c.Project(new Point3(100, 50, 0));
        Assert.InRange(a.X, 0, 800);
        Assert.InRange(b.X, 0, 800);
        Assert.InRange(a.Y, 0, 600);
        Assert.Equal(800 * 0.9, b.X - a.X, 6);
    }

    private static Drawing TwoShapes(out CircleEntity circle, out LineEntity line)
    {
        var d = new Drawing();
        circle = d.AddEntity(new CircleEntity { Center = new Point3(10, 10, 0), Diameter = 10 });
        line = d.AddEntity(new LineEntity());
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(30, 0, 0));
        return d;
    }

    [Fact]
    public void ClickPicksTopmostEntityWithinTolerance()
    {
        var d = TwoShapes(out var circle, out var line);
        Assert.Same(circle, Picking.Pick(d, new Point3(15.1, 10, 0), 0.5)); // on the circle outline
        Assert.Null(Picking.Pick(d, new Point3(10, 10, 0), 0.5)); // the centre is empty space
        Assert.Same(line, Picking.Pick(d, new Point3(20, 0.3, 0), 0.5));
    }

    [Fact]
    public void HiddenAndLockedLayersCannotBePicked()
    {
        var d = TwoShapes(out _, out _);
        d.Layers[0].Locked = true;
        Assert.Null(Picking.Pick(d, new Point3(20, 0, 0), 0.5));
        d.Layers[0].Locked = false;
        d.Layers[0].Visible = false;
        Assert.Null(Picking.Pick(d, new Point3(20, 0, 0), 0.5));
    }

    [Fact]
    public void RectangleSelectsOnlyEntitiesFullyInside()
    {
        var d = TwoShapes(out var circle, out _);
        var inside = Picking.Inside(d, new Point3(3, 3, 0), new Point3(17, 17, 0));
        Assert.Equal(new Entity[] { circle }, inside);
        Assert.Empty(Picking.Inside(d, new Point3(3, 3, 0), new Point3(12, 17, 0))); // covers the circle only partly
    }

    [Fact]
    public void SnapToObjectBeatsGridAndFindsCentreAndIntersection()
    {
        var d = TwoShapes(out _, out _);
        var l2 = d.AddEntity(new LineEntity());
        l2.Points.Add(new Point3(20, -10, 0));
        l2.Points.Add(new Point3(20, 10, 0));
        var centre = Picking.Snap(d, new Point3(10.2, 9.9, 0), 0.5, 1, true);
        Assert.Equal((SnapKind.Center, new Point3(10, 10, 0)), (centre.Kind, centre.Point));
        var cross = Picking.Snap(d, new Point3(20.1, 0.1, 0), 0.5, 1, true);
        Assert.Equal(SnapKind.Intersection, cross.Kind);
        Assert.Equal(20, cross.Point.X, 9);
        var grid = Picking.Snap(d, new Point3(7.4, 3.6, 0), 0.5, 1, false);
        Assert.Equal((SnapKind.Grid, new Point3(7, 4, 0)), (grid.Kind, grid.Point));
        Assert.Equal(SnapKind.None, Picking.Snap(d, new Point3(7.4, 3.6, 0), 0.5, 0, true).Kind);
    }

    [Fact]
    public void RectangleCornerSnapsToPointListPoint()
    {
        var d = new Drawing();
        var pts = d.AddEntity(new PointListEntity());
        pts.Points.Add(new Point3(12.34, 5.67, 0));
        var snap = Picking.Snap(d, new Point3(12.4, 5.6, 0), 0.5, 0, true);
        Assert.Equal(new Point3(12.34, 5.67, 0), snap.Point);
    }
}
