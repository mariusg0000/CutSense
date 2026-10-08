// WHAT: Tests of DXF import/export and spline evaluation (T15), derived from the acceptance criteria
// of io-formats.md (DXF import, DXF export).
// HOW: Small ASCII DXF files are built from (code, value) pairs, read, and checked entity by entity;
// export is checked on the written text and by reading it back.
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class DxfTests
{
    private static string Dxf(string header, string tables, string blocks, string entities) =>
        $"0\nSECTION\n2\nHEADER\n{header}0\nENDSEC\n0\nSECTION\n2\nTABLES\n{tables}0\nENDSEC\n" +
        $"0\nSECTION\n2\nBLOCKS\n{blocks}0\nENDSEC\n0\nSECTION\n2\nENTITIES\n{entities}0\nENDSEC\n0\nEOF\n";

    private static string Pairs(params object[] items)
    {
        var s = "";
        for (var i = 0; i < items.Length; i += 2) s += $"{items[i]}\n{items[i + 1]}\n";
        return s;
    }

    private static Drawing Read(string entities, string blocks = "", string tables = "", string header = "") =>
        DxfReader.Read(Dxf(header, tables, blocks, entities)).Drawing;

    [Fact]
    public void LineArcCircleAndPointAreRead()
    {
        var d = Read(Pairs(0, "LINE", 8, "0", 10, 1, 20, 2, 30, 0, 11, 4, 21, 6, 31, 0)
                     + Pairs(0, "CIRCLE", 8, "0", 10, 5, 20, 5, 30, 0, 40, 2.5)
                     + Pairs(0, "ARC", 8, "0", 10, 0, 20, 0, 30, 0, 40, 3, 50, 270, 51, 90)
                     + Pairs(0, "POINT", 8, "0", 10, 7, 20, 8, 30, 0));
        var e = d.AllEntities.ToList();
        Assert.Equal(4, e.Count);
        Assert.Equal(new Point3(4, 6, 0), ((LineEntity)e[0]).Points[1]);
        Assert.Equal(5, ((CircleEntity)e[1]).Diameter);
        var arc = (ArcEntity)e[2];
        Assert.Equal((270, 180), (arc.Start, arc.Sweep)); // wraps through 0 degrees
        Assert.Equal(new Point3(7, 8, 0), ((PointListEntity)e[3]).Points[0]);
    }

    [Fact]
    public void PolylineBulgeBecomesArcSegment()
    {
        var d = Read(Pairs(0, "LWPOLYLINE", 8, "0", 90, 3, 70, 1, 10, 0, 20, 0, 42, 1, 10, 10, 20, 0, 10, 10, 20, 10)
                     + Pairs(0, "POLYLINE", 8, "0", 66, 1, 70, 0)
                     + Pairs(0, "VERTEX", 8, "0", 10, 0, 20, 0, 30, 0, 42, 0.5)
                     + Pairs(0, "VERTEX", 8, "0", 10, 4, 20, 0, 30, 0)
                     + Pairs(0, "SEQEND", 8, "0"));
        var light = (PolylineEntity)d.AllEntities.First();
        Assert.True(light.Shape.Closed);
        Assert.Equal(3, light.Shape.Points.Count);
        Assert.True(light.Shape.GetSegment(0).IsArc);
        Assert.Equal(1, light.Shape.Points[0].Bulge);
        var heavy = (PolylineEntity)d.AllEntities.Last();
        Assert.False(heavy.Shape.Closed);
        Assert.Equal(0.5, heavy.Shape.Points[0].Bulge);
    }

    [Fact]
    public void RotatedBlockInsertionShowsBlockRotated()
    {
        var block = Pairs(0, "BLOCK", 8, "0", 2, "B", 10, 0, 20, 0, 30, 0)
                    + Pairs(0, "LINE", 8, "0", 10, 0, 20, 0, 30, 0, 11, 2, 21, 0, 31, 0)
                    + Pairs(0, "ENDBLK", 8, "0");
        var d = Read(Pairs(0, "INSERT", 8, "L1", 2, "B", 10, 10, 20, 0, 30, 0, 50, 90), block);
        var line = (LineEntity)d.AllEntities.Single();
        Assert.Equal(10, line.Points[1].X, 9);
        Assert.Equal(2, line.Points[1].Y, 9);
        Assert.Equal("L1", d.Layers.Single(l => l.Entities.Count == 1).Name); // layer 0 inherits the INSERT layer
    }

    [Fact]
    public void NestedBlocksAndScaleAreExpanded()
    {
        var blocks = Pairs(0, "BLOCK", 2, "INNER", 10, 0, 20, 0, 30, 0)
                     + Pairs(0, "CIRCLE", 8, "0", 10, 1, 20, 0, 30, 0, 40, 1)
                     + Pairs(0, "ENDBLK", 8, "0")
                     + Pairs(0, "BLOCK", 2, "OUTER", 10, 0, 20, 0, 30, 0)
                     + Pairs(0, "INSERT", 8, "0", 2, "INNER", 10, 5, 20, 0, 30, 0)
                     + Pairs(0, "ENDBLK", 8, "0");
        var d = Read(Pairs(0, "INSERT", 8, "0", 2, "OUTER", 10, 0, 20, 0, 30, 0, 41, 2, 42, 2, 43, 2), blocks);
        var circle = (CircleEntity)d.AllEntities.Single();
        Assert.Equal(12, circle.Center.X, 9); // (5 + 1) * 2
        Assert.Equal(4, circle.Diameter, 9);
    }

    [Fact]
    public void UnsupportedEntitiesAreSkippedAndCounted()
    {
        var import = DxfReader.Read(Dxf("", "", "", Pairs(0, "3DFACE", 8, "0") + Pairs(0, "HATCH", 8, "0") + Pairs(0, "HATCH", 8, "0")
                                                    + Pairs(0, "LINE", 8, "0", 10, 0, 20, 0, 30, 0, 11, 1, 21, 1, 31, 0)));
        Assert.Equal(3, import.Skipped);
        Assert.Contains("HATCH (2)", import.Message);
        Assert.Contains("3DFACE (1)", import.Message);
        Assert.Single(import.Drawing.AllEntities);
    }

    [Fact]
    public void LayersKeepNameColourAndUnitsAreRead()
    {
        var tables = Pairs(0, "TABLE", 2, "LAYER", 70, 2)
                     + Pairs(0, "LAYER", 2, "CUT", 70, 0, 62, 1, 6, "CONTINUOUS")
                     + Pairs(0, "LAYER", 2, "HIDDEN", 70, 0, 62, -5, 6, "CONTINUOUS") + Pairs(0, "ENDTAB", 8, 0);
        var import = DxfReader.Read(Dxf(Pairs(9, "$INSUNITS", 70, 1), tables, "", ""));
        Assert.Equal(Units.Inch, import.Units);
        Assert.Equal(new[] { "CUT", "HIDDEN" }, import.Drawing.Layers.Select(l => l.Name));
        Assert.Equal(new Rgb(255, 0, 0), import.Drawing.Layers[0].Color);
        Assert.False(import.Drawing.Layers[1].Visible);
        Assert.Equal(new Rgb(0, 0, 255), import.Drawing.Layers[1].Color);
    }

    [Fact]
    public void TextAndMultilineTextAreRead()
    {
        var d = Read(Pairs(0, "TEXT", 8, "0", 10, 1, 20, 2, 30, 0, 40, 5, 1, "Hello", 50, 90)
                     + Pairs(0, "MTEXT", 8, "0", 10, 0, 20, 0, 30, 0, 40, 4, 71, 5, 1, "{\\fArial|b0;One}\\PTwo"));
        var text = (TextEntity)d.AllEntities.First();
        Assert.Equal(("Hello", 5), (text.Text, text.Height));
        var rotated = text.Transform.Transform(new Point3(2, 2, 0)); // rotated 90 degrees about the location (1, 2)
        Assert.Equal(1, rotated.X, 9);
        Assert.Equal(3, rotated.Y, 9);
        var mtext = (TextEntity)d.AllEntities.Last();
        Assert.Equal("One\nTwo", mtext.Text);
        Assert.Equal((HorizontalAlign.Center, VerticalAlign.Center), (mtext.HorizontalAlignment, mtext.VerticalAlignment));
    }

    [Fact]
    public void SplineIsReadWithKnotsAndWeights()
    {
        var d = Read(Pairs(0, "SPLINE", 8, "0", 70, 8, 71, 2, 72, 6, 73, 3, 40, 0, 40, 0, 40, 0, 40, 1, 40, 1, 40, 1)
                     + Pairs(10, 0, 20, 0, 30, 0, 10, 1, 20, 2, 30, 0, 10, 2, 20, 0, 30, 0));
        var s = (SplineEntity)d.AllEntities.Single();
        Assert.Equal(2, s.Degree);
        Assert.Equal(3, s.ControlPoints.Count);
        Assert.Equal(6, s.Knots.Count);
        var flat = s.Flatten(0.001);
        Assert.Equal(new Point3(0, 0, 0), flat[0]);
        Assert.Equal(2, flat[^1].X, 6);
        Assert.Equal(1, flat.Max(p => p.Y), 2); // a quadratic Bezier peaks at half the control height
    }

    [Fact]
    public void ExportKeepsLayersAndColoursAndConvertsEntities()
    {
        var d = new Drawing("t");
        d.Layers[0].Name = "Cut";
        d.Layers[0].Color = new Rgb(255, 0, 0);
        var hidden = d.AddLayer("Hidden");
        hidden.Visible = false;
        d.AddEntity(new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 10, Height = 5 }, d.Layers[0]);
        d.AddEntity(new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 4 }, d.Layers[0]);
        d.AddEntity(new TextEntity { Text = "Hi", Height = 3, Location = new Point3(1, 1, 0) }, d.Layers[0]);
        d.AddEntity(new CircleEntity { Center = new Point3(50, 50, 0), Diameter = 1 }, hidden);
        var export = DxfWriter.Write(d);

        Assert.Contains("AC1009", export);
        var back = DxfReader.Read(export).Drawing;
        Assert.Equal(new[] { "Cut" }, back.Layers.Select(l => l.Name)); // hidden layers are not exported
        Assert.Equal(new Rgb(255, 0, 0), back.Layers[0].Color);
        var types = back.AllEntities.Select(e => e.TypeName).ToList();
        Assert.Equal(new[] { "Polyline", "Circle", "Text" }, types);
        var rectangle = (PolylineEntity)back.AllEntities.First();
        Assert.True(rectangle.Shape.Closed);
        Assert.Equal(4, rectangle.Shape.Points.Count);
    }

    [Fact]
    public void ExportKeepsArcBulgesAndWritesRotatedTextAsPolylines()
    {
        var d = new Drawing("t");
        var pl = d.AddEntity(new PolylineEntity());
        pl.Shape.Points.Add(new PolyPoint(0, 0, 0, 0.5));
        pl.Shape.Points.Add(new PolyPoint(4, 0, 0));
        d.AddEntity(new ArcEntity { Center = new Point3(0, 0, 0), Radius = 2, Start = 10, Sweep = 80 });
        var rotated = d.AddEntity(new TextEntity { Text = "R", Height = 3 });
        rotated.Transform = Matrix4.RotationZ(30);
        var export = DxfWriter.Write(d);
        var back = DxfReader.Read(export).Drawing;
        var entities = back.AllEntities.ToList();
        Assert.Equal(0.5, ((PolylineEntity)entities[0]).Shape.Points[0].Bulge, 12);
        var arc = (ArcEntity)entities[1];
        Assert.Equal((10, 80), (arc.Start, arc.Sweep));
        Assert.All(entities.Skip(2), e => Assert.IsType<PolylineEntity>(e)); // the glyphs of "R"
        Assert.True(entities.Count > 2);
    }

    [Fact]
    public void ExportOfTransformedCircleScalesOrFlattens()
    {
        var d = new Drawing("t");
        var similar = d.AddEntity(new CircleEntity { Center = new Point3(1, 0, 0), Diameter = 2 });
        similar.Transform = Matrix4.Translation(10, 0, 0) * Matrix4.Scale(2, 2, 1);
        var stretched = d.AddEntity(new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 2 });
        stretched.Transform = Matrix4.Scale(3, 1, 1);
        var back = DxfReader.Read(DxfWriter.Write(d)).Drawing;
        var circle = (CircleEntity)back.AllEntities.First();
        Assert.Equal((12, 4), (circle.Center.X, circle.Diameter));
        var ellipse = (PolylineEntity)back.AllEntities.Last();
        Assert.Equal(6, ellipse.Shape.Extents().Width, 1);
    }

    [Fact]
    public void SplineSurvivesDrawingFileRoundTrip()
    {
        var d = new Drawing("t");
        var s = d.AddEntity(new SplineEntity { Degree = 2 });
        s.ControlPoints.AddRange(new[] { new Point3(0, 0, 0), new Point3(1, 2, 0), new Point3(2, 0, 0) });
        s.Knots.AddRange(new double[] { 0, 0, 0, 1, 1, 1 });
        var back = (SplineEntity)DrawingFile.FromJson(DrawingFile.ToJson(d)).AllEntities.Single();
        Assert.Equal(2, back.Degree);
        Assert.Equal(6, back.Knots.Count);
    }

    [Fact]
    public void AciTableMatchesStandardColours()
    {
        Assert.Equal(new Rgb(255, 255, 0), AciColors.ToRgb(2));
        Assert.Equal(new Rgb(255, 127, 127), AciColors.ToRgb(11));
        Assert.Equal(new Rgb(204, 0, 0), AciColors.ToRgb(12));
        Assert.Equal(new Rgb(255, 63, 0), AciColors.ToRgb(20));
        Assert.Equal(3, AciColors.Nearest(new Rgb(0, 255, 0)));
    }
}
