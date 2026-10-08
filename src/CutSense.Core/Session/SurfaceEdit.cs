// WHAT: Surface creation and editing commands (cad-surface-bitmap.md): Extrude, Extrude Solid, Fill,
// Invert Faces, Edge Detect, Plane Slice, Silhouette, Project Lines, Surface from Bitmap and the Heightmap
// generator. Each command is one undo step and selects what it created.
// HOW: Shapes come flattened in drawing space (transforms applied). Meshes built here share vertices
// (welded by position) so solids are watertight. Surfaces are read with their Transform applied.
// Slices are chained from triangle/plane intersection segments by endpoint position.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using SkiaSharp;

namespace CutSense.Core.Session;

public static class SurfaceEdit
{
    private const double Weld = 1e-6;

    private sealed class MeshBuilder
    {
        public SurfaceEntity Surface { get; } = new();
        private readonly Dictionary<(long, long, long), int> _index = new();

        public int Vertex(Point3 p)
        {
            var key = ((long)Math.Round(p.X / Weld), (long)Math.Round(p.Y / Weld), (long)Math.Round(p.Z / Weld));
            if (_index.TryGetValue(key, out var i)) return i;
            Surface.Vertices.Add(p);
            return _index[key] = Surface.Vertices.Count - 1;
        }

        public void Triangle(Point3 a, Point3 b, Point3 c)
        {
            int i = Vertex(a), j = Vertex(b), k = Vertex(c);
            if (i == j || j == k || i == k) return;
            Surface.Faces.Add(i); Surface.Faces.Add(j); Surface.Faces.Add(k);
        }
    }

    // ------------------------------------------------------------------ creation

    /// <summary>Wall surface along Z over each shape; `steps` is the number of faces around a circle (arcs are expanded accordingly).</summary>
    public static int Extrude(Workspace ws, IReadOnlyList<Entity> entities, double height, int steps) =>
        Build(ws, "Extrude", entities, ArcTolerance(entities, steps), (m, ring, closed) => Wall(m, ring, closed, height));

    /// <summary>Like Extrude, with both ends closed; closed shapes only.</summary>
    public static int ExtrudeSolid(Workspace ws, IReadOnlyList<Entity> entities, double height, double arcTolerance) =>
        Build(ws, "Extrude solid", entities, arcTolerance, (m, ring, closed) =>
        {
            if (!closed) return;
            Wall(m, ring, true, height);
            var up = ring.Select(p => new Point3(p.X, p.Y, p.Z + height)).ToList();
            Cap(m, ring, flip: height > 0);
            Cap(m, up, flip: height < 0);
        });

    /// <summary>Flat surface over each closed shape.</summary>
    public static int Fill(Workspace ws, IReadOnlyList<Entity> entities, double arcTolerance) =>
        Build(ws, "Fill", entities, arcTolerance, (m, ring, closed) =>
        {
            if (closed) Cap(m, ring, flip: false);
        });

    private static int Build(Workspace ws, string name, IReadOnlyList<Entity> entities, double tolerance,
        Action<MeshBuilder, List<Point3>, bool> make)
    {
        var m = new MeshBuilder();
        foreach (var e in entities)
            foreach (var shape in EntityConvert.ToPolylines(e, tolerance))
            {
                var ring = shape.Flatten(tolerance).ToList();
                if (shape.Closed && ring.Count > 1 && ring[0].DistanceTo(ring[^1]) < Weld) ring.RemoveAt(ring.Count - 1);
                if (ring.Count >= 2) make(m, ring, shape.Closed);
            }
        if (m.Surface.TriangleCount == 0) throw new InvalidOperationException("The selection gives no surface; closed shapes are needed for Fill and Extrude Solid.");
        Add(ws, name, new[] { m.Surface });
        return m.Surface.TriangleCount;
    }

    /// <summary>Tolerance that makes a circle of the selection's largest radius use about `steps` faces.</summary>
    private static double ArcTolerance(IReadOnlyList<Entity> entities, int steps)
    {
        if (steps < 3) throw new ArgumentException("At least 3 steps are needed.");
        var radius = entities.Select(e => e.Extents()).Where(b => !b.IsEmpty).Select(b => Math.Max(b.Max.X - b.Min.X, b.Max.Y - b.Min.Y) / 2).DefaultIfEmpty(1).Max();
        return Math.Max(radius * (1 - Math.Cos(Math.PI / steps)) * 1.001, 1e-6);
    }

    private static void Wall(MeshBuilder m, List<Point3> ring, bool closed, double height)
    {
        var count = closed ? ring.Count : ring.Count - 1;
        for (var i = 0; i < count; i++)
        {
            Point3 a = ring[i], b = ring[(i + 1) % ring.Count];
            Point3 a2 = new(a.X, a.Y, a.Z + height), b2 = new(b.X, b.Y, b.Z + height);
            m.Triangle(a, b, b2);
            m.Triangle(a, b2, a2);
        }
    }

    private static void Cap(MeshBuilder m, List<Point3> ring, bool flip)
    {
        foreach (var (a, b, c) in Triangulate.Ring(ring))
        {
            // Ear clipping yields counter-clockwise triangles (normal +Z); flip turns it toward -Z.
            if (flip) m.Triangle(ring[a], ring[c], ring[b]);
            else m.Triangle(ring[a], ring[b], ring[c]);
        }
    }

    private static void Add(Workspace ws, string name, IEnumerable<Entity> made)
    {
        var cs = new ChangeSet();
        foreach (var e in made) cs.Add(e);
        cs.Select = made.ToList();
        ws.Apply(name, cs);
    }

    // ------------------------------------------------------------------ editing

    public static int InvertFaces(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var cs = new ChangeSet();
        foreach (var s in entities.OfType<SurfaceEntity>())
        {
            var copy = (SurfaceEntity)EntityTransform.Copy(s);
            for (var i = 0; i + 2 < copy.Faces.Count; i += 3) (copy.Faces[i + 1], copy.Faces[i + 2]) = (copy.Faces[i + 2], copy.Faces[i + 1]);
            cs.Replace(s, copy);
        }
        if (cs.IsEmpty) throw new InvalidOperationException("Select a surface.");
        ws.Apply("Invert faces", cs);
        return cs.Replaced.Count;
    }

    /// <summary>Open edges and edges between faces whose normals differ by more than `angle` degrees, as lines.</summary>
    public static int EdgeDetect(Workspace ws, IReadOnlyList<Entity> entities, double angle)
    {
        var lines = new List<Entity>();
        foreach (var s in entities.OfType<SurfaceEntity>())
        {
            var faces = Triangles(s);
            var ids = new Dictionary<(long, long, long), int>();
            int Id(Point3 p) => ids.TryGetValue(Key(p), out var i) ? i : ids[Key(p)] = ids.Count;
            var edges = new Dictionary<(int, int), List<int>>();
            var points = new Dictionary<int, Point3>();
            for (var f = 0; f < faces.Count; f++)
            {
                var v = new[] { faces[f].A, faces[f].B, faces[f].C };
                for (var k = 0; k < 3; k++)
                {
                    int a = Id(v[k]), b = Id(v[(k + 1) % 3]);
                    points[a] = v[k]; points[b] = v[(k + 1) % 3];
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    if (!edges.TryGetValue(key, out var l)) edges[key] = l = new List<int>();
                    l.Add(f);
                }
            }
            var limit = Math.Cos(angle * Math.PI / 180);
            foreach (var ((a, b), adjacent) in edges)
            {
                var sharp = adjacent.Count != 2;
                if (!sharp)
                {
                    var n1 = Normal(faces[adjacent[0]]);
                    var n2 = Normal(faces[adjacent[1]]);
                    sharp = n1.X * n2.X + n1.Y * n2.Y + n1.Z * n2.Z < limit - 1e-9;
                }
                if (!sharp) continue;
                var line = new LineEntity();
                line.Points.Add(points[a]);
                line.Points.Add(points[b]);
                lines.Add(line);
            }
        }
        if (lines.Count == 0) throw new InvalidOperationException("No edges found.");
        Add(ws, "Edge detect", lines);
        return lines.Count;
    }

    /// <summary>Polylines where planes normal to `axis` (0 X, 1 Y, 2 Z) cut the surfaces, every `interval` within the surface range.</summary>
    public static int PlaneSlice(Workspace ws, IReadOnlyList<Entity> entities, int axis, double interval)
    {
        if (interval <= 0) throw new ArgumentException("The interval must be above 0.");
        var tris = entities.OfType<SurfaceEntity>().SelectMany(Triangles).ToList();
        if (tris.Count == 0) throw new InvalidOperationException("Select a surface.");
        double C(Point3 p) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
        var min = tris.Min(t => Math.Min(C(t.A), Math.Min(C(t.B), C(t.C))));
        var max = tris.Max(t => Math.Max(C(t.A), Math.Max(C(t.B), C(t.C))));
        var made = new List<Entity>();
        for (var at = Math.Ceiling(min / interval) * interval; at <= max + 1e-9; at += interval)
        {
            var segments = new List<(Point3, Point3)>();
            foreach (var t in tris)
                if (Cut(t, axis, at) is { } seg) segments.Add(seg);
            foreach (var chain in Chain(segments))
            {
                var pl = new PolylineEntity();
                pl.Shape.Closed = chain.Count > 3 && chain[0].DistanceTo(chain[^1]) < Weld;
                pl.Shape.Points.AddRange((pl.Shape.Closed ? chain.Take(chain.Count - 1) : chain).Select(p => new PolyPoint(p.X, p.Y, p.Z)));
                made.Add(pl);
            }
        }
        if (made.Count == 0) throw new InvalidOperationException("The planes do not cut the surface.");
        Add(ws, "Plane slice", made);
        return made.Count;
    }

    /// <summary>Z slices where the area covered by the surface at and above each level is outlined (overhangs are projected down).</summary>
    public static int Silhouette(Workspace ws, IReadOnlyList<Entity> entities, double interval)
    {
        if (interval <= 0) throw new ArgumentException("The interval must be above 0.");
        var tris = entities.OfType<SurfaceEntity>().SelectMany(Triangles).ToList();
        if (tris.Count == 0) throw new InvalidOperationException("Select a surface.");
        var min = tris.Min(t => Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z)));
        var max = tris.Max(t => Math.Max(t.A.Z, Math.Max(t.B.Z, t.C.Z)));
        var made = new List<Entity>();
        for (var z = Math.Ceiling(min / interval) * interval; z <= max + 1e-9; z += interval)
        {
            var polys = new List<Polyline>();
            foreach (var t in tris)
            {
                var clipped = ClipAbove(t, z);
                if (clipped.Count < 3) continue;
                var p = new Polyline { Closed = true };
                p.Points.AddRange(clipped.Select(q => new PolyPoint(q.X, q.Y)));
                if (Math.Abs(Shapes2D.SignedArea(p)) > 1e-12) polys.Add(p);
            }
            foreach (var outline in Shapes2D.Union(polys, ws.Tolerance))
            {
                var pl = new PolylineEntity();
                pl.Shape.Closed = true;
                pl.Shape.Points.AddRange(outline.Points.Select(q => new PolyPoint(q.X, q.Y, z)));
                made.Add(pl);
            }
        }
        if (made.Count == 0) throw new InvalidOperationException("The planes do not cut the surface.");
        Add(ws, "Silhouette", made);
        return made.Count;
    }

    /// <summary>Projects shapes in Z onto the surfaces, sampling every `resolution`; points off every surface get the lowest Z.</summary>
    public static int ProjectLines(Workspace ws, IReadOnlyList<Entity> entities, double resolution)
    {
        if (resolution <= 0) throw new ArgumentException("The resolution must be above 0.");
        var surfaces = entities.OfType<SurfaceEntity>().ToList();
        var tris = surfaces.SelectMany(Triangles).ToList();
        if (tris.Count == 0) throw new InvalidOperationException("Select a surface as well as the lines.");
        var floor = tris.Min(t => Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z)));
        var made = new List<Entity>();
        foreach (var e in entities.Where(e => e is not SurfaceEntity))
            foreach (var shape in EntityConvert.ToPolylines(e, ws.Tolerance))
            {
                var pts = shape.Flatten(ws.Tolerance).ToList();
                if (shape.Closed) pts.Add(pts[0]);
                var pl = new PolylineEntity();
                pl.Shape.Closed = shape.Closed;
                for (var i = 0; i + 1 < pts.Count; i++)
                {
                    var length = pts[i].DistanceTo(pts[i + 1]);
                    var n = Math.Max((int)Math.Ceiling(length / resolution), 1);
                    for (var k = 0; k < n; k++)
                    {
                        var t = (double)k / n;
                        double x = pts[i].X + (pts[i + 1].X - pts[i].X) * t, y = pts[i].Y + (pts[i + 1].Y - pts[i].Y) * t;
                        pl.Shape.Points.Add(new PolyPoint(x, y, HeightAt(tris, x, y) ?? floor));
                    }
                }
                if (!shape.Closed && pts.Count > 0) pl.Shape.Points.Add(new PolyPoint(pts[^1].X, pts[^1].Y, HeightAt(tris, pts[^1].X, pts[^1].Y) ?? floor));
                made.Add(pl);
            }
        if (made.Count == 0) throw new InvalidOperationException("Select lines as well as the surface.");
        Add(ws, "Project lines", made);
        return made.Count;
    }

    // ------------------------------------------------------------------ bitmaps

    /// <summary>Surface from image brightness: lightest = zMax, darkest = zMin (swapped with `invert`).</summary>
    public static int SurfaceFromBitmap(Workspace ws, string path, double xSize, double ySize, double step, double zMin, double zMax, bool invert)
    {
        var (nx, ny, grid) = ReadBrightness(path);
        if (xSize <= 0 && ySize <= 0) throw new ArgumentException("Give at least one of the sizes.");
        if (xSize <= 0) xSize = ySize * nx / ny;
        if (ySize <= 0) ySize = xSize * ny / nx;
        var stepX = step > 0 ? step : xSize / nx;
        var stepY = step > 0 ? step : ySize / ny;
        int cx = Math.Max((int)Math.Round(xSize / stepX), 1), cy = Math.Max((int)Math.Round(ySize / stepY), 1);
        double Z(int i, int j)
        {
            double u = (double)i / cx * (nx - 1), v = (double)j / cy * (ny - 1);
            var b = Sample(grid, nx, ny, u, v);
            return zMin + (zMax - zMin) * (invert ? 1 - b : b);
        }
        var m = new MeshBuilder();
        Point3 P(int i, int j) => new(xSize * i / cx, ySize * j / cy, Z(i, j));
        for (var j = 0; j < cy; j++)
            for (var i = 0; i < cx; i++)
            {
                m.Triangle(P(i, j), P(i + 1, j), P(i + 1, j + 1));
                m.Triangle(P(i, j), P(i + 1, j + 1), P(i, j + 1));
            }
        Add(ws, "Surface from bitmap", new[] { m.Surface });
        return m.Surface.TriangleCount;
    }

    /// <summary>
    /// Heightmap engraving line: zigzag scan lines `yStep` apart with points `xStep` apart, Z from brightness
    /// (invert: darker is higher), plus an Engrave MOP on it. A step of 0 means one point per pixel.
    /// </summary>
    public static Mop Heightmap(Workspace ws, string path, double xSize, double ySize, double xStep, double yStep, double zMin, double zMax, bool invert)
    {
        var (nx, ny, grid) = ReadBrightness(path);
        if (xSize <= 0) throw new ArgumentException("XSize must be above 0.");
        if (ySize <= 0) ySize = xSize * ny / nx;
        if (xStep <= 0) xStep = xSize / nx;
        if (yStep <= 0) yStep = ySize / ny;
        var rows = Math.Max((int)Math.Round(ySize / yStep), 1);
        var cols = Math.Max((int)Math.Round(xSize / xStep), 1);
        var line = new PolylineEntity();
        for (var r = 0; r < rows; r++)
        {
            var y = r * yStep;
            for (var c = 0; c <= cols; c++)
            {
                var ci = r % 2 == 0 ? c : cols - c;
                var x = xSize * ci / cols;
                var b = Sample(grid, nx, ny, x / xSize * (nx - 1), y / ySize * (ny - 1));
                line.Shape.Points.Add(new PolyPoint(x, y, zMin + (zMax - zMin) * (invert ? 1 - b : b)));
            }
        }
        Add(ws, "Heightmap", new[] { line });
        return ws.AddMop(MopType.Engrave, new Entity[] { line });
    }

    /// <summary>Brightness 0 (black) to 1 (white) per pixel, row 0 at the bottom of the image; transparent pixels count as white.</summary>
    public static (int Nx, int Ny, double[] Grid) ReadBrightness(string path)
    {
        using var bitmap = SKBitmap.Decode(path) ?? throw new InvalidOperationException($"Cannot read the image {Path.GetFileName(path)}.");
        int nx = bitmap.Width, ny = bitmap.Height;
        var grid = new double[nx * ny];
        for (var y = 0; y < ny; y++)
            for (var x = 0; x < nx; x++)
            {
                var c = bitmap.GetPixel(x, y);
                var a = c.Alpha / 255.0;
                var luma = (0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue) / 255.0;
                grid[(ny - 1 - y) * nx + x] = luma * a + (1 - a);
            }
        return (nx, ny, grid);
    }

    private static double Sample(double[] grid, int nx, int ny, double u, double v)
    {
        u = Math.Clamp(u, 0, nx - 1);
        v = Math.Clamp(v, 0, ny - 1);
        int i = Math.Min((int)u, Math.Max(nx - 2, 0)), j = Math.Min((int)v, Math.Max(ny - 2, 0));
        int i2 = Math.Min(i + 1, nx - 1), j2 = Math.Min(j + 1, ny - 1);
        double fu = u - i, fv = v - j;
        return grid[j * nx + i] * (1 - fu) * (1 - fv) + grid[j * nx + i2] * fu * (1 - fv) + grid[j2 * nx + i] * (1 - fu) * fv + grid[j2 * nx + i2] * fu * fv;
    }

    // ------------------------------------------------------------------ geometry helpers

    public static List<(Point3 A, Point3 B, Point3 C)> Triangles(SurfaceEntity s)
    {
        var list = new List<(Point3, Point3, Point3)>();
        for (var i = 0; i + 2 < s.Faces.Count; i += 3)
            list.Add((s.Transform.Transform(s.Vertices[s.Faces[i]]), s.Transform.Transform(s.Vertices[s.Faces[i + 1]]), s.Transform.Transform(s.Vertices[s.Faces[i + 2]])));
        return list;
    }

    private static (long, long, long) Key(Point3 p) => ((long)Math.Round(p.X / Weld), (long)Math.Round(p.Y / Weld), (long)Math.Round(p.Z / Weld));

    private static Point3 Normal((Point3 A, Point3 B, Point3 C) t) => Io.MeshFiles.Normal(t.A, t.B, t.C);

    /// <summary>Segment where the plane (coordinate `axis` = `at`) cuts the triangle; null when it only touches or misses.</summary>
    private static (Point3, Point3)? Cut((Point3 A, Point3 B, Point3 C) t, int axis, double at)
    {
        double C(Point3 p) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
        var pts = new List<Point3>();
        var v = new[] { t.A, t.B, t.C };
        for (var k = 0; k < 3; k++)
        {
            Point3 a = v[k], b = v[(k + 1) % 3];
            double da = C(a) - at, db = C(b) - at;
            if ((da < 0 && db > 0) || (da > 0 && db < 0))
            {
                var f = da / (da - db);
                pts.Add(new Point3(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, a.Z + (b.Z - a.Z) * f));
            }
            else if (da == 0) pts.Add(a);
        }
        pts = pts.DistinctBy(Key).ToList();
        return pts.Count == 2 ? (pts[0], pts[1]) : null;
    }

    private static List<List<Point3>> Chain(List<(Point3 A, Point3 B)> segments)
    {
        var at = new Dictionary<(long, long, long), List<int>>();
        for (var i = 0; i < segments.Count; i++)
            foreach (var p in new[] { segments[i].A, segments[i].B })
            {
                if (!at.TryGetValue(Key(p), out var l)) at[Key(p)] = l = new List<int>();
                l.Add(i);
            }
        var used = new bool[segments.Count];
        var chains = new List<List<Point3>>();
        for (var s = 0; s < segments.Count; s++)
        {
            if (used[s]) continue;
            used[s] = true;
            var chain = new List<Point3> { segments[s].A, segments[s].B };
            foreach (var forward in new[] { true, false })
                while (true)
                {
                    var end = forward ? chain[^1] : chain[0];
                    var next = at[Key(end)].FirstOrDefault(n => !used[n], -1);
                    if (next < 0) break;
                    used[next] = true;
                    var other = Key(segments[next].A) == Key(end) ? segments[next].B : segments[next].A;
                    if (forward) chain.Add(other); else chain.Insert(0, other);
                }
            chains.Add(chain);
        }
        return chains;
    }

    /// <summary>The part of the triangle at or above `z` as a polygon.</summary>
    private static List<Point3> ClipAbove((Point3 A, Point3 B, Point3 C) t, double z)
    {
        var v = new[] { t.A, t.B, t.C };
        var result = new List<Point3>();
        for (var k = 0; k < 3; k++)
        {
            Point3 a = v[k], b = v[(k + 1) % 3];
            bool ina = a.Z >= z, inb = b.Z >= z;
            if (ina) result.Add(a);
            if (ina != inb)
            {
                var f = (z - a.Z) / (b.Z - a.Z);
                result.Add(new Point3(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, z));
            }
        }
        return result;
    }

    /// <summary>Highest surface Z over (x, y); null when no triangle covers the point.</summary>
    private static double? HeightAt(List<(Point3 A, Point3 B, Point3 C)> tris, double x, double y)
    {
        double? best = null;
        foreach (var (a, b, c) in tris)
        {
            var det = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (Math.Abs(det) < 1e-12) continue;
            var l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / det;
            var l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / det;
            var l3 = 1 - l1 - l2;
            if (l1 < -1e-9 || l2 < -1e-9 || l3 < -1e-9) continue;
            var z = l1 * a.Z + l2 * b.Z + l3 * c.Z;
            if (best is null || z > best) best = z;
        }
        return best;
    }
}
