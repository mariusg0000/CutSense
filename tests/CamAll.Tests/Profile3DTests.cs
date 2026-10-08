// WHAT: Tests of the 3D Profile generator, derived from the acceptance criteria of cam-operations-3d.md.
// HOW: Small meshes (a box, ramps) are machined in memory and the generated moves are inspected.
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class Profile3DTests
{
    private static SurfaceEntity Box(double w, double h, double z0, double z1)
    {
        var s = new SurfaceEntity();
        Point3 P(double x, double y, double z) => new(x, y, z);
        Point3[] b = { P(0, 0, z0), P(w, 0, z0), P(w, h, z0), P(0, h, z0) }, t = { P(0, 0, z1), P(w, 0, z1), P(w, h, z1), P(0, h, z1) };
        s.AddTriangle(t[0], t[1], t[2]); s.AddTriangle(t[0], t[2], t[3]);
        for (var i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            s.AddTriangle(b[i], b[j], t[j]); s.AddTriangle(b[i], t[j], t[i]);
        }
        return s;
    }

    private static SurfaceEntity Ramp(double rise)
    {
        var s = new SurfaceEntity();
        s.AddTriangle(new Point3(0, 0, 0), new Point3(20, 0, rise), new Point3(20, 20, rise));
        s.AddTriangle(new Point3(0, 0, 0), new Point3(20, 20, rise), new Point3(0, 20, 0));
        return s;
    }

    private static Toolpath Run(SurfaceEntity surface, Action<Mop> set)
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile3D, new[] { d.AddEntity(surface).Id });
        mop.Properties.SetValue(MopProp.ToolDiameter, 3.0);
        set(mop);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return Profile3DGenerator.Generate(d, ctx, null);
    }

    private static List<Move> Cuts(Toolpath t) => t.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();

    [Fact]
    public void WaterlineRough_DepthIncrement3_LayersEvery3()
    {
        var path = Run(Box(20, 20, -9, 0), m =>
        {
            m.Properties.SetValue(MopProp.Profile3DMethod, "WaterlineRough");
            m.Properties.SetValue(MopProp.TargetDepth, -9.0);
            m.Properties.SetValue(MopProp.DepthIncrement, 3.0);
        });
        var zs = Cuts(path).Select(c => Math.Round(c.End.Z, 6)).Distinct().OrderDescending().ToList();
        Assert.Equal(new[] { -3.0, -6.0, -9.0 }, zs);
    }

    [Fact]
    public void WaterlineFinish_IncrementZero_SingleLevel()
    {
        var path = Run(Box(20, 20, -9, 0), m =>
        {
            m.Properties.SetValue(MopProp.Profile3DMethod, "WaterlineFinish");
            m.Properties.SetValue(MopProp.TargetDepth, -5.0);
        });
        Assert.Equal(new[] { -5.0 }, Cuts(path).Select(c => c.End.Z).Distinct().ToArray());
        // The contour surrounds the 20 x 20 box offset by the tool radius (1.5) on every side.
        var cuts = Cuts(path);
        Assert.InRange(cuts.Max(c => c.End.X) - cuts.Min(c => c.End.X), 22.5, 23.5);
    }

    [Fact]
    public void Horizontal_StepOver01_Tool3_LinesAre03Apart()
    {
        var path = Run(Ramp(5), m =>
        {
            m.Properties.SetValue(MopProp.Profile3DMethod, "Horizontal");
            m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing");
            m.Properties.SetValue(MopProp.TargetDepth, -5.0);
            m.Properties.SetValue(MopProp.StepOver, 0.1);
        });
        var ys = Cuts(path).Select(c => Math.Round(c.End.Y, 6)).Distinct().OrderBy(y => y).ToList();
        for (var i = 1; i < 6; i++) Assert.Equal(0.3, ys[i] - ys[i - 1], 5);
    }

    [Fact]
    public void Scanline_FollowsSurfaceHeight()
    {
        var path = Run(Ramp(5), m =>
        {
            m.Properties.SetValue(MopProp.Profile3DMethod, "Horizontal");
            m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing");
            m.Properties.SetValue(MopProp.TargetDepth, -5.0);
            m.Properties.SetValue(MopProp.StepOver, 0.5);
        });
        // Flat tool on z = x / 4: the tip at x is the surface height at x + radius (the highest point under the tool).
        foreach (var c in Cuts(path).Where(c => c.End.X is > 2 and < 17))
            Assert.InRange(c.End.Z, (c.End.X + 1.5) / 4 - 0.2, (c.End.X + 1.5) / 4 + 0.2);
    }

    [Fact]
    public void GradientThreshold45_SuppressesSteepSegments()
    {
        void Configure(Mop m)
        {
            m.Properties.SetValue(MopProp.Profile3DMethod, "Horizontal");
            m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing");
            m.Properties.SetValue(MopProp.TargetDepth, -50.0);
            m.Properties.SetValue(MopProp.ScanlineGradientThreshold, 45.0);
        }
        foreach (var rise in new[] { 40.0, 10.0 })
        {
            var moves = Run(Ramp(rise), Configure).Moves;
            for (var i = 1; i < moves.Count; i++)
            {
                if (moves[i].Feed != FeedKind.Cut) continue;
                var from = moves[i - 1].End;
                var run = Math.Sqrt(Math.Pow(moves[i].End.X - from.X, 2) + Math.Pow(moves[i].End.Y - from.Y, 2));
                Assert.True(Math.Abs(moves[i].End.Z - from.Z) <= run * 1.0001 + 1e-9, $"slope too steep at move {i}");
            }
        }
    }

    [Fact]
    public void NonSurfaceSource_WarnsAndMakesNoPath()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile3D, new[] { d.AddEntity(new CircleEntity { Diameter = 5 }).Id });
        mop.Properties.SetValue(MopProp.ToolDiameter, 3.0);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var path = Profile3DGenerator.Generate(d, ctx, null);
        Assert.Empty(path.Moves);
        Assert.NotEmpty(path.Warnings);
    }

    private static void Finish(Mop m, double target)
    {
        m.Properties.SetValue(MopProp.Profile3DMethod, "Horizontal");
        m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing");
        m.Properties.SetValue(MopProp.TargetDepth, target);
        m.Properties.SetValue(MopProp.StepOver, 0.5);
    }

    [Fact]
    public void BackFace_FlipX_MirrorsYAndZ()
    {
        // Ramp rises with X from z 0 to 5 over y 0..20; the back face lies at y -20..0 and z 0..-5.
        var path = Run(Ramp(5), m =>
        {
            Finish(m, -10.0);
            m.Properties.SetValue(MopProp.BackFace, true);
            m.Properties.SetValue(MopProp.FlipAxis, "X");
            m.Properties.SetValue(MopProp.BackFaceZeroZ, 0.0);
        });
        var cuts = Cuts(path);
        Assert.InRange(cuts.Max(c => c.End.Y), -1, 2);
        Assert.InRange(cuts.Min(c => c.End.Z), -5.5, -4.5);
    }

    [Fact]
    public void Mold_MirrorsZ()
    {
        var path = Run(Ramp(5), m =>
        {
            Finish(m, -10.0);
            m.Properties.SetValue(MopProp.Mold, true);
        });
        Assert.InRange(Cuts(path).Min(c => c.End.Z), -5.5, -4.5);
    }

    [Fact]
    public void ClipArea_LimitsToolPositions()
    {
        var path = Run(Box(20, 20, -9, 0), m =>
        {
            Finish(m, -5.0);
            m.Properties.SetValue(MopProp.ClipMinX, 5.0);
            m.Properties.SetValue(MopProp.ClipMinY, 5.0);
            m.Properties.SetValue(MopProp.ClipMaxX, 15.0);
            m.Properties.SetValue(MopProp.ClipMaxY, 15.0);
        });
        var cuts = Cuts(path);
        Assert.NotEmpty(cuts);
        Assert.All(cuts, c => Assert.InRange(c.End.X, 5 - 1e-6, 15 + 1e-6));
        Assert.All(cuts, c => Assert.InRange(c.End.Y, 5 - 1e-6, 15 + 1e-6));
    }
}
