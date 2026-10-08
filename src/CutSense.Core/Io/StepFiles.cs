// WHAT: Reads STEP (.stp/.step) B-rep models into triangle surfaces, one SurfaceEntity per shell (io-formats.md).
// HOW: Pure C# subset parser: entities become name+argument trees; each ADVANCED_FACE on a plane, cylinder or
// cone is triangulated in its (u,v) parameter space (ear clipping with hole bridges) and lifted back to 3D, so
// triangles keep the exact edge points. Circle edges are sampled to the chord deviation `resolution`. Lengths are
// converted from the file unit to the target unit. Other surface types, assemblies' placements and wire
// geometry are not read; skipped faces are reported through `warnings`.
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Io;

public static class StepFiles
{
    private readonly record struct Ref(int Id);
    private sealed record Ent(string Name, List<object?> Args);
    private readonly record struct Frame(Point3 C, Point3 N, Point3 X, Point3 Y);

    /// <summary>Surfaces of a STEP file in `inch` or millimetre units; `resolution` is the chord deviation in those units.</summary>
    public static List<SurfaceEntity> Read(string path, double resolution, bool inch, List<string>? warnings = null)
    {
        var text = File.ReadAllText(path, Encoding.Latin1);
        var scale = LengthInMm(text) / (inch ? 25.4 : 1);
        var model = new Model(Parse(text), scale, resolution);
        var surfaces = new List<SurfaceEntity>();
        foreach (var shell in model.Ents.Values.Where(e => e.Name is "CLOSED_SHELL" or "OPEN_SHELL"))
        {
            var s = new SurfaceEntity();
            foreach (var f in (List<object?>)shell.Args[1]!) model.AddFace(s, (Ref)f!);
            if (s.TriangleCount > 0) surfaces.Add(s);
        }
        if (warnings is not null)
            foreach (var (type, n) in model.Skipped) warnings.Add($"{n} face(s) on {type} surfaces are not supported and were skipped.");
        return surfaces;
    }

    private static double LengthInMm(string text)
    {
        if (Regex.IsMatch(text, @"CONVERSION_BASED_UNIT\s*\(\s*'INCH'", RegexOptions.IgnoreCase)) return 25.4;
        var m = Regex.Match(text, @"SI_UNIT\s*\(\s*(?:\.(\w+)\.|\*)\s*,\s*\.METRE\.\s*\)");
        if (!m.Success) return 1;
        return m.Groups[1].Value switch { "MILLI" => 1, "CENTI" => 10, "" => 1000, "KILO" => 1e6, "MICRO" => 1e-3, _ => 1 };
    }

    private static Dictionary<int, Ent> Parse(string text)
    {
        var ents = new Dictionary<int, Ent>();
        var data = Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline);
        foreach (var st in Statements(data))
        {
            var m = Regex.Match(st, @"^\s*#(\d+)\s*=\s*([A-Za-z_0-9]*)\s*(?=\()");
            if (!m.Success) continue;
            var i = m.Length;
            var args = (List<object?>)Value(st, ref i)!;
            ents[int.Parse(m.Groups[1].Value)] = new Ent(m.Groups[2].Value, args);
        }
        return ents;
    }

    private static IEnumerable<string> Statements(string data)
    {
        var sb = new StringBuilder();
        var quoted = false;
        foreach (var ch in data)
        {
            if (ch == '\'') quoted = !quoted;
            if (ch == ';' && !quoted) { yield return sb.ToString(); sb.Clear(); }
            else sb.Append(ch);
        }
    }

    private static object? Value(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        var c = s[i];
        if (c == '(')
        {
            i++;
            var list = new List<object?>();
            while (true)
            {
                while (char.IsWhiteSpace(s[i]) || s[i] == ',') i++;
                if (s[i] == ')') { i++; return list; }
                list.Add(Value(s, ref i));
            }
        }
        if (c == '#') { var st = ++i; while (char.IsDigit(s[i])) i++; return new Ref(int.Parse(s[st..i])); }
        if (c == '\'') { var st = ++i; while (i < s.Length && !(s[i] == '\'' && (i + 1 >= s.Length || s[i + 1] != '\''))) i += s[i] == '\'' ? 2 : 1; return s[st..i++]; }
        if (c == '.') { var st = ++i; while (s[i] != '.') i++; return s[st..i++]; }
        if (c is '$' or '*') { i++; return null; }
        if (char.IsLetter(c))
        {
            var st = i;
            while (char.IsLetterOrDigit(s[i]) || s[i] == '_') i++;
            var name = s[st..i];
            while (char.IsWhiteSpace(s[i])) i++;
            return new Ent(name, (List<object?>)Value(s, ref i)!);
        }
        var n0 = i;
        while (i < s.Length && s[i] is not (',' or ')') && !char.IsWhiteSpace(s[i])) i++;
        return double.Parse(s[n0..i], NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private sealed class Model(Dictionary<int, Ent> ents, double scale, double resolution)
    {
        public Dictionary<int, Ent> Ents => ents;
        public Dictionary<string, int> Skipped { get; } = new();

        private Ent E(object? r) => ents[((Ref)r!).Id];

        private static Point3 Vec(object? list)
        {
            var v = ((List<object?>)list!).Select(o => (double)o!).ToArray();
            return new Point3(v[0], v[1], v[2]);
        }

        private Point3 Pt(object? r) => Vec(E(r).Args[1]) * scale;

        private static double Dot(Point3 a, Point3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        private static Point3 Cross(Point3 a, Point3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        private static Point3 Unit(Point3 a) => a * (1 / Math.Sqrt(Dot(a, a)));

        private Frame Place(object? r)
        {
            var e = E(r);
            var c = Pt(e.Args[1]);
            var n = e.Args[2] is null ? new Point3(0, 0, 1) : Unit(Vec(E(e.Args[2]).Args[1]));
            var x = e.Args[3] is null ? (Math.Abs(n.Z) < 0.9 ? Cross(new Point3(0, 0, 1), n) : new Point3(1, 0, 0)) : Vec(E(e.Args[3]).Args[1]);
            x = Unit(x - n * Dot(x, n));
            return new Frame(c, n, x, Cross(n, x));
        }

        private double Step(double radius) =>
            radius <= resolution ? Math.PI / 2 : Math.Min(Math.PI / 2, 2 * Math.Acos(1 - resolution / radius));

        /// <summary>Points of an edge in its own v1 to v2 direction.</summary>
        private List<Point3> EdgePoints(Ent edge)
        {
            var p1 = Pt(E(edge.Args[1]).Args[1]);
            var p2 = Pt(E(edge.Args[2]).Args[1]);
            var curve = E(edge.Args[3]);
            if (curve.Name != "CIRCLE") return new List<Point3> { p1, p2 };
            var f = Place(curve.Args[1]);
            var r = (double)curve.Args[2]! * scale;
            double Angle(Point3 p) => Math.Atan2(Dot(p - f.C, f.Y), Dot(p - f.C, f.X));
            var dir = edge.Args[4] is "T" ? 1 : -1;
            var sweep = p1 == p2 || p1.DistanceTo(p2) < 1e-9 ? 2 * Math.PI : dir * (Angle(p2) - Angle(p1));
            sweep = ((sweep % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
            if (sweep < 1e-12) sweep = 2 * Math.PI;
            var steps = (int)Math.Ceiling(sweep / Step(r));
            var a1 = Angle(p1);
            var pts = new List<Point3> { p1 };
            for (var k = 1; k < steps; k++)
            {
                var a = a1 + dir * k * sweep / steps;
                pts.Add(f.C + f.X * (r * Math.Cos(a)) + f.Y * (r * Math.Sin(a)));
            }
            pts.Add(p2);
            return pts;
        }

        private List<Point3> LoopPoints(object? boundRef)
        {
            var pts = new List<Point3>();
            foreach (var oe in (List<object?>)E(E(boundRef).Args[1]).Args[1]!)
            {
                var o = E(oe);
                var seg = EdgePoints(E(o.Args[3]));
                if (o.Args[4] is not "T") seg.Reverse();
                pts.AddRange(pts.Count > 0 ? seg.Skip(1) : seg);
            }
            if (pts.Count > 1 && pts[0].DistanceTo(pts[^1]) < 1e-9) pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        public void AddFace(SurfaceEntity s, Ref faceRef)
        {
            var face = E(faceRef);
            if (face.Name != "ADVANCED_FACE") return;
            var surf = E(face.Args[2]);
            if (surf.Name is not ("PLANE" or "CYLINDRICAL_SURFACE" or "CONICAL_SURFACE"))
            {
                Skipped[surf.Name] = Skipped.GetValueOrDefault(surf.Name) + 1;
                return;
            }
            var f = Place(surf.Args[1]);
            var radius = surf.Name == "PLANE" ? 0 : (double)surf.Args[2]! * scale;
            var loops = ((List<object?>)face.Args[1]!).Select(LoopPoints).Where(l => l.Count >= 3).ToList();
            if (loops.Count == 0) return;
            var uvs = loops.Select(l => ToUv(l, f, radius)).ToList();
            var outer = Enumerable.Range(0, loops.Count).MaxBy(i => Math.Abs(Area(uvs[i])));
            var flip = Area(uvs[outer]) < 0;
            var ring = Orient(uvs[outer], loops[outer], ccw: true);
            foreach (var h in Enumerable.Range(0, loops.Count).Where(i => i != outer).OrderByDescending(i => uvs[i].Max(p => p.X)))
                Bridge(ring, Orient(uvs[h], loops[h], ccw: false));
            foreach (var (a, b, c) in Triangulate.Ring(ring.Select(p => p.Uv).ToList()))
                Emit(s, ring[a], ring[flip ? c : b], ring[flip ? b : c], f, surf, radius);
        }

        /// <summary>Planar triangles are kept; curved ones are bisected until no edge spans more than one chord step in angle.</summary>
        private void Emit(SurfaceEntity s, (Point3 Uv, Point3 P) a, (Point3 Uv, Point3 P) b, (Point3 Uv, Point3 P) c, Frame f, Ent surf, double radius)
        {
            if (radius > 0)
            {
                var edges = new[] { (a, b), (b, c), (c, a) };
                var (p, q) = edges.MaxBy(e => Math.Abs(e.Item1.Uv.X - e.Item2.Uv.X));
                if (Math.Abs(p.Uv.X - q.Uv.X) > Step(radius) * radius * 1.0001)
                {
                    var uv = (p.Uv + q.Uv) * 0.5;
                    var theta = uv.X / radius;
                    var r = surf.Name == "CYLINDRICAL_SURFACE" ? radius : radius + uv.Y * Math.Tan((double)surf.Args[3]!);
                    var m = (uv, f.C + f.N * uv.Y + (f.X * Math.Cos(theta) + f.Y * Math.Sin(theta)) * r);
                    var o = new[] { a, b, c }.First(v => v.Uv != p.Uv && v.Uv != q.Uv);
                    // edges are in a,b,c cyclic order, so (p,q,o) keeps the winding
                    Emit(s, p, m, o, f, surf, radius);
                    Emit(s, m, q, o, f, surf, radius);
                    return;
                }
            }
            s.AddTriangle(a.P, b.P, c.P);
        }

        /// <summary>Loop points in (u,v); cylinders and cones unwrap the angle so the loop stays continuous.</summary>
        private static List<Point3> ToUv(List<Point3> loop, Frame f, double radius)
        {
            var uv = new List<Point3>();
            var prev = 0.0;
            for (var i = 0; i < loop.Count; i++)
            {
                var d = loop[i] - f.C;
                if (radius == 0) { uv.Add(new Point3(Dot(d, f.X), Dot(d, f.Y), 0)); continue; }
                var a = Math.Atan2(Dot(d, f.Y), Dot(d, f.X));
                if (i > 0) a += 2 * Math.PI * Math.Round((prev - a) / (2 * Math.PI));
                prev = a;
                uv.Add(new Point3(a * radius, Dot(d, f.N), 0));
            }
            return uv;
        }

        private static double Area(List<Point3> p)
        {
            var a = 0.0;
            for (var i = 0; i < p.Count; i++) a += p[i].X * p[(i + 1) % p.Count].Y - p[(i + 1) % p.Count].X * p[i].Y;
            return a / 2;
        }

        private static List<(Point3 Uv, Point3 P)> Orient(List<Point3> uv, List<Point3> pts, bool ccw)
        {
            var l = uv.Select((u, i) => (u, pts[i])).ToList();
            if ((Area(uv) > 0) != ccw) l.Reverse();
            return l;
        }

        /// <summary>Joins `hole` into `ring` through the closest vertex pair whose bridge crosses no edge.</summary>
        private static void Bridge(List<(Point3 Uv, Point3 P)> ring, List<(Point3 Uv, Point3 P)> hole)
        {
            var best = (o: -1, h: -1, d: double.MaxValue);
            for (var o = 0; o < ring.Count; o++)
                for (var h = 0; h < hole.Count; h++)
                {
                    var d = ring[o].Uv.DistanceTo(hole[h].Uv);
                    if (d < best.d && Clear(ring, hole, ring[o].Uv, hole[h].Uv)) best = (o, h, d);
                }
            if (best.o < 0) return;
            var merged = new List<(Point3, Point3)>(ring.Take(best.o + 1));
            for (var k = 0; k <= hole.Count; k++) merged.Add(hole[(best.h + k) % hole.Count]);
            merged.Add(ring[best.o]);
            merged.AddRange(ring.Skip(best.o + 1));
            ring.Clear();
            ring.AddRange(merged);
        }

        private static bool Clear(List<(Point3 Uv, Point3 P)> ring, List<(Point3 Uv, Point3 P)> hole, Point3 a, Point3 b)
        {
            bool Crosses(List<(Point3 Uv, Point3 P)> l)
            {
                for (var i = 0; i < l.Count; i++)
                {
                    var c = l[i].Uv;
                    var d = l[(i + 1) % l.Count].Uv;
                    if (c == a || c == b || d == a || d == b) continue;
                    if (Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0) return true;
                }
                return false;
            }
            return !Crosses(ring) && !Crosses(hole);
        }

        private static double Side(Point3 a, Point3 b, Point3 c) => Math.Sign((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
    }
}
