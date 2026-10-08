// WHAT: Tests of the surface commands, derived from the acceptance criteria of cad-surface-bitmap.md.
// HOW: A Workspace with small shapes and meshes; results are read back from the drawing.
using System.IO;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using SkiaSharp;
using Xunit;

namespace CutSense.Tests;

public class SurfaceEditTests
{
    private static Workspace Ws() => new();

    private static SurfaceEntity Surface(Workspace ws) => ws.Drawing.AllEntities.OfType<SurfaceEntity>().Last();

    private static SurfaceEntity Add(Workspace ws, SurfaceEntity s) => ws.Drawing.AddEntity(s);

    private static SurfaceEntity Block(double x0, double x1, double z0, double z1, double w = 4)
    {
        var s = new SurfaceEdit_Block().Make(x0, x1, z0, z1, w);
        return s;
    }

    private sealed class SurfaceEdit_Block
    {
        public SurfaceEntity Make(double x0, double x1, double z0, double z1, double w)
        {
            var s = new SurfaceEntity();
            Point3 P(double x, double y, double z) => new(x, y, z);
            Point3[] lo = { P(x0, -w, z0), P(x1, -w, z0), P(x1, w, z0), P(x0, w, z0) }, hi = { P(x0, -w, z1), P(x1, -w, z1), P(x1, w, z1), P(x0, w, z1) };
            s.AddTriangle(hi[0], hi[1], hi[2]); s.AddTriangle(hi[0], hi[2], hi[3]);
            s.AddTriangle(lo[0], lo[2], lo[1]); s.AddTriangle(lo[0], lo[3], lo[2]);
            for (var i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                s.AddTriangle(lo[i], lo[j], hi[j]); s.AddTriangle(lo[i], hi[j], hi[i]);
            }
            return s;
        }
    }

    [Fact]
    public void Extrude_Circle_Height10_30Steps_Gives30SideFaces()
    {
        var ws = Ws();
        var c = ws.Drawing.AddEntity(new CircleEntity { Diameter = 10 });
        Assert.Equal(60, SurfaceEdit.Extrude(ws, new[] { c }, 10, 30)); // two triangles per side face
        var s = Surface(ws);
        Assert.Equal(10, s.Vertices.Max(v => v.Z) - s.Vertices.Min(v => v.Z), 6);
    }

    [Fact]
    public void ExtrudeSolid_IsWatertight()
    {
        var ws = Ws();
        var c = ws.Drawing.AddEntity(new CircleEntity { Diameter = 10 });
        SurfaceEdit.ExtrudeSolid(ws, new[] { c }, 5, 0.01);
        var s = Surface(ws);
        var edges = new Dictionary<(int, int), int>();
        for (var i = 0; i < s.Faces.Count; i += 3)
            for (var k = 0; k < 3; k++)
            {
                int a = s.Faces[i + k], b = s.Faces[i + (k + 1) % 3];
                var key = (Math.Min(a, b), Math.Max(a, b));
                edges[key] = edges.GetValueOrDefault(key) + 1;
            }
        Assert.All(edges.Values, n => Assert.Equal(2, n));
    }

    [Fact]
    public void Fill_Rectangle_IsTwoTriangles()
    {
        var ws = Ws();
        var r = ws.Drawing.AddEntity(new RectangleEntity { Width = 10, Height = 5 });
        Assert.Equal(2, SurfaceEdit.Fill(ws, new[] { r }, 0.01));
    }

    [Fact]
    public void InvertFaces_ReversesWinding()
    {
        var ws = Ws();
        var s = Add(ws, Block(0, 10, 0, 5));
        var first = (s.Faces[0], s.Faces[1], s.Faces[2]);
        SurfaceEdit.InvertFaces(ws, new Entity[] { s });
        var inverted = Surface(ws);
        Assert.Equal((first.Item1, first.Item3, first.Item2), (inverted.Faces[0], inverted.Faces[1], inverted.Faces[2]));
    }

    [Fact]
    public void EdgeDetect_Cube_GivesTwelveEdges()
    {
        var ws = Ws();
        var s = Add(ws, Block(0, 4, 0, 4, 2));
        Assert.Equal(12, SurfaceEdit.EdgeDetect(ws, new Entity[] { s }, 30));
    }

    [Fact]
    public void PlaneSlice_CylinderEvery5_GivesClosedCirclesWithSliceZ()
    {
        var ws = Ws();
        var c = ws.Drawing.AddEntity(new CircleEntity { Diameter = 10 });
        SurfaceEdit.ExtrudeSolid(ws, new[] { c }, 20, 0.01);
        var solid = Surface(ws);
        var count = SurfaceEdit.PlaneSlice(ws, new Entity[] { solid }, 2, 5);
        var slices = ws.Drawing.AllEntities.OfType<PolylineEntity>().Where(p => p.Shape.Points.Count > 8).ToList();
        Assert.Equal(5, count);
        Assert.All(slices, p => Assert.True(p.Shape.Closed));
        Assert.Equal(new[] { 0.0, 5, 10, 15, 20 }, slices.Select(p => Math.Round(p.Shape.Points[0].Z, 6)).Order().ToArray());
    }

    [Fact]
    public void Silhouette_Mushroom_StemLevelEqualsCapOutline()
    {
        var ws = Ws();
        var mushroom = new SurfaceEntity();
        foreach (var part in new[] { Block(-2, 2, 0, 5, 2), Block(-10, 10, 5, 8, 10) })
        {
            mushroom.Vertices.AddRange(part.Vertices.Select(v => v));
            var offset = mushroom.Vertices.Count - part.Vertices.Count;
            mushroom.Faces.AddRange(part.Faces.Select(f => f + offset));
        }
        var s = Add(ws, mushroom);
        SurfaceEdit.PlaneSlice(ws, new Entity[] { s }, 2, 2.5);
        var slice = ws.Drawing.AllEntities.OfType<PolylineEntity>().First(p => Math.Abs(p.Shape.Points[0].Z - 2.5) < 1e-6);
        Assert.InRange(slice.Extents().Max.X - slice.Extents().Min.X, 3.9, 4.1); // stem

        SurfaceEdit.Silhouette(ws, new Entity[] { s }, 2.5);
        var outline = ws.Drawing.AllEntities.OfType<PolylineEntity>().Where(p => Math.Abs(p.Shape.Points[0].Z - 2.5) < 1e-6).Last();
        Assert.InRange(outline.Extents().Max.X - outline.Extents().Min.X, 19.9, 20.1); // cap
    }

    [Fact]
    public void ProjectLines_FollowsSlopeAndFallsToMinimumOffSurface()
    {
        var ws = Ws();
        var ramp = new SurfaceEntity();
        ramp.AddTriangle(new Point3(0, 0, 0), new Point3(20, 0, 10), new Point3(20, 20, 10));
        ramp.AddTriangle(new Point3(0, 0, 0), new Point3(20, 20, 10), new Point3(0, 20, 0));
        var s = Add(ws, ramp);
        var line = ws.Drawing.AddEntity(new LineEntity());
        ((LineEntity)line).Points.AddRange(new[] { new Point3(2, 10, 0), new Point3(30, 10, 0) });
        SurfaceEdit.ProjectLines(ws, new Entity[] { s, line }, 1);
        var pl = ws.Drawing.AllEntities.OfType<PolylineEntity>().Single();
        Assert.All(pl.Shape.Points.Where(p => p.X <= 20), p => Assert.Equal(p.X / 2, p.Z, 6));
        Assert.All(pl.Shape.Points.Where(p => p.X > 20.0001), p => Assert.Equal(0, p.Z, 6));
    }

    private static string Gradient()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cutsense-{Guid.NewGuid():N}.png");
        using var bmp = new SKBitmap(64, 48);
        for (var y = 0; y < 48; y++)
            for (var x = 0; x < 64; x++)
            {
                var v = (byte)(x * 255 / 63);
                bmp.SetPixel(x, y, new SKColor(v, v, v));
            }
        using var data = SKImage.FromBitmap(bmp).Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    [Fact]
    public void SurfaceFromBitmap_Gradient_RampsFromMinToMax()
    {
        var ws = Ws();
        SurfaceEdit.SurfaceFromBitmap(ws, Gradient(), 60, 0, 0, -5, 0, false);
        var s = Surface(ws);
        Assert.Equal(-5, s.Vertices.Where(v => v.X < 1e-9).Min(v => v.Z), 3);
        Assert.Equal(0, s.Vertices.Where(v => v.X > 60 - 1e-9).Max(v => v.Z), 3);
        Assert.Equal(45, s.Vertices.Max(v => v.Y), 6); // aspect ratio 4:3 kept
    }

    [Fact]
    public void Heightmap_120x90_YStep075_Gives120ScanLinesWithinZRange()
    {
        var ws = Ws();
        var mop = SurfaceEdit.Heightmap(ws, Gradient(), 120, 0, 0, 0.75, -10, 0, false);
        var line = ws.Drawing.AllEntities.OfType<PolylineEntity>().Single();
        Assert.Equal(MopType.Engrave, mop.Type);
        Assert.Equal(120, line.Shape.Points.Select(p => Math.Round(p.Y, 6)).Distinct().Count());
        Assert.All(line.Shape.Points, p => Assert.InRange(p.Z, -10 - 1e-9, 1e-9));
    }
}
