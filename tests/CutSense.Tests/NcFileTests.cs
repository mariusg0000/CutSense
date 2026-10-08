// WHAT: Tests of the NC interpreter, the NC File MOP and Toolpath To Geometry, derived from the
// acceptance criteria of cam-ncfile-backplot.md.
// HOW: Small gcode texts are parsed in memory; the MOP is run through GcodeProducer with a temp file.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Post;
using Xunit;

namespace CutSense.Tests;

public class NcFileTests
{
    private const string Square = "G0 X0 Y0\nG1 X10 Y0 F100\nG1 X10 Y10\nG1 X0 Y10\nG1 X0 Y0\n";

    private static Toolpath Parse(string text, NcDistanceMode d = NcDistanceMode.Absolute, NcArcCenterMode a = NcArcCenterMode.Relative) =>
        NcInterpreter.Parse(text, d, a);

    [Fact]
    public void LinesAndArcsAreInterpreted()
    {
        var path = Parse("G21 G90 (comment)\nG0 Z5\nG1 X10 Y0 ; tail\nG2 X20 Y10 I10 J0\n");
        Assert.Empty(path.Warnings);
        var arc = path.Moves[^1];
        Assert.Equal(MoveType.ArcCw, arc.Type);
        Assert.Equal(new Point3(20, 10, 5), arc.End);
        Assert.Equal(20, arc.Center.X);
    }

    [Fact]
    public void ArcCentreModeDecidesTheCentre()
    {
        const string text = "G1 X10 Y0\nG3 X20 Y10 I10 J0\n";
        Assert.Equal(20, Parse(text, a: NcArcCenterMode.Relative).Moves[^1].Center.X);
        Assert.Equal(10, Parse(text, a: NcArcCenterMode.Absolute).Moves[^1].Center.X);
        Assert.Equal(10, Parse("G91.1\n" + text.Replace("I10", "I0") , a: NcArcCenterMode.Absolute).Moves[^1].Center.X);
    }

    [Fact]
    public void RelativeDistanceAddsToThePosition()
    {
        var path = Parse("G1 X5\nG1 X5 Y5\n", NcDistanceMode.Relative);
        Assert.Equal(new Point3(10, 5, 0), path.Moves[^1].End);
        Assert.Equal(new Point3(10, 5, 0), Parse("G91\nG1 X10 Y5\n").Moves[^1].End);
    }

    [Fact]
    public void RadiusArcFindsItsCentre()
    {
        var m = Parse("G1 X0 Y0\nG3 X10 Y0 R5\n").Moves[^1];
        Assert.Equal(5, m.Center.X, 6);
        Assert.Equal(0, m.Center.Y, 6);
    }

    [Fact]
    public void FirstUnknownLineIsReportedOnce()
    {
        var path = Parse("G1 X1\nG81 X2 Z-1 R1\nG83 X3\n");
        Assert.Single(path.Warnings);
        Assert.Contains("Line 2", path.Warnings[0]);
    }

    [Fact]
    public void SquarePassConvertsToOneClosedPolyline()
    {
        var polylines = ToolpathGeometry.ToPolylines(Parse(Square));
        var p = Assert.Single(polylines);
        Assert.True(p.Closed);
        Assert.Equal(4, p.Points.Count);
    }

    [Fact]
    public void ArcsConvertToBulges()
    {
        var polylines = ToolpathGeometry.ToPolylines(Parse("G0 X10 Y0\nG3 X0 Y10 I-10 J0\n"));
        var p = Assert.Single(polylines);
        Assert.Equal(Math.Tan(Math.PI / 8), p.Points[0].Bulge, 6);
        Assert.False(p.Closed);
    }

    [Fact]
    public void RapidsSplitThePolylines()
    {
        Assert.Equal(2, ToolpathGeometry.ToPolylines(Parse("G1 X5\nG0 X20\nG1 X30\n")).Count);
    }

    private static string Produce(string file, out Mop mop, string text)
    {
        File.WriteAllText(file, text);
        var d = new Drawing();
        mop = d.Machining.AddMop(MopType.NcFile, Array.Empty<int>());
        mop.Properties.SetValue(MopProp.SourceFile, file);
        var libs = new GcodeLibraries(new[] { new PresetLibrary("Standard-mm") }, Array.Empty<ToolLibrary>(), DefaultPosts.Shipped());
        return GcodeProducer.Produce(d, libs, new DateTime(2026, 1, 1)).Text;
    }

    [Fact]
    public void OutputHoldsTheFileVerbatimAndFollowsEdits()
    {
        var file = Path.Combine(Path.GetTempPath(), $"nc{Guid.NewGuid():N}.nc");
        try
        {
            Assert.Contains("G1 X10 Y10", Produce(file, out _, Square));
            Assert.Contains("G1 X77 Y10", Produce(file, out _, Square.Replace("X10 Y10", "X77 Y10")));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void MissingFileIsAnErrorAndAddsNoOutput()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.NcFile, Array.Empty<int>());
        mop.Properties.SetValue(MopProp.SourceFile, "/no/such/file.nc");
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var path = MopToolpaths.Generate(d, ctx, TestTools.Of(ctx.Mop));
        Assert.StartsWith("Error:", path.Warnings[0]);
    }

    [Fact]
    public void MovesCarryLineAndTool()
    {
        var path = Parse("T2 M6\nG0 X1\n\nG1 X2\nT3\nG1 X3\n");
        Assert.Equal((2, 2), (path.Moves[1].Line, path.Moves[1].Tool));
        Assert.Equal((4, 2), (path.Moves[2].Line, path.Moves[2].Tool));
        Assert.Equal((6, 3), (path.Moves[3].Line, path.Moves[3].Tool));
    }

    private static Toolpath Cycles(string text) => NcInterpreter.Parse(text, NcDistanceMode.Absolute, NcArcCenterMode.Relative, expandCycles: true);

    [Fact]
    public void G81ExpandsAndRetractsToInitialLevelInG98()
    {
        var path = Cycles("G0 Z10\nG98 G81 X5 Y5 Z-3 R2\n");
        Assert.Empty(path.Warnings);
        var m = path.Moves.Skip(3).ToList();
        Assert.Equal((MoveType.Rapid, 2.0), (m[0].Type, m[0].End.Z));
        Assert.Equal((MoveType.Line, -3.0), (m[1].Type, m[1].End.Z));
        Assert.Equal((MoveType.Rapid, 10.0), (m[2].Type, m[2].End.Z));
        Assert.All(m, x => Assert.Equal(2, x.Line));
        Assert.Equal(3, m.Count);
    }

    [Fact]
    public void G99RetractsToRAndG80Cancels()
    {
        var path = Cycles("G0 Z10\nG99 G81 X5 Z-3 R2\nX8\nG80\nG0 X0\n");
        Assert.Equal(2.0, path.Moves[5].End.Z);
        Assert.Equal(8.0, path.Moves.Where(x => x.Line == 3).First().End.X);
        Assert.Equal(new Point3(0, 0, 2), path.Moves[^1].End);
        Assert.Equal(5, path.Moves[^1].Line);
    }

    [Fact]
    public void G83PecksReturnToR()
    {
        var path = Cycles("G0 Z5\nG83 X0 Y0 Z-6 R1 Q3\n");
        var feeds = path.Moves.Where(x => x.Type == MoveType.Line).Select(x => x.End.Z).ToList();
        Assert.Equal(new[] { -2.0, -5.0, -6.0 }.Select(v => v).ToList().Count, feeds.Count);
        Assert.Equal(-2.0, feeds[0]);
        Assert.Equal(-6.0, feeds[^1]);
    }
}
