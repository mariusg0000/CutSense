// WHAT: Tests of ViewCamera.VisibleRect and Resize (the visible model rectangle reported by the agent
// screenshot and the size change that keeps everything visible before visible).
// HOW: Pure camera geometry on a top orthographic camera; expected rectangles are computed by hand
// from Width/Height divided by Scale around Target.
using CutSense.Core.Geometry;
using Xunit;

namespace CutSense.Tests;

public class ViewCameraTests
{
    private static ViewCamera TopCamera() => new() { Width = 800, Height = 600, Scale = 2, Target = new Point3(100, 50, 0) };

    [Fact]
    public void VisibleRectIsTopOrthoAreaAroundTarget()
    {
        var rect = TopCamera().VisibleRect();
        Assert.NotNull(rect);
        Assert.Equal((-100, -100, 300, 200), (rect!.Value.MinX, rect.Value.MinY, rect.Value.MaxX, rect.Value.MaxY));
    }

    [Fact]
    public void VisibleRectIsNullForPerspective()
    {
        var c = TopCamera();
        c.Perspective = true;
        Assert.Null(c.VisibleRect());
    }

    [Fact]
    public void VisibleRectIsNullForSidePlane()
    {
        var c = TopCamera();
        c.SetPlane(ViewPlane.XZ);
        Assert.Null(c.VisibleRect());
    }

    [Fact]
    public void ResizeHalvesScaleAndKeepsHorizontalRangeAndCentre()
    {
        var c = TopCamera();
        var before = c.VisibleRect()!.Value;
        c.Resize(400, 600);
        Assert.Equal(1, c.Scale);
        Assert.Equal(new Point3(100, 50, 0), c.Target);
        var after = c.VisibleRect()!.Value;
        Assert.Equal(before.MinX, after.MinX);
        Assert.Equal(before.MaxX, after.MaxX);
        Assert.Equal((before.MinX + before.MaxX) / 2, (after.MinX + after.MaxX) / 2);
        Assert.Equal((before.MinY + before.MaxY) / 2, (after.MinY + after.MaxY) / 2);
        Assert.True(after.MinY <= before.MinY && after.MaxY >= before.MaxY);
    }

    [Fact]
    public void ResizeToDoubleSizeDoublesScaleAndKeepsVisibleRect()
    {
        var c = TopCamera();
        var before = c.VisibleRect()!.Value;
        c.Resize(1600, 1200);
        Assert.Equal(4, c.Scale);
        Assert.Equal(new Point3(100, 50, 0), c.Target);
        Assert.Equal(before, c.VisibleRect()!.Value);
    }
}
