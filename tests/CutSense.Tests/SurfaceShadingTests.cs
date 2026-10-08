using CutSense.Core.Geometry;
using Xunit;

namespace CutSense.Tests;

public class SurfaceShadingTests
{
    private static readonly Point3 A = new(0, 0, 0), B = new(1, 0, 0), C = new(0, 1, 0);

    [Fact]
    public void CounterClockwiseFaceLooksAtTopViewer() =>
        Assert.Equal(1, SurfaceShading.Facing(A, B, C, Matrix4.Identity), 6);

    [Fact]
    public void ReversedWindingFacesAway() =>
        Assert.Equal(-1, SurfaceShading.Facing(A, C, B, Matrix4.Identity), 6);

    [Fact]
    public void DegenerateTriangleIsZero() =>
        Assert.Equal(0, SurfaceShading.Facing(A, B, B, Matrix4.Identity));
}
