using System.IO;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class MeshTests
{
    private static SurfaceEntity Tetra()
    {
        var s = new SurfaceEntity();
        Point3 a = new(0, 0, 0), b = new(10, 0, 0), c = new(0, 10, 0), d = new(0, 0, 10);
        s.AddTriangle(a, c, b); s.AddTriangle(a, b, d); s.AddTriangle(b, c, d); s.AddTriangle(c, a, d);
        return s;
    }

    private static string Temp(string ext) => Path.Combine(Path.GetTempPath(), $"cutsense-{Guid.NewGuid():N}{ext}");

    [Fact]
    public void BinaryAndAsciiStlGiveTheSameSurface()
    {
        var bin = Temp(".stl");
        MeshFiles.WriteStl(bin, new[] { Tetra() });
        var ascii = Temp(".stl");
        var lines = new List<string> { "solid t" };
        var t = Tetra();
        for (var i = 0; i < t.Faces.Count; i += 3)
        {
            lines.Add("facet normal 0 0 0\nouter loop");
            for (var k = 0; k < 3; k++) { var v = t.Vertices[t.Faces[i + k]]; lines.Add($"vertex {v.X} {v.Y} {v.Z}"); }
            lines.Add("endloop\nendfacet");
        }
        lines.Add("endsolid");
        File.WriteAllLines(ascii, lines);
        var a = MeshFiles.Read(bin).Single();
        var b = MeshFiles.Read(ascii).Single();
        Assert.Equal(4, a.TriangleCount);
        Assert.Equal(a.Vertices, b.Vertices);
    }

    [Fact]
    public void TextFileAddsOneTrianglePerLineAndSkipsBadLines()
    {
        var warnings = new List<string>();
        var s = MeshFiles.ReadText(new[] { "0 0 0 0 20 0 30 0 0", "1 2 3", "" }, warnings);
        Assert.Equal(1, s.TriangleCount);
        Assert.Equal(new Point3(0, 20, 0), s.Vertices[1]);
        Assert.Equal(new Point3(30, 0, 0), s.Vertices[2]);
        Assert.Single(warnings);
    }

    [Fact]
    public void ThreeDsWithTwoObjectsGivesTwoSurfaces()
    {
        static byte[] Chunk(ushort id, params byte[][] parts)
        {
            var body = parts.SelectMany(p => p).ToArray();
            return BitConverter.GetBytes(id).Concat(BitConverter.GetBytes((uint)(body.Length + 6))).Concat(body).ToArray();
        }
        byte[] Obj(string name)
        {
            var verts = BitConverter.GetBytes((ushort)3).Concat(new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 }.SelectMany(BitConverter.GetBytes)).ToArray();
            var faces = BitConverter.GetBytes((ushort)1).Concat(new ushort[] { 0, 1, 2, 0 }.SelectMany(BitConverter.GetBytes)).ToArray();
            return Chunk(0x4000, System.Text.Encoding.ASCII.GetBytes(name + "\0"), Chunk(0x4100, Chunk(0x4110, verts), Chunk(0x4120, faces)));
        }
        var file = Chunk(0x4D4D, Chunk(0x3D3D, Obj("a"), Obj("b")));
        var path = Temp(".3ds");
        File.WriteAllBytes(path, file);
        var list = MeshFiles.Read(path);
        Assert.Equal(2, list.Count);
        Assert.All(list, s => Assert.Equal(1, s.TriangleCount));
    }

    [Fact]
    public void SurfaceSurvivesSaveAndLoad()
    {
        var d = new Drawing("m");
        d.ActiveLayer.Entities.Add(Tetra());
        var path = Temp(".cts");
        DrawingFile.Save(d, path);
        var loaded = DrawingFile.Load(path);
        var s = Assert.IsType<SurfaceEntity>(loaded.AllEntities.Single());
        Assert.Equal(4, s.TriangleCount);
    }
}
