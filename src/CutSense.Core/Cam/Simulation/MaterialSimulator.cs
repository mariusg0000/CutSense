// WHAT: Removes material from a StockHeightmap by sweeping the tool along the moves of an interpreted gcode
// program (cam-simulator.md); reports the cells changed since the last look and rapid moves that went through
// material.
// HOW: Every move is cut into steps of at most half a cell (arcs first split with a 0.01 mm chord tolerance,
// Z linear along the move) and the tool profile is stamped at each step: a cell's Z becomes the lowest of its
// Z and tool-tip Z + profile height at the cell's distance from the axis. Profiles: EndMill and BullNose flat
// (no corner radius in the tool data), BallNose spherical, VCutter by included angle, Drill 118 degree tip.
// Moves without a known tool (T word not found) are not cut and the T number is listed in MissingTools.
// AdvanceTo goes forward incrementally; a smaller index resets and replays from the start.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam.Simulation;

/// <summary>Cutting shape of a tool: diameter, profile and V cutter included angle in degrees.</summary>
public sealed record SimTool(double Diameter, ToolProfile Profile, double VeeAngle = 0)
{
    /// <summary>Height of the cutting surface above the tool tip at distance `r` from the axis.</summary>
    public double Rise(double r)
    {
        var radius = Diameter / 2;
        switch (Profile)
        {
            case ToolProfile.BallNose:
                return radius - Math.Sqrt(Math.Max(radius * radius - r * r, 0));
            case ToolProfile.VCutter:
                var half = (VeeAngle > 0 ? VeeAngle : 90) * Math.PI / 360;
                return r / Math.Tan(half);
            case ToolProfile.Drill:
                return r / Math.Tan(59 * Math.PI / 180);
            default:
                return 0;
        }
    }
}

public sealed class MaterialSimulator
{
    private const double ChordTolerance = 0.01;
    private readonly IReadOnlyList<Move> _moves;
    private readonly Func<int, SimTool?> _toolFor;
    private readonly HashSet<int> _missing = new();
    private int _done = -1;
    private Point3 _at;
    private int _x0, _y0, _x1, _y1;
    private bool _dirty;

    public MaterialSimulator(Stock stock, IReadOnlyList<Move> moves, Func<int, SimTool?> toolFor, int cellsLong)
    {
        Map = new StockHeightmap(stock, cellsLong);
        _moves = moves;
        _toolFor = toolFor;
        Reset();
    }

    public StockHeightmap Map { get; }

    /// <summary>Index of the last applied move, -1 at the start.</summary>
    public int Position => _done;

    public Point3 ToolPosition => _at;

    public int ToolNumber { get; private set; }

    /// <summary>Shape of the active tool; null before the first move or when its data is missing.</summary>
    public SimTool? CurrentTool { get; private set; }

    /// <summary>T numbers met on moves that have no tool data; those moves were not cut.</summary>
    public IReadOnlyCollection<int> MissingTools => _missing;

    /// <summary>Source lines of rapid moves that went through material, in order.</summary>
    public List<int> RapidHits { get; } = new();

    public void Reset()
    {
        Map.Reset();
        _done = -1;
        _at = new Point3(0, 0, 0);
        ToolNumber = 0;
        CurrentTool = null;
        _missing.Clear();
        RapidHits.Clear();
        _dirty = true;
        (_x0, _y0, _x1, _y1) = (0, 0, Map.Nx - 1, Map.Ny - 1);
    }

    /// <summary>Applies the moves up to `moveIndex` inclusive (clamped to the last move).</summary>
    public void AdvanceTo(int moveIndex)
    {
        moveIndex = Math.Min(moveIndex, _moves.Count - 1);
        if (moveIndex < _done) Reset();
        while (_done < moveIndex) Apply(_moves[++_done]);
    }

    /// <summary>The changed cell range since the last call (inclusive), or null when nothing changed.</summary>
    public (int X0, int Y0, int X1, int Y1)? TakeDirty()
    {
        if (!_dirty) return null;
        _dirty = false;
        return (_x0, _y0, _x1, _y1);
    }

    private void Apply(Move m)
    {
        var from = _at;
        _at = m.End;
        if (m.Tool != 0) ToolNumber = m.Tool;
        if (m.Type is not (MoveType.Rapid or MoveType.Line or MoveType.ArcCw or MoveType.ArcCcw)) return;
        var tool = CurrentTool = _toolFor(ToolNumber);
        if (tool is null)
        {
            _missing.Add(ToolNumber);
            return;
        }
        var rapid = m.Type == MoveType.Rapid;
        var hit = false;
        foreach (var p in Samples(from, m, Math.Max(Map.Cell / 2, 1e-6)))
            hit |= Stamp(tool, p, rapid);
        if (hit && rapid) RapidHits.Add(m.Line);
    }

    private static IEnumerable<Point3> Samples(Point3 from, Move m, double step)
    {
        if (!m.IsArc)
        {
            var n = Math.Max(1, (int)Math.Ceiling(from.DistanceTo(m.End) / step));
            for (var i = 1; i <= n; i++) yield return Lerp(from, m.End, (double)i / n);
            yield break;
        }
        var r = Math.Sqrt((from.X - m.Center.X) * (from.X - m.Center.X) + (from.Y - m.Center.Y) * (from.Y - m.Center.Y));
        var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
        var sweep = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X) - a0;
        if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
        else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
        var chord = r > ChordTolerance ? 2 * Math.Acos(1 - ChordTolerance / r) : Math.PI;
        var count = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / chord));
        var prev = from;
        for (var i = 1; i <= count; i++)
        {
            var t = (double)i / count;
            var a = a0 + sweep * t;
            var next = new Point3(m.Center.X + r * Math.Cos(a), m.Center.Y + r * Math.Sin(a), from.Z + (m.End.Z - from.Z) * t);
            var n = Math.Max(1, (int)Math.Ceiling(prev.DistanceTo(next) / step));
            for (var k = 1; k <= n; k++) yield return Lerp(prev, next, (double)k / n);
            prev = next;
        }
    }

    private static Point3 Lerp(Point3 a, Point3 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

    /// <summary>Cuts (or, for a rapid, only checks and flags) at `p`; true when material was reached.</summary>
    private bool Stamp(SimTool tool, Point3 p, bool rapid)
    {
        if (p.Z >= Map.Top) return false;
        var radius = tool.Diameter / 2;
        var ix0 = Math.Max(0, (int)Math.Floor((p.X - radius - Map.X0) / Map.Cell));
        var ix1 = Math.Min(Map.Nx - 1, (int)Math.Floor((p.X + radius - Map.X0) / Map.Cell));
        var iy0 = Math.Max(0, (int)Math.Floor((p.Y - radius - Map.Y0) / Map.Cell));
        var iy1 = Math.Min(Map.Ny - 1, (int)Math.Floor((p.Y + radius - Map.Y0) / Map.Cell));
        var hit = false;
        for (var iy = iy0; iy <= iy1; iy++)
        {
            var dy = Map.CellY(iy) - p.Y;
            for (var ix = ix0; ix <= ix1; ix++)
            {
                var dx = Map.CellX(ix) - p.X;
                var r = Math.Sqrt(dx * dx + dy * dy);
                if (r > radius) continue;
                var z = Math.Max(p.Z + tool.Rise(r), Map.Bottom);
                var i = iy * Map.Nx + ix;
                if (z >= Map.Z[i] - 1e-6) continue;
                hit = true;
                if (rapid) { Map.Flag[i] = 1; continue; }
                Map.Z[i] = (float)z;
                Touch(ix, iy);
            }
        }
        return hit;
    }

    private void Touch(int ix, int iy)
    {
        if (!_dirty) { (_x0, _y0, _x1, _y1) = (ix, iy, ix, iy); _dirty = true; return; }
        _x0 = Math.Min(_x0, ix); _y0 = Math.Min(_y0, iy);
        _x1 = Math.Max(_x1, ix); _y1 = Math.Max(_y1, iy);
    }

    /// <summary>
    /// Tool for a T number: the library tool with that Index (first library holding it), else `fallback`
    /// (the MOP tool), else null.
    /// </summary>
    public static SimTool? ResolveTool(int number, IEnumerable<ToolLibrary> libraries, SimTool? fallback)
    {
        var tool = libraries.Select(l => l.Find(number)).FirstOrDefault(t => t is not null && t.Diameter > 0);
        return tool is null ? fallback : new SimTool(tool.Diameter, tool.Profile, tool.VeeAngle);
    }
}
