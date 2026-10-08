// WHAT: Ear-clipping triangulation of a simple polygon (no holes) in XY.
// HOW: Points on the border of a candidate ear (collinear or duplicated bridge vertices) do not block it. Works on the point indices of the input ring in counter-clockwise order; a ring that cannot be
// clipped further (degenerate or self-touching) stops with the triangles found so far.
namespace CutSense.Core.Geometry;

public static class Triangulate
{
    /// <summary>Triangles as index triples into `ring`, all counter-clockwise.</summary>
    public static List<(int A, int B, int C)> Ring(IReadOnlyList<Point3> ring)
    {
        var result = new List<(int, int, int)>();
        var n = ring.Count;
        if (n < 3) return result;
        var area = 0.0;
        for (var i = 0; i < n; i++) area += ring[i].X * ring[(i + 1) % n].Y - ring[(i + 1) % n].X * ring[i].Y;
        var idx = Enumerable.Range(0, n).ToList();
        if (area < 0) idx.Reverse();
        var guard = 0;
        while (idx.Count > 3 && guard++ < n * n)
        {
            var clipped = false;
            for (var k = 0; k < idx.Count; k++)
            {
                int a = idx[(k + idx.Count - 1) % idx.Count], b = idx[k], c = idx[(k + 1) % idx.Count];
                if (Cross(ring[a], ring[b], ring[c]) <= 1e-12) continue;
                if (idx.Any(o => o != a && o != b && o != c && Inside(ring[o], ring[a], ring[b], ring[c]))) continue;
                result.Add((a, b, c));
                idx.RemoveAt(k);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }
        if (idx.Count == 3 && Cross(ring[idx[0]], ring[idx[1]], ring[idx[2]]) > 1e-12) result.Add((idx[0], idx[1], idx[2]));
        return result;
    }

    private static double Cross(Point3 a, Point3 b, Point3 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool Inside(Point3 p, Point3 a, Point3 b, Point3 c) =>
        Cross(a, b, p) > 1e-12 && Cross(b, c, p) > 1e-12 && Cross(c, a, p) > 1e-12;
}
