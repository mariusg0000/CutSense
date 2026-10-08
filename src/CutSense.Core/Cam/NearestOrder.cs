// WHAT: Nearest-neighbour ordering of toolpath items (holes, engraving shapes) for the
// Optimisation Mode of a MOP.
// HOW: Starts near the MOP's Start Point (or at the first item) and repeatedly takes the item whose
// first point is closest to where the previous one ended.
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

public static class NearestOrder
{
    public static List<T> Sort<T>(IEnumerable<T> items, Func<T, Point3> first, Func<T, Point3> last, Point3? start)
    {
        var rest = items.ToList();
        var ordered = new List<T>();
        if (rest.Count == 0) return ordered;
        var at = start ?? first(rest[0]);
        while (rest.Count > 0)
        {
            var next = rest.MinBy(i => first(i).DistanceTo(at))!;
            rest.Remove(next);
            ordered.Add(next);
            at = last(next);
        }
        return ordered;
    }
}
