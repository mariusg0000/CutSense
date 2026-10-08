// WHAT: Outlines of the set pixels of a brightness grid (cad-surface-bitmap.md, Bitmap entity): closed
// loops in pixel units (origin at the lower-left corner of the image, one unit per pixel).
// HOW: Every set pixel side that borders an unset pixel (or the image edge) becomes a directed edge with the
// set pixel on its left; edges are chained into loops, then collinear vertices are dropped. With
// smoothing, each loop is simplified with Douglas-Peucker to `smoothPixels` maximum error.
namespace CutSense.Core.Geometry;

public static class BitmapTrace
{
    /// <summary>A pixel is set when it is darker than `threshold` (lighter when `invert`). Row 0 of `grid` is the bottom row.</summary>
    public static List<List<(double X, double Y)>> Outlines(double[] grid, int nx, int ny, double threshold, bool invert, bool smoothing, double smoothPixels)
    {
        bool Set(int x, int y) => x >= 0 && y >= 0 && x < nx && y < ny && (grid[y * nx + x] < threshold) != invert;
        var stride = nx + 1;
        var next = new Dictionary<int, List<int>>();
        void Edge(int x1, int y1, int x2, int y2)
        {
            var from = y1 * stride + x1;
            if (!next.TryGetValue(from, out var list)) next[from] = list = new List<int>(1);
            list.Add(y2 * stride + x2);
        }
        for (var y = 0; y < ny; y++)
            for (var x = 0; x < nx; x++)
            {
                if (!Set(x, y)) continue;
                if (!Set(x, y - 1)) Edge(x, y, x + 1, y);
                if (!Set(x + 1, y)) Edge(x + 1, y, x + 1, y + 1);
                if (!Set(x, y + 1)) Edge(x + 1, y + 1, x, y + 1);
                if (!Set(x - 1, y)) Edge(x, y + 1, x, y);
            }

        var loops = new List<List<(double X, double Y)>>();
        foreach (var start in next.Keys.ToList())
        {
            while (next[start].Count > 0)
            {
                var loop = new List<(double X, double Y)>();
                var v = start;
                do
                {
                    loop.Add((v % stride, v / stride));
                    var outs = next[v];
                    var to = outs[^1];
                    outs.RemoveAt(outs.Count - 1);
                    v = to;
                } while (v != start);
                loop = DropCollinear(loop);
                if (smoothing && smoothPixels > 0) loop = Simplify(loop, smoothPixels);
                if (loop.Count >= 3) loops.Add(loop);
            }
        }
        return loops;
    }

    private static List<(double X, double Y)> DropCollinear(List<(double X, double Y)> p)
    {
        var r = new List<(double X, double Y)>();
        for (var i = 0; i < p.Count; i++)
        {
            var a = p[(i + p.Count - 1) % p.Count];
            var b = p[i];
            var c = p[(i + 1) % p.Count];
            if ((b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X) != 0) r.Add(b);
        }
        return r;
    }

    private static List<(double X, double Y)> Simplify(List<(double X, double Y)> loop, double tolerance)
    {
        if (loop.Count < 4) return loop;
        var far = 0;
        for (var i = 1; i < loop.Count; i++)
            if (Dist2(loop[i], loop[0]) > Dist2(loop[far], loop[0])) far = i;
        var keep = new bool[loop.Count];
        keep[0] = keep[far] = true;
        Mark(loop, 0, far, tolerance, keep);
        Mark(loop, far, loop.Count, tolerance, keep);
        return loop.Where((_, i) => keep[i]).ToList();
    }

    // Douglas-Peucker on loop[a..b] where index b wraps to 0; marks the vertices that stay.
    private static void Mark(List<(double X, double Y)> loop, int a, int b, double tolerance, bool[] keep)
    {
        var stack = new Stack<(int A, int B)>();
        stack.Push((a, b));
        while (stack.Count > 0)
        {
            var (i0, i1) = stack.Pop();
            var p = loop[i0];
            var q = loop[i1 % loop.Count];
            var worst = -1;
            var worstDistance = tolerance;
            for (var i = i0 + 1; i < i1; i++)
            {
                var d = SegmentDistance(loop[i], p, q);
                if (d > worstDistance) (worst, worstDistance) = (i, d);
            }
            if (worst < 0) continue;
            keep[worst] = true;
            stack.Push((i0, worst));
            stack.Push((worst, i1));
        }
    }

    private static double Dist2((double X, double Y) a, (double X, double Y) b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    private static double SegmentDistance((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        var len2 = Dist2(a, b);
        var t = len2 == 0 ? 0 : Math.Clamp(((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / len2, 0, 1);
        return Math.Sqrt(Dist2(p, (a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y))));
    }
}
