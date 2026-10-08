// WHAT: Tests for STEP import (io-formats.md): planar faces with holes, cylinders, units, resolution, warnings.
// HOW: STEP text is generated in the test (box/plate from loops of point indices; a hand-written cylinder).
using System.Globalization;
using System.IO;
using System.Text;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class StepFilesTests
{
    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static string Wrap(string units, string body) =>
        $"ISO-10303-21;\nDATA;\n{units}\n{body}\nENDSEC;\nEND-ISO-10303-21;\n";

    private const string Mm = "#900=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.));";
    private const string Inch = "#900=(CONVERSION_BASED_UNIT('INCH',#901)LENGTH_UNIT()NAMED_UNIT(#902));";

    /// <summary>Planar faces; each face is a normal plus loops of point indices (outer CCW seen from the normal).</summary>
    private static string Planar(Point3[] pts, string units, params (Point3 N, int[][] Loops)[] faces)
    {
        var sb = new StringBuilder();
        var id = 1;
        var vert = new Dictionary<int, int>();
        var edge = new Dictionary<(int, int), int>();
        var shell = new List<int>();
        sb.Append("#800=DIRECTION('',(1.,0.,0.));");
        foreach (var face in faces)
        {
            var loopIds = new List<int>();
            foreach (var loop in face.Loops)
            {
                var oes = new List<int>();
                for (var i = 0; i < loop.Length; i++)
                {
                    int a = loop[i], b = loop[(i + 1) % loop.Length];
                    foreach (var p in new[] { a, b })
                        if (!vert.ContainsKey(p))
                        {
                            sb.Append($"#{id}=CARTESIAN_POINT('',({F(pts[p].X)},{F(pts[p].Y)},{F(pts[p].Z)}));#{id + 1}=VERTEX_POINT('',#{id});");
                            vert[p] = id + 1; id += 2;
                        }
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    if (!edge.ContainsKey(key))
                    {
                        sb.Append($"#{id}=EDGE_CURVE('',#{vert[key.Item1]},#{vert[key.Item2]},#800,.T.);");
                        edge[key] = id++;
                    }
                    sb.Append($"#{id}=ORIENTED_EDGE('',*,*,#{edge[key]},{(a < b ? ".T." : ".F.")});");
                    oes.Add(id++);
                }
                sb.Append($"#{id}=EDGE_LOOP('',({string.Join(",", oes.Select(o => "#" + o))}));#{id + 1}=FACE_BOUND('',#{id},.T.);");
                loopIds.Add(id + 1); id += 2;
            }
            var o = pts[face.Loops[0][0]];
            sb.Append($"#{id}=CARTESIAN_POINT('',({F(o.X)},{F(o.Y)},{F(o.Z)}));#{id + 1}=DIRECTION('',({F(face.N.X)},{F(face.N.Y)},{F(face.N.Z)}));");
            sb.Append($"#{id + 2}=AXIS2_PLACEMENT_3D('',#{id},#{id + 1},$);#{id + 3}=PLANE('',#{id + 2});");
            sb.Append($"#{id + 4}=ADVANCED_FACE('',({string.Join(",", loopIds.Select(l => "#" + l))}),#{id + 3},.T.);");
            shell.Add(id + 4); id += 5;
        }
        sb.Append($"#{id}=CLOSED_SHELL('',({string.Join(",", shell.Select(s => "#" + s))}));");
        return Wrap(units, sb.ToString());
    }

    private static string Box(double s, string units)
    {
        var p = new[] { new Point3(0, 0, 0), new Point3(s, 0, 0), new Point3(s, s, 0), new Point3(0, s, 0),
                        new Point3(0, 0, s), new Point3(s, 0, s), new Point3(s, s, s), new Point3(0, s, s) };
        return Planar(p, units,
            (new Point3(0, 0, -1), new[] { new[] { 0, 3, 2, 1 } }), (new Point3(0, 0, 1), new[] { new[] { 4, 5, 6, 7 } }),
            (new Point3(0, -1, 0), new[] { new[] { 0, 1, 5, 4 } }), (new Point3(1, 0, 0), new[] { new[] { 1, 2, 6, 5 } }),
            (new Point3(0, 1, 0), new[] { new[] { 2, 3, 7, 6 } }), (new Point3(-1, 0, 0), new[] { new[] { 3, 0, 4, 7 } }));
    }

    private const string Cylinder = Mm + @"
#1=CARTESIAN_POINT('',(0.,0.,0.));#2=CARTESIAN_POINT('',(0.,0.,10.));#3=CARTESIAN_POINT('',(5.,0.,0.));#4=CARTESIAN_POINT('',(5.,0.,10.));
#5=DIRECTION('',(0.,0.,1.));#6=DIRECTION('',(1.,0.,0.));
#7=AXIS2_PLACEMENT_3D('',#1,#5,#6);#8=AXIS2_PLACEMENT_3D('',#2,#5,#6);
#9=CIRCLE('',#7,5.);#10=CIRCLE('',#8,5.);#11=VECTOR('',#5,10.);#12=LINE('',#3,#11);
#13=VERTEX_POINT('',#3);#14=VERTEX_POINT('',#4);
#15=EDGE_CURVE('',#13,#13,#9,.T.);#16=EDGE_CURVE('',#14,#14,#10,.T.);#17=EDGE_CURVE('',#13,#14,#12,.T.);
#18=ORIENTED_EDGE('',*,*,#15,.F.);#19=EDGE_LOOP('',(#18));#20=FACE_BOUND('',#19,.T.);#21=PLANE('',#7);#22=ADVANCED_FACE('',(#20),#21,.T.);
#23=ORIENTED_EDGE('',*,*,#16,.T.);#24=EDGE_LOOP('',(#23));#25=FACE_BOUND('',#24,.T.);#26=PLANE('',#8);#27=ADVANCED_FACE('',(#25),#26,.T.);
#28=ORIENTED_EDGE('',*,*,#15,.T.);#29=ORIENTED_EDGE('',*,*,#17,.T.);#30=ORIENTED_EDGE('',*,*,#16,.F.);#31=ORIENTED_EDGE('',*,*,#17,.F.);
#32=EDGE_LOOP('',(#28,#29,#30,#31));#33=FACE_BOUND('',#32,.T.);#34=CYLINDRICAL_SURFACE('',#7,5.);#35=ADVANCED_FACE('',(#33),#34,.T.);
#36=CLOSED_SHELL('',(#22,#27,#35));
ENDSEC;";

    private static List<SurfaceEntity> ReadText(string text, double res = 0.05, bool inch = false, List<string>? warnings = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"cutsense-{Guid.NewGuid():N}.stp");
        File.WriteAllText(path, text);
        try { return StepFiles.Read(path, res, inch, warnings); }
        finally { File.Delete(path); }
    }

    private static double Volume(SurfaceEntity s)
    {
        var v = 0.0;
        for (var i = 0; i < s.Faces.Count; i += 3)
        {
            Point3 a = s.Vertices[s.Faces[i]], b = s.Vertices[s.Faces[i + 1]], c = s.Vertices[s.Faces[i + 2]];
            v += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6;
        }
        return v;
    }

    [Fact]
    public void Box_gives_twelve_outward_triangles()
    {
        var s = Assert.Single(ReadText(Box(10, Mm)));
        Assert.Equal(12, s.TriangleCount);
        Assert.Equal(1000, Volume(s), 6);
    }

    [Fact]
    public void Inch_file_is_converted_to_target_unit()
    {
        var text = Box(1, Inch + "#901=LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE(25.4),#903);");
        Assert.Equal(25.4 * 25.4 * 25.4, Volume(ReadText(text)[0]), 4);
        Assert.Equal(1, Volume(ReadText(text, inch: true)[0]), 6);
    }

    [Fact]
    public void Plate_with_hole_leaves_the_hole_open()
    {
        var p = new[] { new Point3(0, 0, 0), new Point3(10, 0, 0), new Point3(10, 10, 0), new Point3(0, 10, 0),
                        new Point3(3, 3, 0), new Point3(3, 7, 0), new Point3(7, 7, 0), new Point3(7, 3, 0) };
        var s = ReadText(Planar(p, Mm, (new Point3(0, 0, 1), new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 } })))[0];
        var area = 0.0;
        for (var i = 0; i < s.Faces.Count; i += 3)
        {
            Point3 a = s.Vertices[s.Faces[i]], b = s.Vertices[s.Faces[i + 1]], c = s.Vertices[s.Faces[i + 2]];
            area += ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) / 2;
        }
        Assert.Equal(84, area, 6);
    }

    [Fact]
    public void Cylinder_has_outward_normals_and_volume()
    {
        var s = ReadText(Cylinder)[0];
        Assert.InRange(Volume(s), Math.PI * 25 * 10 * 0.98, Math.PI * 25 * 10);
    }

    [Fact]
    public void Smaller_resolution_gives_more_triangles()
    {
        Assert.True(ReadText(Cylinder, 0.005)[0].TriangleCount > ReadText(Cylinder, 0.5)[0].TriangleCount);
    }

    [Fact]
    public void Unsupported_surface_is_reported()
    {
        var warnings = new List<string>();
        var text = Wrap(Mm, "#1=CLOSED_SHELL('',(#2));#2=ADVANCED_FACE('',(),#3,.T.);#3=SPHERICAL_SURFACE('',#4,1.);");
        Assert.Empty(ReadText(text, warnings: warnings));
        Assert.Contains("SPHERICAL_SURFACE", Assert.Single(warnings));
    }
}
