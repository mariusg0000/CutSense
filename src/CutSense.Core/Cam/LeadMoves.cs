// WHAT: Lead-in and lead-out moves of Profile and Pocket (cam-toolpath-features.md): a Spiral entry
// that descends along the toolpath itself, and Tangent arcs that meet the toolpath start (or leave
// its end) tangentially on the waste side.
// HOW: Spiral works on closed contours only. With Spiral Angle 0 the contour is followed once while Z
// falls from the previous level to the new one (the last level adds a flat pass). With an angle the
// ramp falls at that angle for as many circuits as needed, then the contour is finished and one full
// flat pass follows, so every level ends at the contour start. Tangent arcs are quarter circles; with
// an entry angle the arc is extended to full turns so it descends at that angle (never steeper).
// Lead-out arcs are flat. Spiral lead-out is not supported and acts as None.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public readonly record struct LeadSettings(LeadMoveType Type, double SpiralAngle, double TangentRadius)
{
    public bool IsActive => Type != LeadMoveType.None;

    public static LeadSettings ReadIn(MopContext c) => new(c.GetEnum<LeadMoveType>(MopProp.LeadInType),
        c.GetDouble(MopProp.LeadInSpiralAngle), c.GetDouble(MopProp.LeadInTangentRadius));

    public static LeadSettings ReadOut(MopContext c) => new(c.GetEnum<LeadMoveType>(MopProp.LeadOutType),
        c.GetDouble(MopProp.LeadOutSpiralAngle), c.GetDouble(MopProp.LeadOutTangentRadius));
}

/// <summary>What the caller still has to do after an entry: cut the flat pass, nothing (flat pass included), or nothing and no lead out (angle-0 spiral between levels).</summary>
public enum LeadInResult { NeedsFlatPass, Done, Ramped }

public static class LeadMoves
{
    /// <summary>
    /// Entry to the contour at `z` coming from `previousZ`; the tool ends at the contour start at `z`.
    /// </summary>
    public static LeadInResult LeadIn(PathWriter w, Polyline shape, double previousZ, double z, bool isLastLevel,
        LeadSettings lead, bool wasteLeft, ICollection<string> warnings)
    {
        var start = shape.Points[0].Position;
        if (lead.Type == LeadMoveType.Tangent && lead.TangentRadius > 0)
        {
            TangentIn(w, shape, previousZ, z, lead, wasteLeft);
            return LeadInResult.NeedsFlatPass;
        }
        if (lead.Type == LeadMoveType.Tangent) Warn(warnings, "Lead In: the tangent radius must be positive; a plunge is used.");
        if (lead.Type == LeadMoveType.Spiral && !shape.Closed)
        {
            Warn(warnings, "Lead In: a spiral entry needs a closed shape; a plunge is used for open shapes.");
        }
        else if (lead.Type == LeadMoveType.Spiral)
        {
            return SpiralIn(w, shape, previousZ, z, isLastLevel, lead.SpiralAngle);
        }
        w.LinkTo(start, z, lead.IsActive);
        return LeadInResult.NeedsFlatPass;
    }

    private static void Warn(ICollection<string> warnings, string message)
    {
        if (!warnings.Contains(message)) warnings.Add(message);
    }

    /// <summary>Flat arc leaving the contour end at its current Z; no-op for None and Spiral.</summary>
    public static void LeadOut(PathWriter w, Polyline shape, LeadSettings lead, bool wasteLeft)
    {
        if (lead.Type != LeadMoveType.Tangent || lead.TangentRadius <= 0) return;
        var seg = shape.GetSegment(shape.SegmentCount - 1);
        var end = w.Current ?? seg.End;
        var (dx, dy) = seg.EndTangent;
        var (nx, ny) = wasteLeft ? (-dy, dx) : (dy, -dx);
        var r = lead.TangentRadius;
        var center = new Point3(end.X + nx * r, end.Y + ny * r, end.Z);
        Sweep(w, center, r, Math.Atan2(end.Y - center.Y, end.X - center.X), wasteLeft ? Math.PI / 2 : -Math.PI / 2,
            end.Z, end.Z, FeedKind.LeadOut);
    }

    private static LeadInResult SpiralIn(PathWriter w, Polyline shape, double previousZ, double z, bool isLastLevel, double angle)
    {
        var start = shape.Points[0].Position;
        w.LinkTo(start, previousZ);
        if (angle <= 0)
        {
            w.Follow(shape, previousZ, z, FeedKind.LeadIn);
            if (!isLastLevel) return LeadInResult.Ramped;
            w.Follow(shape, z, FeedKind.Cut);
            return LeadInResult.Done;
        }
        var slope = Math.Tan(Math.Min(angle, 89) * Math.PI / 180);
        var loop = shape.Length;
        var remaining = (previousZ - z) / slope;
        var zNow = previousZ;
        while (remaining > loop + 1e-9)
        {
            var next = zNow - loop * slope;
            w.Follow(shape, zNow, next, FeedKind.LeadIn);
            zNow = next;
            remaining -= loop;
        }
        var (head, tail) = shape.SplitAt(remaining);
        w.Follow(head, zNow, z, FeedKind.LeadIn);
        w.Follow(tail, z, FeedKind.Cut);
        w.Follow(shape, z, FeedKind.Cut);
        return LeadInResult.Done;
    }

    private static void TangentIn(PathWriter w, Polyline shape, double previousZ, double z, LeadSettings lead, bool wasteLeft)
    {
        var start = shape.Points[0].Position;
        var (dx, dy) = shape.GetSegment(0).StartTangent;
        var (nx, ny) = wasteLeft ? (-dy, dx) : (dy, -dx);
        var r = lead.TangentRadius;
        var center = new Point3(start.X + nx * r, start.Y + ny * r, z);
        var sign = wasteLeft ? 1 : -1;
        var sweep = Math.PI / 2;
        var zFrom = z;
        if (lead.SpiralAngle > 0)
        {
            var slope = Math.Tan(Math.Min(lead.SpiralAngle, 89) * Math.PI / 180);
            sweep = Math.Max(sweep, (previousZ - z) / slope / r);
            zFrom = previousZ;
        }
        var endAngle = Math.Atan2(start.Y - center.Y, start.X - center.X);
        var startAngle = endAngle - sign * sweep;
        var from = new Point3(center.X + r * Math.Cos(startAngle), center.Y + r * Math.Sin(startAngle), zFrom);
        w.LinkTo(from, zFrom, true);
        Sweep(w, center, r, startAngle, sign * sweep, zFrom, z, FeedKind.LeadIn);
    }

    /// <summary>Arc moves of at most 90 degrees each around `center`, Z changing linearly.</summary>
    private static void Sweep(PathWriter w, Point3 center, double r, double startAngle, double sweep,
        double zStart, double zEnd, FeedKind feed)
    {
        var chunks = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
        for (var i = 1; i <= chunks; i++)
        {
            var a = startAngle + sweep * i / chunks;
            var z = zStart + (zEnd - zStart) * i / chunks;
            w.Arc(new Point3(center.X + r * Math.Cos(a), center.Y + r * Math.Sin(a), z),
                new Point3(center.X, center.Y, z), sweep > 0, feed);
        }
    }
}
