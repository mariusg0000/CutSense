// WHAT: Smoke tests proving the build toolchain and the Clipper2 dependency work headless.
using Clipper2Lib;

namespace CutSense.Tests;

public class ToolchainTests
{
    [Fact]
    public void Clipper2_UnionOfOverlappingSquares_HasExpectedArea()
    {
        var a = Clipper.MakePath(new double[] { 0, 0, 10, 0, 10, 10, 0, 10 });
        var b = Clipper.MakePath(new double[] { 5, 5, 15, 5, 15, 15, 5, 15 });

        var union = Clipper.Union(new PathsD { a }, new PathsD { b }, FillRule.NonZero);

        Assert.Single(union);
        Assert.Equal(175.0, Math.Abs(Clipper.Area(union[0])), 6);
    }
}
