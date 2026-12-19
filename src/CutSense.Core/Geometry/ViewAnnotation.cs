// WHAT: Pure screen-space layout of the annotation drawn on an agent screenshot: coordinate
// ticks along the bottom and left edges, the origin, a scale bar and entity number labels.
// HOW: Computed from the final ViewCamera only (no UI toolkit). Ticks, origin and scale bar
// exist for a top orthographic view; entity labels are computed for every view, by extent
// intersection in the top view and by projected centre elsewhere. Callers pass a non-null
// camera and entities and a positive major grid and scale, so Layout has no guards for those.
using System.Globalization;
using CutSense.Core.Model;

namespace CutSense.Core.Geometry;

public sealed record ViewAnnotation(
    IReadOnlyList<(double Position, double Value)> XTicks,
    IReadOnlyList<(double Position, double Value)> YTicks,
    (double X, double Y)? Origin,
    (double PixelLength, double Value, string Label)? ScaleBar,
    IReadOnlyList<(double X, double Y, int EntityId)> Labels,
    bool LabelsOmitted)
{
    /// <summary>Number of entity labels drawn.</summary>
    public int LabeledCount => Labels.Count;

    /// <summary>Formats a value invariantly, without trailing zeros and with at most 4 decimals.</summary>
    public static string FormatValue(double value)
    {
        var rounded = Math.Round(value, 4);
        return rounded == 0 ? "0" : rounded.ToString("0.####", CultureInfo.InvariantCulture);
    }

    public static ViewAnnotation Layout(
        ViewCamera camera,
        double majorGrid,
        Units units,
        IEnumerable<Entity> visibleEntities,
        IReadOnlyCollection<Entity> requested,
        bool labels = true)
    {
        var rect = camera.VisibleRect();
        var xTicks = Array.Empty<(double, double)>();
        var yTicks = Array.Empty<(double, double)>();
        (double X, double Y)? origin = null;
        (double PixelLength, double Value, string Label)? scaleBar = null;
        if (rect is { } r)
        {
            var step = TickStep(majorGrid, camera.Scale);
            xTicks = Ticks(r.MinX, r.MaxX, step, v => camera.Project(new Point3(v, r.MinY, 0)).X);
            yTicks = Ticks(r.MinY, r.MaxY, step, v => camera.Project(new Point3(r.MinX, v, 0)).Y);
            var (ox, oy, _) = camera.Project(Point3.Origin);
            if (ox >= 0 && ox <= camera.Width && oy >= 0 && oy <= camera.Height) origin = (ox, oy);
            var value = ScaleBarValue(0.2 * camera.Width, camera.Scale);
            var unit = units == Units.Inch ? "in" : "mm";
            scaleBar = (value * camera.Scale, value, $"{FormatValue(value)} {unit}");
        }

        if (!labels) return new ViewAnnotation(xTicks, yTicks, origin, scaleBar, Array.Empty<(double, double, int)>(), false);

        var requestedRefs = new HashSet<Entity>(requested);
        var inFrame = new List<(double X, double Y, Entity Entity)>();
        foreach (var e in visibleEntities)
        {
            var box = e.Extents();
            if (box.IsEmpty) continue;
            if (rect is { } vr
                && (box.Min.X > vr.MaxX || box.Max.X < vr.MinX || box.Min.Y > vr.MaxY || box.Max.Y < vr.MinY)) continue;
            var (sx, sy, _) = camera.Project(box.Center);
            if (rect is null && !(sx >= 0 && sx <= camera.Width && sy >= 0 && sy <= camera.Height)) continue;
            inFrame.Add((sx, sy, e));
        }
        var omitted = inFrame.Count > 100;
        var entityLabels = (omitted
                ? inFrame.Where(t => requestedRefs.Contains(t.Entity))
                : inFrame.AsEnumerable())
            .Select(t => (t.X, t.Y, t.Entity.Id)).ToList();
        return new ViewAnnotation(xTicks, yTicks, origin, scaleBar, entityLabels, omitted);
    }

    // WHAT: The smallest step majorGrid * {1,2,5} * 10^n spanning at least 80 px.
    // HOW: Direct nice-number math around p = 10^floor(log10(required)); 10*p always reaches it.
    private static double TickStep(double majorGrid, double scale)
    {
        var required = 80 / (majorGrid * scale);
        var p = Math.Pow(10, Math.Floor(Math.Log10(required)));
        if (p >= required * (1 - 1e-12)) return majorGrid * p;
        if (2 * p >= required * (1 - 1e-12)) return majorGrid * 2 * p;
        if (5 * p >= required * (1 - 1e-12)) return majorGrid * 5 * p;
        return majorGrid * 10 * p;
    }

    // WHAT: The largest {1,2,5} * 10^n fitting `maxPixels` (p itself always fits by construction).
    // HOW: Direct nice-number math around p = 10^floor(log10(maxUnits)).
    private static double ScaleBarValue(double maxPixels, double scale)
    {
        var maxUnits = maxPixels / scale;
        var p = Math.Pow(10, Math.Floor(Math.Log10(maxUnits)));
        if (5 * p <= maxUnits * (1 + 1e-12)) return 5 * p;
        if (2 * p <= maxUnits * (1 + 1e-12)) return 2 * p;
        return p;
    }

    private static (double Position, double Value)[] Ticks(double min, double max, double step, Func<double, double> screen)
    {
        var first = (long)Math.Ceiling(min / step - 1e-9);
        var last = (long)Math.Floor(max / step + 1e-9);
        var ticks = new List<(double, double)>();
        for (var k = first; k <= last; k++)
        {
            var value = k * step;
            if (value == 0) value = 0;
            ticks.Add((screen(value), value));
        }
        return ticks.ToArray();
    }
}
