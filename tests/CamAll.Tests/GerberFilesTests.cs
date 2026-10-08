using CamAll.Core.Io;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class GerberFilesTests
{
    private const string Plain = "%FSLAX24Y24*%\n%MOMM*%\n%ADD10C,0.5*%\n%ADD11R,2X1*%\nD10*\nX00000Y00000D02*\nX100000Y00000D01*\nG03*\nX100000Y100000I0J50000D01*\n" +
        "D11*\nX200000Y200000D03*\nM02*\n";

    private static GerberImport Import(GerberOptions options, params string[] contents)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var paths = contents.Select((c, i) => { var p = Path.Combine(dir, $"f{i}.gbr"); File.WriteAllText(p, c); return p; }).ToList();
        return GerberFiles.Read(paths, options);
    }

    private static readonly GerberOptions Off = new(false, false, false, false);

    [Fact]
    public void TraceKeepsLineAndArcSectionsWhenOptionsAreOff()
    {
        var drawing = Import(Off, Plain).Drawing;
        var polylines = drawing.AllEntities.OfType<PolylineEntity>().ToList();
        Assert.Equal(2, polylines.Count);
        var trace = polylines.Single(p => !p.Shape.Closed);
        Assert.Equal(3, trace.Shape.Points.Count);
        Assert.NotEqual(0, trace.Shape.Points[1].Bulge);
        Assert.Equal(Units.Mm, drawing.Units);
    }

    [Fact]
    public void FlashedRectangleHasApertureSize()
    {
        var rect = Import(Off, Plain).Drawing.AllEntities.OfType<PolylineEntity>().Single(p => p.Shape.Closed);
        var box = rect.Extents();
        Assert.Equal(2, box.Max.X - box.Min.X, 6);
        Assert.Equal(1, box.Max.Y - box.Min.Y, 6);
    }

    [Fact]
    public void FlattenGivesOneLayer()
    {
        var import = Import(new GerberOptions(true, false, false, true), Plain, Plain);
        Assert.Single(import.Drawing.Layers);
        Assert.All(import.Drawing.AllEntities.OfType<PolylineEntity>(), p => Assert.True(p.Shape.Closed));
    }

    [Fact]
    public void TwoFilesGiveTwoLayers() =>
        Assert.Equal(2, Import(Off, Plain, Plain).Drawing.Layers.Count);

    [Fact]
    public void ClearPolarityIsSubtractedOnlyWhenEnabled()
    {
        const string Holed = "%FSLAX24Y24*%\n%MOMM*%\n%ADD10R,10X10*%\n%ADD11C,2*%\nD10*\nX0Y0D03*\n%LPC*%\nD11*\nX0Y0D03*\nM02*\n";
        var area = (GerberOptions o) => Import(o, Holed).Drawing.AllEntities.OfType<PolylineEntity>().Count();
        Assert.Equal(1, area(Off));
        Assert.Equal(2, area(new GerberOptions(false, true, false, false)));
        Assert.Equal(1, Import(Off, Holed).Drawing.Layers.Count);
    }

    [Fact]
    public void ExcellonHitsBecomePointListsPerTool()
    {
        const string Drill = "M48\nMETRIC\nT01C0.8\nT02C1.0\n%\nT01\nX001500Y002500\nX3.5Y4.5\nT02\nX010000Y010000\nM30\n";
        var lists = Import(Off, Drill).Drawing.AllEntities.OfType<PointListEntity>().ToList();
        Assert.Equal(2, lists.Count);
        Assert.Equal(2, lists[0].Points.Count);
        Assert.Equal(1.5, lists[0].Points[0].X, 6);
        Assert.Equal(3.5, lists[0].Points[1].X, 6);
    }

    [Fact]
    public void RegionBecomesClosedPolyline()
    {
        const string Region = "%FSLAX24Y24*%\n%MOMM*%\nG36*\nX0Y0D02*\nG01*\nX100000Y0D01*\nX100000Y100000D01*\nX0Y100000D01*\nX0Y0D01*\nG37*\nM02*\n";
        var shape = Import(Off, Region).Drawing.AllEntities.OfType<PolylineEntity>().Single().Shape;
        Assert.True(shape.Closed);
    }
}
