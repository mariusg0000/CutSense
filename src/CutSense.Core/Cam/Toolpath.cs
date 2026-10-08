// WHAT: The toolpath model shared by all generators and the post processor: a sequence of moves of
// the tool centre (rapid, line, arc) with the kind of feedrate each cutting move uses, plus the
// warnings of the generation. PathWriter builds it and implements the linking rules between paths.
// HOW: A move starts where the previous one ended. Arc moves carry their centre (same Z as the end
// point unless the arc is a helix). Linking follows the common MOP rules: a transition shorter than
// Max Crossover Distance times the tool diameter stays at depth and cuts across at the Stepover
// feedrate; anything longer, or a Max Crossover Distance of 0, retracts to the Clearance Plane,
// rapids over and plunges at the Plunge Feedrate.
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

/// <summary>Drill: a canned cycle at End's XY; Script: text emitted as is (Custom Script of a drill hole).</summary>
public enum MoveType { Rapid, Line, ArcCw, ArcCcw, Drill, Script }

public enum FeedKind { None, Cut, Plunge, Stepover, LeadIn, LeadOut }

/// <summary>Canned drilling cycle: hole bottom Z, retract (R) Z, peck depth (0 = none) and dwell (0 = none).</summary>
public sealed record DrillCycle(double Bottom, double Retract, double Peck, double Dwell);

/// <summary>
/// One tool move. A Drill move starts and ends at clearance height above the hole (End is where the
/// tool is afterwards); a Script move leaves the tool where it was and carries its text in Script.
/// Line (1-based source line) and Tool (T word) are set only for moves read from gcode; 0 = unknown.
/// </summary>
public readonly record struct Move(MoveType Type, Point3 End, Point3 Center, FeedKind Feed, DrillCycle? Cycle = null, string? Script = null, int Line = 0, int Tool = 0)
{
    public bool IsArc => Type is MoveType.ArcCw or MoveType.ArcCcw;
}

public sealed class Toolpath
{
    public List<Move> Moves { get; } = new();
    public List<string> Warnings { get; } = new();

    /// <summary>When set, the post processor writes this text instead of the moves (NC File MOP).</summary>
    public string? VerbatimText { get; set; }

    /// <summary>A second toolpath cut with another tool after this one (V-Carve flat clearing); null when none.</summary>
    public Toolpath? FollowUp { get; set; }

    /// <summary>Tool number of the library tool that cuts the `FollowUp` path.</summary>
    public int FollowUpTool { get; set; }

    /// <summary>Informational messages of the generation (depth limit, counts); not problems.</summary>
    public List<string> Info { get; } = new();

    /// <summary>Where the tool is after the last move; null before the first.</summary>
    public Point3? Current => Moves.Count > 0 ? Moves[^1].End : null;

    /// <summary>Length of the feed moves (everything except rapids).</summary>
    public double CutLength => LengthOf(m => m.Type is MoveType.Line or MoveType.ArcCw or MoveType.ArcCcw);

    /// <summary>3D length of the moves that satisfy `pick`.</summary>
    public double LengthOf(Func<Move, bool> pick)
    {
        double total = 0;
        Point3? at = null;
        foreach (var m in Moves)
        {
            if (at is { } from && pick(m))
                total += m.IsArc ? ArcLength(from, m) : from.DistanceTo(m.End);
            at = m.End;
        }
        return total;
    }

    private static double ArcLength(Point3 from, Move m)
    {
        var r = Math.Sqrt((from.X - m.Center.X) * (from.X - m.Center.X) + (from.Y - m.Center.Y) * (from.Y - m.Center.Y));
        var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
        var a1 = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X);
        var sweep = a1 - a0;
        if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
        else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
        var flat = Math.Abs(sweep) * r;
        return Math.Sqrt(flat * flat + (m.End.Z - from.Z) * (m.End.Z - from.Z));
    }
}

public sealed class PathWriter
{
    private readonly Toolpath _path;
    private readonly double _clearance;
    private readonly double _crossover;

    /// <param name="crossoverDistance">Max Crossover Distance in drawing units (fraction times tool diameter).</param>
    public PathWriter(Toolpath path, double clearancePlane, double crossoverDistance)
    {
        _path = path;
        _clearance = clearancePlane;
        _crossover = crossoverDistance;
    }

    public Point3? Current => _path.Current;

    public void Rapid(Point3 to) => _path.Moves.Add(new Move(MoveType.Rapid, to, to, FeedKind.None));

    public void Line(Point3 to, FeedKind feed) => _path.Moves.Add(new Move(MoveType.Line, to, to, feed));

    public void Arc(Point3 to, Point3 center, bool ccw, FeedKind feed) =>
        _path.Moves.Add(new Move(ccw ? MoveType.ArcCcw : MoveType.ArcCw, to, center, feed));

    /// <summary>
    /// Moves to the XY of `start` and down to `z`, retracting or crossing over as the rules say.
    /// `forceRetract` skips the crossover (used where the straight move would cross uncut stock).
    /// </summary>
    public void LinkTo(Point3 start, double z, bool forceRetract = false)
    {
        var target = new Point3(start.X, start.Y, z);
        if (Current is not { } cur)
        {
            Rapid(new Point3(start.X, start.Y, _clearance));
            Line(target, FeedKind.Plunge);
            return;
        }
        var distance = Math.Sqrt((cur.X - start.X) * (cur.X - start.X) + (cur.Y - start.Y) * (cur.Y - start.Y));
        if (!forceRetract && _crossover > 0 && distance <= _crossover && z <= cur.Z + 1e-9)
        {
            if (distance > 1e-9) Line(new Point3(start.X, start.Y, cur.Z), FeedKind.Stepover);
            if (z < cur.Z - 1e-9) Line(target, FeedKind.Plunge);
            return;
        }
        if (cur.Z < _clearance) Rapid(new Point3(cur.X, cur.Y, _clearance));
        Rapid(new Point3(start.X, start.Y, _clearance));
        Line(target, FeedKind.Plunge);
    }

    /// <summary>Follows the polyline segments at constant `z`, starting from its first point.</summary>
    public void Follow(Polyline path, double z, FeedKind feed) => Follow(path, z, z, feed);

    /// <summary>
    /// Follows the polyline while Z changes linearly with the path length from `zStart` to `zEnd`
    /// (a helix on arcs).
    /// </summary>
    public void Follow(Polyline path, double zStart, double zEnd, FeedKind feed)
    {
        var total = path.Length;
        var done = 0.0;
        foreach (var s in path.Segments)
        {
            done += s.Length;
            var z = total > 0 ? zStart + (zEnd - zStart) * done / total : zEnd;
            var end = new Point3(s.End.X, s.End.Y, z);
            if (s.IsArc)
            {
                var center = s.ToArc().Center;
                Arc(end, new Point3(center.X, center.Y, z), s.Bulge > 0, feed);
            }
            else if (Math.Abs(s.End.X - s.Start.X) > 1e-12 || Math.Abs(s.End.Y - s.Start.Y) > 1e-12)
            {
                Line(end, feed);
            }
        }
    }

    /// <summary>Drills a hole with a canned cycle from the clearance plane above `at`; the tool ends there.</summary>
    public void Drill(Point3 at, DrillCycle cycle)
    {
        var above = new Point3(at.X, at.Y, _clearance);
        Rapid(above);
        _path.Moves.Add(new Move(MoveType.Drill, above, above, FeedKind.Plunge, cycle));
    }

    /// <summary>Adds text for the post processor to emit unchanged; the tool position is unchanged.</summary>
    public void Script(string text)
    {
        var at = Current ?? new Point3(0, 0, _clearance);
        _path.Moves.Add(new Move(MoveType.Script, at, at, FeedKind.None, null, text));
    }

    /// <summary>Follows the polyline in 3D: each end point keeps its own Z plus `zOffset`.</summary>
    public void FollowSource(Polyline path, double zOffset, FeedKind feed)
    {
        foreach (var s in path.Segments)
        {
            var end = new Point3(s.End.X, s.End.Y, s.End.Z + zOffset);
            if (s.IsArc)
            {
                var c = s.ToArc().Center;
                Arc(end, new Point3(c.X, c.Y, end.Z), s.Bulge > 0, feed);
            }
            else if (s.End.DistanceTo(s.Start) > 1e-12) Line(end, feed);
        }
    }

    public void Retract()
    {
        if (Current is { } cur && cur.Z < _clearance) Rapid(new Point3(cur.X, cur.Y, _clearance));
    }
}
