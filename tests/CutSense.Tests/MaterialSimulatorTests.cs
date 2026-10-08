// WHAT: Tests of the material removal simulator, derived from the acceptance criteria of cam-simulator.md.
// HOW: Small gcode programs are interpreted with expandCycles and cut into a 100 x 100 x 10 stock (top Z 0)
// at 0.5 mm cells; section widths are measured on the heightmap with one cell of tolerance.
using CutSense.Core.Cam;
using CutSense.Core.Cam.Simulation;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class MaterialSimulatorTests
{
    private static readonly Stock Block = new() { SizeX = 100, SizeY = 100, SizeZ = 10 };

    private static MaterialSimulator Run(string gcode, SimTool? tool, bool toEnd = true)
    {
        var path = NcInterpreter.Parse(gcode, NcDistanceMode.Absolute, NcArcCenterMode.Relative, expandCycles: true);
        var sim = new MaterialSimulator(Block, path.Moves, _ => tool, 200);
        if (toEnd) sim.AdvanceTo(path.Moves.Count - 1);
        return sim;
    }

    private static float At(MaterialSimulator s, double x, double y) =>
        s.Map.Z[(int)(y / s.Map.Cell) * s.Map.Nx + (int)(x / s.Map.Cell)];

    private static double WidthAt(MaterialSimulator s, double x, double below) =>
        Enumerable.Range(0, s.Map.Ny).Count(iy => s.Map.Z[iy * s.Map.Nx + (int)(x / s.Map.Cell)] < below) * s.Map.Cell;

    [Fact]
    public void EndMillSlotHasToolWidthAndDepth()
    {
        var s = Run("G0 X10 Y50 Z5\nG1 Z-3\nG1 X90\n", new SimTool(6, ToolProfile.EndMill));
        Assert.InRange(WidthAt(s, 50, -2.9), 5.5, 6.5);
        Assert.Equal(-3, At(s, 50, 50), 3);
        Assert.Equal(0, At(s, 50, 40), 3);
    }

    [Fact]
    public void BallNoseLeavesACircularSection()
    {
        var s = Run("G0 X50 Y50 Z5\nG1 Z-3\nG1 X60\n", new SimTool(6, ToolProfile.BallNose));
        Assert.Equal(-3, At(s, 55, 50.25), 0.1);
        Assert.Equal(-Math.Sqrt(9 - 2.25 * 2.25), At(s, 55, 52.25), 0.05);
    }

    [Fact]
    public void VCutterWidthFollowsDepthAndAngle()
    {
        var s = Run("G0 X50 Y50 Z5\nG1 Z-2\nG1 X60\n", new SimTool(10, ToolProfile.VCutter, 90));
        Assert.InRange(WidthAt(s, 55, -0.05), 3.5, 4.5);
        Assert.Equal(-1, At(s, 55, 51.25), 0.4);
    }

    [Fact]
    public void DrillMakesAHoleWithAConicalWall()
    {
        var s = Run("G98 G81 X50 Y50 Z-5 R2\n", new SimTool(4, ToolProfile.Drill));
        Assert.Equal(-5, At(s, 50.25, 50.25), 0.4);
        Assert.Equal(-5 + 1.5 / Math.Tan(59 * Math.PI / 180), At(s, 51.5, 50.25), 0.4);
        Assert.Equal(0, At(s, 53, 50), 3);
    }

    [Fact]
    public void ArcCutsAlongTheCircle()
    {
        var s = Run("G0 X70 Y50 Z5\nG1 Z-2\nG3 X70 Y50 I-20 J0\n", new SimTool(2, ToolProfile.EndMill));
        Assert.Equal(-2, At(s, 50.25, 70.25), 0.01);
        Assert.Equal(0, At(s, 50, 50), 3);
    }

    [Fact]
    public void RapidThroughStockIsFlaggedWithItsLine()
    {
        var s = Run("G0 X10 Y50 Z5\nG0 Z-3\nG0 X40\n", new SimTool(6, ToolProfile.EndMill));
        Assert.Equal(new[] { 2, 3 }, s.RapidHits);
        Assert.Equal(0, At(s, 30, 50), 3);
        Assert.Equal(1, s.Map.Flag[(int)(50 / s.Map.Cell) * s.Map.Nx + (int)(30 / s.Map.Cell)]);
    }

    [Fact]
    public void UndefinedStockIsAnError()
    {
        var path = NcInterpreter.Parse("G0 X1\n", NcDistanceMode.Absolute, NcArcCenterMode.Relative);
        Assert.Throws<ArgumentException>(() => new MaterialSimulator(new Stock(), path.Moves, _ => null, 200));
    }

    [Fact]
    public void AdvanceAfterResetEqualsAStraightRun()
    {
        const string code = "G0 X10 Y50 Z5\nG1 Z-3\nG1 X90\nG1 Y20\nG1 X10\n";
        var straight = Run(code, new SimTool(6, ToolProfile.EndMill));
        var back = Run(code, new SimTool(6, ToolProfile.EndMill));
        back.AdvanceTo(2);
        back.AdvanceTo(back.Position + 3);
        back.AdvanceTo(1);
        Assert.Equal(0, At(back, 50, 50), 3);
        back.AdvanceTo(int.MaxValue);
        Assert.Equal(straight.Map.Z, back.Map.Z);
    }

    [Fact]
    public void MovesWithoutToolDataAreNotCutAndReported()
    {
        var s = Run("T7\nG0 X10 Y50 Z5\nG1 Z-3\nG1 X90\n", null);
        Assert.Contains(7, s.MissingTools);
        Assert.Equal(0, At(s, 50, 50), 3);
    }

    [Fact]
    public void DirtyRangeCoversOnlyTheChangedCells()
    {
        var s = Run("G0 X50 Y50 Z5\nG1 Z-1\n", new SimTool(4, ToolProfile.EndMill), toEnd: false);
        s.TakeDirty();
        s.AdvanceTo(int.MaxValue);
        var (x0, y0, x1, y1) = s.TakeDirty()!.Value;
        Assert.InRange(x1 - x0, 6, 9);
        Assert.InRange(y1 - y0, 6, 9);
        Assert.Null(s.TakeDirty());
    }

    [Fact]
    public void ToolComesFromTheLibraryByIndexElseFallback()
    {
        var lib = new ToolLibrary("L");
        lib.Add(new Tool { Index = 2, Diameter = 8, Profile = ToolProfile.BallNose });
        var fallback = new SimTool(3, ToolProfile.EndMill);
        Assert.Equal(new SimTool(8, ToolProfile.BallNose, 0), MaterialSimulator.ResolveTool(2, new[] { lib }, fallback));
        Assert.Equal(fallback, MaterialSimulator.ResolveTool(5, new[] { lib }, fallback));
        Assert.Null(MaterialSimulator.ResolveTool(5, new[] { lib }, null));
    }
}
