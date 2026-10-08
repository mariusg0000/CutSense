// WHAT: Region fill patterns (cad-entities.md, Region fill patterns): the lines that fill a region
// of closed shapes (outer boundaries with holes, even-odd) at a given step. Used by Pocket; the
// region passed in is already the area the tool centre may use (margin applied by the caller).
// HOW: Pieces come back in cutting order, wall side last. Offset styles are offsets of the region
// (outer rings shrinking inwards, island rings growing outwards) and are returned innermost first.
// Inside Offsets needs islands; without them it falls back to Outside Offsets. Inside + Outside
// keeps each ring only where it is closer to its own boundary (outer wall or island) than to the
// other, so the two families meet in the middle. Hatches are zigzag scanlines clipped to the region.
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

/// <summary>A fill path; AroundIsland marks rings that go around an island (cut in the opposite sense of outer rings).</summary>
public sealed record FillPiece(Polyline Path, bool AroundIsland);

public static class RegionFill
{
    private const int MaxRings = 100000;

    public static List<FillPiece> Fill(IReadOnlyList<Polyline> region, RegionFillStyle style, double step, double tolerance,
        ICollection<string>? warnings = null)
    {
        if (region.Count == 0 || step <= 0) return new List<FillPiece>();
        return style switch
        {
            RegionFillStyle.HorizontalHatch => Hatch(region, step, tolerance, vertical: false),
            RegionFillStyle.VerticalHatch => Hatch(region, step, tolerance, vertical: true),
            RegionFillStyle.InsideOffsets => HasIslands(region, tolerance) ? InsideOffsets(region, step, tolerance) : NoIslands(region, step, tolerance, warnings),
            RegionFillStyle.InsideAndOutsideOffsets => HasIslands(region, tolerance) ? Both(region, step, tolerance) : OutsideOffsets(region, step, tolerance),
            _ => OutsideOffsets(region, step, tolerance),
        };
    }

    private static bool HasIslands(IReadOnlyList<Polyline> region, double tolerance) =>
        Shapes2D.Nest(region, tolerance).Any(g => g.Holes.Count > 0);

    private static List<FillPiece> NoIslands(IReadOnlyList<Polyline> region, double step, double tolerance, ICollection<string>? warnings)
    {
        warnings?.Add("Region fill: Inside Offsets needs islands; Outside Offsets is used.");
        return OutsideOffsets(region, step, tolerance);
    }

    /// <summary>The boundary of the region as fill pieces (outer rings and rings around islands).</summary>
    public static List<FillPiece> Boundary(IReadOnlyList<Polyline> region, double tolerance) => Pieces(region, tolerance);

    private static List<FillPiece> Pieces(IEnumerable<Polyline> shapes, double tolerance)
    {
        var list = shapes.ToList();
        var pieces = new List<FillPiece>();
        foreach (var (outer, holes) in Shapes2D.Nest(list, tolerance))
        {
            pieces.Add(new FillPiece(outer, false));
            pieces.AddRange(holes.Select(h => new FillPiece(h, true)));
        }
        return pieces;
    }

    /// <summary>Rings of the region shrunk by k * step, innermost first; the last one is the region boundary.</summary>
    private static List<FillPiece> OutsideOffsets(IReadOnlyList<Polyline> region, double step, double tolerance)
    {
        var rings = new List<List<FillPiece>>();
        for (var k = 0; k < MaxRings; k++)
        {
            var shapes = k == 0 ? region.ToList() : Shapes2D.Offset(region, -k * step, tolerance);
            if (shapes.Count == 0) break;
            rings.Add(Pieces(shapes, tolerance));
        }
        rings.Reverse();
        return rings.SelectMany(r => r).ToList();
    }

    private static (List<Polyline> Outers, List<Polyline> Islands) Split(IReadOnlyList<Polyline> region, double tolerance)
    {
        var groups = Shapes2D.Nest(region, tolerance);
        return (groups.Select(g => g.Outer).ToList(), groups.SelectMany(g => g.Holes).ToList());
    }

    private static double TotalArea(IEnumerable<Polyline> shapes) => shapes.Sum(s => Math.Abs(Shapes2D.SignedArea(s)));

    /// <summary>Island rings growing outwards, clipped to the region; the island outlines come first.</summary>
    private static List<FillPiece> InsideOffsets(IReadOnlyList<Polyline> region, double step, double tolerance)
    {
        var (outers, islands) = Split(region, tolerance);
        var pieces = islands.Select(i => new FillPiece(i, true)).ToList();
        for (var j = 1; j < MaxRings; j++)
        {
            var grown = Shapes2D.Offset(islands, j * step, tolerance);
            if (TotalArea(Shapes2D.Difference(outers, grown, tolerance)) < 1e-9) break;
            pieces.AddRange(Shapes2D.ClipLines(grown, region, tolerance).Select(p => new FillPiece(p, true)));
        }
        return pieces;
    }

    private static List<FillPiece> Both(IReadOnlyList<Polyline> region, double step, double tolerance)
    {
        var (outers, islands) = Split(region, tolerance);
        var eps = tolerance;
        var inner = new List<FillPiece>();                       // island rings, kept where nearer to the island
        inner.AddRange(islands.Select(i => new FillPiece(i, true)));
        for (var j = 1; j < MaxRings; j++)
        {
            var allowed = Shapes2D.Offset(outers, -(j * step - eps), tolerance);
            if (allowed.Count == 0) break;
            var grown = Shapes2D.Offset(islands, j * step, tolerance);
            var kept = Shapes2D.ClipLines(grown, allowed, tolerance);
            if (kept.Count == 0) break;
            inner.AddRange(kept.Select(p => new FillPiece(p, true)));
        }
        var outside = new List<List<FillPiece>>();              // wall rings, kept where nearer to the wall
        for (var k = 1; k < MaxRings; k++)
        {
            var ring = Shapes2D.Offset(outers, -k * step, tolerance);
            if (ring.Count == 0) break;
            var allowed = Shapes2D.Difference(outers, Shapes2D.Offset(islands, k * step - eps, tolerance), tolerance);
            var kept = Shapes2D.ClipLines(ring, allowed, tolerance);
            if (kept.Count == 0) break;
            outside.Add(kept.Select(p => new FillPiece(p, false)).ToList());
        }
        outside.Reverse();
        var result = inner.Concat(outside.SelectMany(r => r)).ToList();
        result.AddRange(outers.Select(o => new FillPiece(o, false)));
        return result;
    }

    /// <summary>Zigzag scanlines along X (or along Y when vertical), `step` apart or less, clipped to the region.</summary>
    private static List<FillPiece> Hatch(IReadOnlyList<Polyline> region, double step, double tolerance, bool vertical)
    {
        var box = Box3.FromPoints(region.SelectMany(r => r.Flatten(tolerance)));
        var (lo, hi) = vertical ? (box.Min.X, box.Max.X) : (box.Min.Y, box.Max.Y);
        var (from, to) = vertical ? (box.Min.Y - 1, box.Max.Y + 1) : (box.Min.X - 1, box.Max.X + 1);
        var rows = Math.Max(1, (int)Math.Ceiling((hi - lo) / step - 1e-9));
        var pieces = new List<FillPiece>();
        for (var i = 0; i <= rows; i++)
        {
            var at = rows == 0 ? lo : lo + (hi - lo) * i / rows;
            var line = new Polyline();
            line.Points.Add(vertical ? new PolyPoint(at, from) : new PolyPoint(from, at));
            line.Points.Add(vertical ? new PolyPoint(at, to) : new PolyPoint(to, at));
            double Along(Polyline p) => vertical ? p.Points[0].Y : p.Points[0].X;
            var segments = Shapes2D.ClipLines(new[] { line }, region, tolerance)
                .Select(p => Along(p) <= (vertical ? p.Points[^1].Y : p.Points[^1].X) ? p : Shapes2D.Reverse(p))
                .OrderBy(Along).ToList();
            if (i % 2 == 1) segments = segments.Select(Shapes2D.Reverse).Reverse().ToList();
            pieces.AddRange(segments.Select(p => new FillPiece(p, false)));
        }
        return pieces;
    }
}
