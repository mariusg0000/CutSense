// WHAT: Evaluation and flattening of rational B-spline (NURBS) curves, the geometry of the Spline entity
// (cad-entities.md, Spline).
// HOW: de Boor's algorithm on homogeneous points (weight times position, weight). Without a knot vector
// the knots are clamped uniform (the curve starts and ends at the first and last control point).
// Flattening subdivides each knot span until the curve is within the tolerance of its chords, with a
// minimum of four pieces per span so S-shaped spans are not mistaken for straight ones.
namespace CutSense.Core.Geometry;

public static class Nurbs
{
    public static double[] ClampedUniformKnots(int count, int degree)
    {
        var knots = new double[count + degree + 1];
        for (var i = 0; i < knots.Length; i++)
            knots[i] = i <= degree ? 0 : i >= count ? count - degree : i - degree;
        return knots;
    }

    /// <summary>Degree actually used: at most `degree` and at most count - 1.</summary>
    public static int EffectiveDegree(int count, int degree) => Math.Max(1, Math.Min(degree, count - 1));

    public static Point3 Evaluate(IReadOnlyList<Point3> points, IReadOnlyList<double> weights, int degree, IReadOnlyList<double> knots, double u)
    {
        var n = points.Count;
        var k = degree;
        while (k < n - 1 && u >= knots[k + 1]) k++;
        var d = new (double X, double Y, double Z, double W)[degree + 1];
        for (var j = 0; j <= degree; j++)
        {
            var i = j + k - degree;
            var w = weights.Count == n ? weights[i] : 1;
            d[j] = (points[i].X * w, points[i].Y * w, points[i].Z * w, w);
        }
        for (var r = 1; r <= degree; r++)
            for (var j = degree; j >= r; j--)
            {
                var denominator = knots[j + 1 + k - r] - knots[j + k - degree];
                var alpha = denominator == 0 ? 0 : (u - knots[j + k - degree]) / denominator;
                d[j] = ((1 - alpha) * d[j - 1].X + alpha * d[j].X, (1 - alpha) * d[j - 1].Y + alpha * d[j].Y,
                    (1 - alpha) * d[j - 1].Z + alpha * d[j].Z, (1 - alpha) * d[j - 1].W + alpha * d[j].W);
            }
        var last = d[degree];
        return last.W == 0 ? points[k] : new Point3(last.X / last.W, last.Y / last.W, last.Z / last.W);
    }

    /// <summary>Points of the curve within `tolerance` of it, from start to end; `knots` empty means clamped uniform.</summary>
    public static List<Point3> Flatten(IReadOnlyList<Point3> points, IReadOnlyList<double> weights, int degree, IReadOnlyList<double> knots, double tolerance)
    {
        if (points.Count < 2) return points.ToList();
        var p = EffectiveDegree(points.Count, degree);
        var k = knots.Count == points.Count + p + 1 ? knots : ClampedUniformKnots(points.Count, p);
        var result = new List<Point3> { Evaluate(points, weights, p, k, k[p]) };
        for (var span = p; span < points.Count; span++)
        {
            var (u0, u1) = (k[span], k[span + 1]);
            if (u1 <= u0) continue;
            Subdivide(points, weights, p, k, u0, result[^1], u1, Evaluate(points, weights, p, k, Math.Min(u1, k[points.Count] - 1e-12)), tolerance, 0, result);
        }
        return result;
    }

    private static void Subdivide(IReadOnlyList<Point3> points, IReadOnlyList<double> weights, int degree, IReadOnlyList<double> knots,
        double u0, Point3 p0, double u1, Point3 p1, double tolerance, int depth, List<Point3> result)
    {
        var um = (u0 + u1) / 2;
        var pm = Evaluate(points, weights, degree, knots, um);
        var chordMid = new Point3((p0.X + p1.X) / 2, (p0.Y + p1.Y) / 2, (p0.Z + p1.Z) / 2);
        if (depth >= 12 || (depth >= 2 && pm.DistanceTo(chordMid) <= tolerance))
        {
            result.Add(p1);
            return;
        }
        Subdivide(points, weights, degree, knots, u0, p0, um, pm, tolerance, depth + 1, result);
        Subdivide(points, weights, degree, knots, um, pm, u1, p1, tolerance, depth + 1, result);
    }
}
