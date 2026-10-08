// WHAT: Tests of the Lathe MOP and its post processor conversion, derived from the acceptance
// criteria of cam-operations-lathe.md.
// HOW: A profile line at Y=-2 (radius 2) along +X is turned from stock radius 5; toolpaths are checked
// in drawing coordinates, gcode through the shipped Lathe post.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Post;
using Xunit;

namespace CutSense.Tests;

public class LatheTests
{
    private static Drawing Profile(Action<Mop>? setup = null)
    {
        var d = new Drawing("l") { Units = Units.Mm };
        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, -2));
        line.Shape.Points.Add(new PolyPoint(10, -2));
        d.AddEntity(line);
        var m = d.Machining.AddMop(MopType.Lathe, new[] { line.Id });
        m.Properties.SetValue(MopProp.WorkPlane, "XZ");
        m.Properties.SetValue(MopProp.StockSurface, 5.0);
        m.Properties.SetValue(MopProp.ClearancePlane, 7.0);
        m.Properties.SetValue(MopProp.DepthIncrement, 1.0);
        m.Properties.SetValue(MopProp.RoughingClearance, 0.2);
        setup?.Invoke(m);
        return d;
    }

    private static Toolpath Generate(Drawing d)
    {
        var mop = d.Machining.AllMops.First();
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        return MopToolpaths.Generate(d, ctx, TestTools.Of(ctx.Mop));
    }

    private static string Gcode(Drawing d)
    {
        var libs = new GcodeLibraries(new[] { new PresetLibrary("Standard-mm") }, Array.Empty<ToolLibrary>(), DefaultPosts.Shipped());
        d.Machining.PostProcessor = "Lathe";
        return GcodeProducer.Produce(d, libs, new DateTime(2026, 1, 1)).Text;
    }

    [Fact]
    public void RoughingPassesThenFollowingCutAtClearance()
    {
        var path = Generate(Profile());
        Assert.Empty(path.Warnings);
        var cuts = path.Moves.Where(m => m.Feed == FeedKind.Cut).ToList();
        Assert.Equal(new double[] { 4, 3, 2.2 }, cuts.Select(m => -m.End.Y).Distinct().ToArray());
    }

    [Fact]
    public void RightHandMovesTowardDecreasingZ()
    {
        var cut = Generate(Profile()).Moves.First(m => m.Feed == FeedKind.Cut);
        Assert.Equal(0, cut.End.X, 9);
        var left = Generate(Profile(m => m.Properties.SetValue(MopProp.LatheCutDirection, "LeftHand"))).Moves.First(m => m.Feed == FeedKind.Cut);
        Assert.Equal(10, left.End.X, 9);
    }

    [Fact]
    public void FinishingMakesOnlyTheFollowingCut()
    {
        var path = Generate(Profile(m => m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing")));
        Assert.Equal(new[] { 2.2 }, path.Moves.Where(m => m.Feed == FeedKind.Cut).Select(m => -m.End.Y).Distinct().ToArray());
    }

    [Fact]
    public void LeadMovesAreAt45Degrees()
    {
        var path = Generate(Profile(m =>
        {
            m.Properties.SetValue(MopProp.RoughingFinishing, "Finishing");
            m.Properties.SetValue(MopProp.LatheLeadInLength, 1.0);
            m.Properties.SetValue(MopProp.LatheLeadOutLength, 1.0);
        }));
        var plunge = path.Moves.First(m => m.Feed == FeedKind.Plunge);
        Assert.Equal((11, 3.2), (Math.Round(plunge.End.X, 9), Math.Round(-plunge.End.Y, 9)));
        var leadOut = path.Moves.First(m => m.Feed == FeedKind.LeadOut);
        Assert.Equal((-1, 3.2), (Math.Round(leadOut.End.X, 9), Math.Round(-leadOut.End.Y, 9)));
    }

    [Fact]
    public void NonXzWorkPlaneWarns()
    {
        var path = Generate(Profile(m => m.Properties.SetValue(MopProp.WorkPlane, "XY")));
        Assert.Contains(path.Warnings, w => w.Contains("XZ"));
    }

    [Fact]
    public void StockSurfaceAutoIsHalfTheStockDiameter()
    {
        var d = Profile(m => m.Properties.SetInherit(MopProp.StockSurface));
        d.Machining.Stock.SizeX = 100;
        d.Machining.Stock.SizeY = 9;
        d.Machining.Stock.SizeZ = 9;
        var mop = d.Machining.AllMops.First();
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        Assert.Equal(4.5, ctx.GetDouble(MopProp.StockSurface));
    }

    [Fact]
    public void PostWritesLatheXAsDiameterAndZAlongTheAxis()
    {
        var text = Gcode(Profile());
        Assert.Contains("X8 ", text + " ");
        Assert.Contains("X4.4", text);
        Assert.Contains("Z0", text);
        Assert.DoesNotContain(" Y", text);
        Assert.Contains("G7", text);
    }

    [Fact]
    public void RadiusModeWritesRadii()
    {
        var d = Profile();
        var libs = new GcodeLibraries(new[] { new PresetLibrary("Standard-mm") }, Array.Empty<ToolLibrary>(),
            DefaultPosts.Shipped().Select(p => p.Name == "Lathe" ? PostDefinition.Parse("Lathe", p.Source.Replace("Lathe X Mode=Diameter", "Lathe X Mode=Radius")) : p).ToList());
        d.Machining.PostProcessor = "Lathe";
        var text = GcodeProducer.Produce(d, libs, new DateTime(2026, 1, 1)).Text;
        Assert.Contains("X2.2", text);
        Assert.Contains("G8", text);
    }
}
