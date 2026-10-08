// WHAT: Tests of the Profile side profile, derived from cam-toolpath-features.md (Side profile acceptance).
// HOW: A rectangle is profiled in depth steps and the width of the cut at each depth is measured.
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class SideProfileTests
{
    private static Toolpath Run(string method, double value, string inside = "Outside")
    {
        var d = new Drawing();
        var id = d.AddEntity(new RectangleEntity { Width = 20, Height = 10 }).Id;
        var mop = d.Machining.AddMop(MopType.Profile, new[] { id });
        mop.Properties.SetValue(MopProp.ToolDiameter, 6.0);
        mop.Properties.SetValue(MopProp.DepthIncrement, 1.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -3.0);
        mop.Properties.SetValue(MopProp.InsideOutside, inside);
        mop.Properties.SetValue(MopProp.SideProfileMethod, method);
        mop.Properties.SetValue(MopProp.SideProfileValue, value);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return ProfileGenerator.Generate(d, ctx, null);
    }

    private static double WidthAt(Toolpath t, double z)
    {
        var xs = t.Moves.Where(m => m.Feed == FeedKind.Cut && Math.Abs(m.End.Z - z) < 1e-9).Select(m => m.End.X).ToList();
        return xs.Max() - xs.Min();
    }

    [Theory]
    [InlineData(45.0, 1)]
    [InlineData(-45.0, -1)]
    public void Slope45_Outside_OffsetGrowsWithDepth(double value, int sign)
    {
        var path = Run("Slope", value);
        foreach (var depth in new[] { 1, 2, 3 }) Assert.Equal(26 + sign * 2 * depth, WidthAt(path, -depth), 3);
    }

    [Fact]
    public void Slope45_Inside_IsMirrored()
    {
        var path = Run("Slope", 45, "Inside");
        Assert.Equal(12, WidthAt(path, -1), 3); // the inner tool path collapses from depth 2
    }

    [Fact]
    public void Radii_StartVerticalAndEndAtTheRadius()
    {
        Assert.True(SideProfile.Offset(SideProfileMethod.ConvexRadius, 5, 0.5) < 0.03);
        Assert.Equal(5, SideProfile.Offset(SideProfileMethod.ConvexRadius, 5, 5), 9);
        Assert.Equal(5, SideProfile.Offset(SideProfileMethod.ConcaveRadius, 5, 8), 9);
        Assert.True(SideProfile.Offset(SideProfileMethod.ConcaveRadius, 5, 0.5) > 1.4);
    }
}
