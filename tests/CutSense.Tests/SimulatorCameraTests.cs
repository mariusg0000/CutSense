// WHAT: Tests of the simulator camera math (cam-simulator.md): axis views, rotation, snap, pan, zoom to cursor.
// HOW: Points are pushed through the view matrix and compared in view space (X right, Y up, Z to viewer).
using System.Numerics;
using CutSense.App;
using Xunit;

namespace CutSense.Tests;

public class SimulatorCameraTests
{
    private static Vector3 ToView(SimulatorCamera c, Vector3 world) => Vector3.Transform(world, c.View);

    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4, $"{expected} vs {actual}");
    }

    [Theory]
    [InlineData(SimView.Top, 1, 0, 0, 1, 0, 0)]
    [InlineData(SimView.Top, 0, 1, 0, 0, 1, 0)]
    [InlineData(SimView.Front, 0, 0, 1, 0, 1, 0)]
    [InlineData(SimView.Front, 0, -1, 0, 0, 0, 1)]
    [InlineData(SimView.Back, 1, 0, 0, -1, 0, 0)]
    [InlineData(SimView.Right, 0, 1, 0, 1, 0, 0)]
    [InlineData(SimView.Right, 1, 0, 0, 0, 0, 1)]
    [InlineData(SimView.Left, 0, 1, 0, -1, 0, 0)]
    [InlineData(SimView.Bottom, 0, 0, -1, 0, 0, 1)]
    public void AxisViewsLookFromTheNamedSide(SimView view, float wx, float wy, float wz, float vx, float vy, float vz)
    {
        var c = new SimulatorCamera();
        c.GoTo(view);
        c.Step(1);
        Near(new Vector3(vx, vy, vz), ToView(c, new Vector3(wx, wy, wz)));
    }

    [Fact]
    public void IsoViewHasZUpAndLooksFromFrontRightAbove()
    {
        var c = new SimulatorCamera();
        c.GoTo(SimView.Iso);
        c.Step(1);
        Assert.True(ToView(c, Vector3.UnitZ).Y > 0.5f);
        Assert.True(ToView(c, new Vector3(1, -1, 1)).Z > 1);
    }

    [Fact]
    public void TransitionEndsExactlyOnTheTarget()
    {
        var c = new SimulatorCamera();
        c.GoTo(SimView.Front);
        Assert.True(c.Animating);
        c.Step(0.1f);
        Assert.True(c.Animating);
        c.Step(1);
        Assert.False(c.Animating);
        Near(Vector3.UnitY, ToView(c, Vector3.UnitZ));
    }

    [Fact]
    public void DraggingRightTurnsTheNearSideToTheRight()
    {
        var c = new SimulatorCamera();
        c.BeginRotate();
        c.Rotate(100, 0, false);
        Assert.True(ToView(c, Vector3.UnitZ).X > 0.5f);
        c.Rotate(0, 100, false);
        Assert.True(ToView(c, Vector3.UnitZ).Y < -0.5f);
    }

    [Fact]
    public void RotationIsRelativeToTheStartNotAccumulated()
    {
        var c = new SimulatorCamera();
        c.BeginRotate();
        c.Rotate(50, 30, false);
        c.Rotate(0, 0, false);
        Near(Vector3.UnitZ, ToView(c, Vector3.UnitZ));
    }

    [Fact]
    public void SnapRotatesAroundOneAxisInFifteenDegreeSteps()
    {
        var c = new SimulatorCamera();
        c.BeginRotate();
        c.Rotate(60, 10, true, 0.008);
        var back = ToView(c, Vector3.UnitZ);
        var angle = Math.Asin(back.X) * 180 / Math.PI;
        Assert.Equal(0, Math.Abs(angle / 15 - Math.Round(angle / 15)), 3);
        Assert.Equal(0, back.Y, 4);
    }

    [Fact]
    public void ZoomKeepsThePointUnderTheCursorFixed()
    {
        var c = new SimulatorCamera { Scale = 100, Target = new Vector3(5, 5, 0) };
        c.GoTo(SimView.Iso);
        c.Step(1);
        var (nx, ny, aspect) = (0.4f, -0.3f, 1.5f);
        Vector3 Under() => c.Target + c.ViewToWorld(new Vector3(nx * c.Scale * aspect, ny * c.Scale, 0));
        var before = Under();
        c.ZoomAt(2, nx, ny, aspect);
        Assert.Equal(50, c.Scale, 3);
        Near(before, Under());
    }

    [Fact]
    public void PanMovesTheSceneWithTheMouse()
    {
        var c = new SimulatorCamera { Scale = 10 };
        // Top view, 200 x 100 pixels show 40 x 20 world units: 100 px right = 20 units, the scene follows the mouse.
        c.Pan(100, 0, 200, 100);
        Near(new Vector3(-20, 0, 0), c.Target);
        c.Pan(0, 50, 200, 100);
        Near(new Vector3(-20, 10, 0), c.Target);
    }
}
