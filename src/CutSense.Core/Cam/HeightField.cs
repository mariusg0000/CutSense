// WHAT: Top-down height grid of triangle meshes and drop-cutter queries against it (cam-operations-3d.md);
// contour extraction of the tool-centre height surface for waterline passes.
// HOW: Cells hold the highest mesh Z at their centre (NaN where no mesh is). ToolZ(x, y) is the lowest
// tool-tip height at which the cutter, centred at (x, y), touches nothing: the maximum over the tool footprint
// of cell height minus the tool-tip offset (ball nose rises with the distance from the axis, flat tools do
// not). Accuracy is one cell; the grid has `pad` empty cells around the mesh so contours always close.
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

public sealed class HeightField
{
    public double X0 { get; }
    public double Y0 { get; }
    public double Cell { get; }
    public int Nx { get; }
    public int Ny { get; }
    public double[] Z { get; }

    private HeightField(double x0, double y0, double cell, int nx, int ny)
    {
        (X0, Y0, Cell, Nx, Ny) = (x0, y0, cell, nx, ny);
        Z = new double[nx * ny];
        Array.Fill(Z, double.NaN);
    }

    /// <summary>A grid with given sample values (row-major, `nx` per row) for contouring images.</summary>
    public static HeightField FromGrid(double x0, double y0, double cell, int nx, int ny, double[] values)
    {
        var f = new HeightField(x0, y0, cell, nx, ny);
        Array.Copy(values, f.Z, values.Length);
        return f;
    }

    public double X(int i) => X0 + (i + 0.5) * Cell;
    public double Y(int j) => Y0 + (j + 0.5) * Cell;

    public static HeightField Build(IReadOnlyList<(Point3 A, Point3 B, Point3 C)> tris, double cell, int pad)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (a, b, c) in tris)
            foreach (var p in new[] { a, b, c })
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            }
        var f = new HeightField(minX - pad * cell, minY - pad * cell, cell,
            (int)Math.Ceiling((maxX - minX) / cell) + 1 + 2 * pad, (int)Math.Ceiling((maxY - minY) / cell) + 1 + 2 * pad);
        foreach (var (a, b, c) in tris) f.Rasterize(a, b, c);
        return f;
    }

    private void Set(int i, int j, double z)
    {
        if (i < 0 || j < 0 || i >= Nx || j >= Ny) return;
        var k = j * Nx + i;
        if (double.IsNaN(Z[k]) || z > Z[k]) Z[k] = z;
    }

    private void Rasterize(Point3 a, Point3 b, Point3 c)
    {
        foreach (var p in new[] { a, b, c }) Set((int)Math.Floor((p.X - X0) / Cell), (int)Math.Floor((p.Y - Y0) / Cell), p.Z);
        var det = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (Math.Abs(det) < 1e-12) return;
        int i0 = Math.Max(0, (int)Math.Floor((Math.Min(a.X, Math.Min(b.X, c.X)) - X0) / Cell)),
            i1 = Math.Min(Nx - 1, (int)Math.Floor((Math.Max(a.X, Math.Max(b.X, c.X)) - X0) / Cell)),
            j0 = Math.Max(0, (int)Math.Floor((Math.Min(a.Y, Math.Min(b.Y, c.Y)) - Y0) / Cell)),
            j1 = Math.Min(Ny - 1, (int)Math.Floor((Math.Max(a.Y, Math.Max(b.Y, c.Y)) - Y0) / Cell));
        const double e = -1e-9;
        for (var j = j0; j <= j1; j++)
            for (var i = i0; i <= i1; i++)
            {
                double x = X(i), y = Y(j);
                var l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / det;
                var l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / det;
                var l3 = 1 - l1 - l2;
                if (l1 >= e && l2 >= e && l3 >= e) Set(i, j, l1 * a.Z + l2 * b.Z + l3 * c.Z);
            }
    }

    /// <summary>Cell offsets (dx, dy, distance) of a disc of `radius`.</summary>
    public List<(int Dx, int Dy, double D)> Disc(double radius)
    {
        var n = (int)Math.Floor(radius / Cell);
        var list = new List<(int, int, double)>();
        for (var dy = -n; dy <= n; dy++)
            for (var dx = -n; dx <= n; dx++)
            {
                var d = Cell * Math.Sqrt(dx * dx + dy * dy);
                if (d <= radius + 1e-9) list.Add((dx, dy, d));
            }
        return list;
    }

    /// <summary>Lowest tip height at (i, j) over `disc`; `ballRadius` &gt; 0 selects a ball nose. NaN when nothing is under the tool.</summary>
    public double ToolZ(int i, int j, List<(int Dx, int Dy, double D)> disc, double ballRadius)
    {
        var best = double.NaN;
        foreach (var (dx, dy, d) in disc)
        {
            int ni = i + dx, nj = j + dy;
            if (ni < 0 || nj < 0 || ni >= Nx || nj >= Ny) continue;
            var h = Z[nj * Nx + ni];
            if (double.IsNaN(h)) continue;
            if (ballRadius > 0) h -= ballRadius - Math.Sqrt(Math.Max(ballRadius * ballRadius - d * d, 0));
            if (double.IsNaN(best) || h > best) best = h;
        }
        return best;
    }

    public (int I, int J) CellAt(double x, double y) => ((int)Math.Floor((x - X0) / Cell), (int)Math.Floor((y - Y0) / Cell));

    /// <summary>ToolZ of every cell.</summary>
    public double[] ToolSurface(double toolRadius, bool ball)
    {
        var disc = Disc(toolRadius);
        var result = new double[Nx * Ny];
        Parallel.For(0, Ny, j =>
        {
            for (var i = 0; i < Nx; i++) result[j * Nx + i] = ToolZ(i, j, disc, ball ? toolRadius : 0);
        });
        return result;
    }

    /// <summary>
    /// Closed contours (marching squares) of the region where `values` &gt;= `iso`; NaN cells count as outside
    /// and crossings next to them lie at the middle of the cell gap. Loops are simplified within `tolerance`.
    /// </summary>
    public List<Polyline> Contours(double[] values, double iso, double tolerance)
    {
        bool In(int i, int j) { var v = values[j * Nx + i]; return !double.IsNaN(v) && v >= iso; }
        long Key(int i, int j, int dir) => ((long)j * (Nx + 1) + i) * 2 + dir;
        int[][] table =
        {
            Array.Empty<int>(), new[] { 3, 0 }, new[] { 0, 1 }, new[] { 3, 1 }, new[] { 1, 2 }, new[] { 3, 0, 1, 2 }, new[] { 0, 2 }, new[] { 3, 2 },
            new[] { 2, 3 }, new[] { 0, 2 }, new[] { 0, 1, 2, 3 }, new[] { 1, 2 }, new[] { 1, 3 }, new[] { 0, 1 }, new[] { 3, 0 }, Array.Empty<int>(),
        };
        var segments = new List<(long A, long B)>();
        var ends = new Dictionary<long, List<int>>();
        for (var j = 0; j + 1 < Ny; j++)
            for (var i = 0; i + 1 < Nx; i++)
            {
                var mask = (In(i, j) ? 1 : 0) | (In(i + 1, j) ? 2 : 0) | (In(i + 1, j + 1) ? 4 : 0) | (In(i, j + 1) ? 8 : 0);
                var edges = new[] { Key(i, j, 0), Key(i + 1, j, 1), Key(i, j + 1, 0), Key(i, j, 1) };
                var t = table[mask];
                for (var k = 0; k < t.Length; k += 2)
                {
                    var s = segments.Count;
                    segments.Add((edges[t[k]], edges[t[k + 1]]));
                    foreach (var key in new[] { edges[t[k]], edges[t[k + 1]] })
                    {
                        if (!ends.TryGetValue(key, out var l)) ends[key] = l = new List<int>();
                        l.Add(s);
                    }
                }
            }

        Point3 Crossing(long key)
        {
            var dir = (int)(key % 2);
            var cellKey = key / 2;
            var i = (int)(cellKey % (Nx + 1));
            var j = (int)(cellKey / (Nx + 1));
            int i2 = dir == 0 ? i + 1 : i, j2 = dir == 0 ? j : j + 1;
            double a = values[j * Nx + i], b = values[j2 * Nx + i2];
            var t = double.IsNaN(a) || double.IsNaN(b) ? 0.5 : Math.Clamp((iso - a) / (b - a), 0, 1);
            return new Point3(X(i) + t * (X(i2) - X(i)), Y(j) + t * (Y(j2) - Y(j)), 0);
        }

        var used = new bool[segments.Count];
        var loops = new List<Polyline>();
        for (var s = 0; s < segments.Count; s++)
        {
            if (used[s]) continue;
            used[s] = true;
            var keys = new List<long> { segments[s].A, segments[s].B };
            while (keys[^1] != keys[0])
            {
                var next = ends[keys[^1]].FirstOrDefault(n => !used[n], -1);
                if (next < 0) break;
                used[next] = true;
                keys.Add(segments[next].A == keys[^1] ? segments[next].B : segments[next].A);
            }
            if (keys.Count < 4 || keys[^1] != keys[0]) continue;
            keys.RemoveAt(keys.Count - 1);
            var points = Simplify(keys.Select(Crossing).ToList(), tolerance);
            if (points.Count < 3) continue;
            var loop = new Polyline { Closed = true };
            loop.Points.AddRange(points.Select(p => new PolyPoint(p.X, p.Y)));
            loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Douglas-Peucker on a closed loop, split at its first point and the point farthest from it.</summary>
    private static List<Point3> Simplify(List<Point3> loop, double tolerance)
    {
        if (loop.Count < 4) return loop;
        var far = 0;
        for (var i = 1; i < loop.Count; i++) if (loop[i].DistanceTo(loop[0]) > loop[far].DistanceTo(loop[0])) far = i;
        var keep = new bool[loop.Count];
        keep[0] = keep[far] = true;
        Mark(loop, 0, far, tolerance, keep);
        var second = loop.Skip(far).Append(loop[0]).ToList();
        var keep2 = new bool[second.Count];
        keep2[0] = keep2[^1] = true;
        Mark(second, 0, second.Count - 1, tolerance, keep2);
        var result = new List<Point3>();
        for (var i = 0; i <= far; i++) if (keep[i]) result.Add(loop[i]);
        for (var i = 1; i < second.Count - 1; i++) if (keep2[i]) result.Add(second[i]);
        return result;
    }

    private static void Mark(List<Point3> p, int from, int to, double tol, bool[] keep)
    {
        var stack = new Stack<(int, int)>();
        stack.Push((from, to));
        while (stack.Count > 0)
        {
            var (a, b) = stack.Pop();
            var worst = -1.0;
            var at = -1;
            for (var i = a + 1; i < b; i++)
            {
                var d = Session.Picking.SegmentDistance(p[i], p[a], p[b]);
                if (d > worst) (worst, at) = (d, i);
            }
            if (at < 0 || worst <= tol) continue;
            keep[at] = true;
            stack.Push((a, at));
            stack.Push((at, b));
        }
    }
}
