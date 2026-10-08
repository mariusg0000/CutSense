// WHAT: Reads triangle meshes (STL binary/ASCII, 3DS, RAW/text with nine numbers per line) into surface
// entities and writes binary STL (io-formats.md, cad-surface-bitmap.md).
// HOW: Every reader returns one SurfaceEntity per mesh; the format is chosen by file extension, except STL
// where binary vs ASCII is told by the file size matching the binary triangle count. 3DS object matrices
// are ignored (vertices are taken as stored). Unreadable files raise FileFormatException naming the file.
using System.Globalization;
using System.IO;
using CutSense.Core.Model;
using CutSense.Core.Geometry;

namespace CutSense.Core.Io;

public static class MeshFiles
{
    public static readonly string[] Extensions = { ".stl", ".3ds", ".raw", ".stp", ".step" };

    public static bool IsMesh(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Surfaces of a mesh file; `warnings` receives skipped-line messages of text files. STEP files use the
    /// chord deviation `stepResolution` in `inch` or millimetre units.</summary>
    public static List<SurfaceEntity> Read(string path, List<string>? warnings = null, double stepResolution = 0.05, bool inch = false)
    {
        var bytes = File.ReadAllBytes(path);
        try
        {
            var list = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".stl" => new List<SurfaceEntity> { ReadStl(bytes) },
                ".3ds" => Read3ds(bytes),
                ".stp" or ".step" => StepFiles.Read(path, stepResolution, inch, warnings),
                _ => new List<SurfaceEntity> { ReadText(File.ReadAllLines(path), warnings) },
            };
            return list.Where(s => s.TriangleCount > 0).ToList();
        }
        catch (Exception ex) when (ex is not FileFormatException)
        {
            throw new FileFormatException($"{Path.GetFileName(path)}: {ex.Message}");
        }
    }

    /// <summary>Text file: one triangle per line, nine numbers (X Y Z of three vertices).</summary>
    public static SurfaceEntity ReadText(IEnumerable<string> lines, List<string>? warnings = null)
    {
        var s = new SurfaceEntity();
        var n = 0;
        foreach (var line in lines)
        {
            n++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var v = new double[9];
            if (parts.Length != 9 || parts.Select((p, i) => double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])).Any(ok => !ok))
            {
                warnings?.Add($"Line {n} skipped: nine numbers expected.");
                continue;
            }
            s.AddTriangle(new Point3(v[0], v[1], v[2]), new Point3(v[3], v[4], v[5]), new Point3(v[6], v[7], v[8]));
        }
        return s;
    }

    public static SurfaceEntity ReadStl(byte[] bytes)
    {
        if (bytes.Length >= 84 && 84 + 50L * BitConverter.ToUInt32(bytes, 80) == bytes.Length) return ReadBinaryStl(bytes);
        var s = new SurfaceEntity();
        var tri = new List<Point3>(3);
        foreach (var raw in System.Text.Encoding.ASCII.GetString(bytes).Split('\n'))
        {
            var p = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 4 || p[0] != "vertex") continue;
            tri.Add(new Point3(Num(p[1]), Num(p[2]), Num(p[3])));
            if (tri.Count < 3) continue;
            s.AddTriangle(tri[0], tri[1], tri[2]);
            tri.Clear();
        }
        if (s.TriangleCount == 0) throw new FileFormatException("no triangles found.");
        return s;
    }

    private static double Num(string t) => double.Parse(t, CultureInfo.InvariantCulture);

    private static SurfaceEntity ReadBinaryStl(byte[] b)
    {
        var s = new SurfaceEntity();
        var count = (int)BitConverter.ToUInt32(b, 80);
        for (var i = 0; i < count; i++)
        {
            var at = 84 + i * 50 + 12;
            Point3 V(int k) => new(BitConverter.ToSingle(b, at + k * 12), BitConverter.ToSingle(b, at + k * 12 + 4), BitConverter.ToSingle(b, at + k * 12 + 8));
            s.AddTriangle(V(0), V(1), V(2));
        }
        return s;
    }

    /// <summary>3DS: every triangle-mesh object (chunk 0x4100) becomes one surface.</summary>
    public static List<SurfaceEntity> Read3ds(byte[] b)
    {
        if (b.Length < 6 || BitConverter.ToUInt16(b, 0) != 0x4D4D) throw new FileFormatException("not a 3DS file.");
        var result = new List<SurfaceEntity>();
        Walk(b, 6, b.Length, result, null);
        return result;
    }

    private static void Walk(byte[] b, int at, int end, List<SurfaceEntity> result, SurfaceEntity? mesh)
    {
        while (at + 6 <= end)
        {
            var id = BitConverter.ToUInt16(b, at);
            var len = (int)BitConverter.ToUInt32(b, at + 2);
            if (len < 6 || at + len > end) break;
            var body = at + 6;
            switch (id)
            {
                case 0x3D3D:
                    Walk(b, body, at + len, result, null);
                    break;
                case 0x4000: // object: zero-terminated name, then sub-chunks
                    while (body < at + len && b[body] != 0) body++;
                    Walk(b, body + 1, at + len, result, null);
                    break;
                case 0x4100:
                    var m = new SurfaceEntity();
                    Walk(b, body, at + len, result, m);
                    result.Add(m);
                    break;
                case 0x4110 when mesh != null:
                    var n = BitConverter.ToUInt16(b, body);
                    for (var i = 0; i < n; i++)
                    {
                        var p = body + 2 + i * 12;
                        mesh.Vertices.Add(new Point3(BitConverter.ToSingle(b, p), BitConverter.ToSingle(b, p + 4), BitConverter.ToSingle(b, p + 8)));
                    }
                    break;
                case 0x4120 when mesh != null:
                    var f = BitConverter.ToUInt16(b, body);
                    for (var i = 0; i < f; i++)
                        for (var k = 0; k < 3; k++) mesh.Faces.Add(BitConverter.ToUInt16(b, body + 2 + i * 8 + k * 2));
                    break;
            }
            at += len;
        }
    }

    /// <summary>Binary STL of all surfaces with their transforms applied.</summary>
    public static void WriteStl(string path, IEnumerable<SurfaceEntity> surfaces)
    {
        var tris = new List<(Point3, Point3, Point3)>();
        foreach (var s in surfaces)
            for (var i = 0; i + 2 < s.Faces.Count; i += 3)
                tris.Add((s.Transform.Transform(s.Vertices[s.Faces[i]]), s.Transform.Transform(s.Vertices[s.Faces[i + 1]]), s.Transform.Transform(s.Vertices[s.Faces[i + 2]])));
        using var w = new BinaryWriter(File.Create(path));
        w.Write(new byte[80]);
        w.Write((uint)tris.Count);
        foreach (var (a, c, d) in tris)
        {
            var n = Normal(a, c, d);
            foreach (var v in new[] { n, a, c, d })
            {
                w.Write((float)v.X); w.Write((float)v.Y); w.Write((float)v.Z);
            }
            w.Write((ushort)0);
        }
    }

    public static Point3 Normal(Point3 a, Point3 b, Point3 c)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
        var l = Math.Sqrt(x * x + y * y + z * z);
        return l == 0 ? new Point3(0, 0, 0) : new Point3(x / l, y / l, z / l);
    }
}
