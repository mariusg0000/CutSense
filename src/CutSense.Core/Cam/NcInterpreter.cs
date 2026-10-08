// WHAT: Basic gcode interpreter for the NC File MOP (cam-ncfile-backplot.md): turns G0, G1, G2 and G3
// (centre or R form, helix through Z) into toolpath moves for display; everything else is skipped.
// HOW: Modal state is only motion mode, distance mode (G90/G91) and arc centre mode (G90.1/G91.1), seeded
// by the MOP options. The tool starts at the origin. Known harmless words (M, T, S, F, units, offsets,
// G4, G17, G54..G59) are ignored; the first line holding anything else is reported once. Only the XY plane
// is drawn. With expandCycles (simulator), G81/G82/G83 with G98/G99 and G80 become rapid/feed moves
// (dwell, Q-less G83 and incremental mode are not modelled: G83 without Q acts as G81); moves carry
// their source line and the active T word.
using System.Globalization;
using System.Text.RegularExpressions;
using CutSense.Core.Geometry;

namespace CutSense.Core.Cam;

public enum NcArcCenterMode { Relative, Absolute }

public enum NcDistanceMode { Absolute, Relative }

public static class NcInterpreter
{
    private static readonly Regex Comments = new(@"\([^)]*\)|;.*$", RegexOptions.Compiled);
    private static readonly Regex Words = new(@"([A-Za-z])\s*([-+]?(?:\d+\.?\d*|\.\d+))", RegexOptions.Compiled);
    private static readonly HashSet<string> Ignored = new() { "4", "17", "20", "21", "40", "41", "42", "43", "49", "54", "55", "56", "57", "58", "59", "61", "64", "94", "95", "98", "99" };

    /// <summary>Moves of `text`; the first line that cannot be interpreted is added to `path.Warnings`.</summary>
    public static Toolpath Parse(string text, NcDistanceMode distance, NcArcCenterMode arcCenter, bool expandCycles = false)
    {
        var path = new Toolpath();
        var at = new Point3(0, 0, 0);
        path.Moves.Add(new Move(MoveType.Rapid, at, at, FeedKind.None));
        var absolute = distance == NcDistanceMode.Absolute;
        var absoluteCentre = arcCenter == NcArcCenterMode.Absolute;
        string? motion = null;
        var tool = 0;
        var returnToInitial = true;
        var lineNo = 0;
        var reported = false;
        double cycleR = 0, cycleZ = 0, cycleQ = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNo++;
            var line = Comments.Replace(raw, "").Trim();
            if (line.Length == 0 || line[0] == '%') continue;
            var axes = new Dictionary<char, double>();
            var unknown = false;
            foreach (Match w in Words.Matches(line))
            {
                var letter = char.ToUpperInvariant(w.Groups[1].Value[0]);
                var number = w.Groups[2].Value;
                var value = double.Parse(number, CultureInfo.InvariantCulture);
                if (letter == 'G')
                {
                    var code = value.ToString("0.#", CultureInfo.InvariantCulture);
                    switch (code)
                    {
                        case "0" or "1" or "2" or "3": motion = code; break;
                        case "80": motion = null; break;
                        case "81" or "82" or "83" when expandCycles: motion = code; break;
                        case "98" or "99" when expandCycles: returnToInitial = code == "98"; break;
                        case "90": absolute = true; break;
                        case "91": absolute = false; break;
                        case "90.1": absoluteCentre = true; break;
                        case "91.1": absoluteCentre = false; break;
                        default: unknown |= !Ignored.Contains(code); break;
                    }
                }
                else if (letter == 'T') tool = (int)value;
                else if (letter is 'X' or 'Y' or 'Z' or 'I' or 'J' or 'R' or 'Q') axes[letter] = value;
            }
            if (unknown && !reported)
            {
                reported = true;
                path.Warnings.Add($"Line {lineNo} is not interpreted and not drawn: {line}");
            }
            if (motion is null || !(axes.ContainsKey('X') || axes.ContainsKey('Y') || axes.ContainsKey('Z'))) continue;

            Point3 Target(Point3 from) => new(
                axes.TryGetValue('X', out var x) ? (absolute ? x : from.X + x) : from.X,
                axes.TryGetValue('Y', out var y) ? (absolute ? y : from.Y + y) : from.Y,
                axes.TryGetValue('Z', out var z) ? (absolute ? z : from.Z + z) : from.Z);
            var to = Target(at);
            if (motion is "81" or "82" or "83")
            {
                if (axes.TryGetValue('R', out var r)) cycleR = r;
                if (axes.TryGetValue('Z', out var z)) cycleZ = z;
                if (axes.TryGetValue('Q', out var q)) cycleQ = q;
                var initial = at.Z;
                var hole = new Point3(to.X, to.Y, 0);
                path.Moves.Add(new Move(MoveType.Rapid, new Point3(hole.X, hole.Y, at.Z), new Point3(hole.X, hole.Y, at.Z), FeedKind.None, Line: lineNo, Tool: tool));
                AddCycle(path, hole, cycleR, cycleZ, motion == "83" ? cycleQ : 0, lineNo, tool);
                var back = returnToInitial ? Math.Max(initial, cycleR) : cycleR;
                path.Moves.Add(new Move(MoveType.Rapid, new Point3(hole.X, hole.Y, back), new Point3(hole.X, hole.Y, back), FeedKind.None, Line: lineNo, Tool: tool));
                at = new Point3(hole.X, hole.Y, back);
                continue;
            }
            if (motion == "0") path.Moves.Add(new Move(MoveType.Rapid, to, to, FeedKind.None, Line: lineNo, Tool: tool));
            else if (motion == "1") path.Moves.Add(new Move(MoveType.Line, to, to, FeedKind.Cut, Line: lineNo, Tool: tool));
            else
            {
                var ccw = motion == "3";
                var centre = ArcCentre(at, to, ccw, axes, absoluteCentre);
                if (centre is null)
                {
                    if (!reported)
                    {
                        reported = true;
                        path.Warnings.Add($"Line {lineNo} is not interpreted and not drawn: {line}");
                    }
                    path.Moves.Add(new Move(MoveType.Line, to, to, FeedKind.Cut, Line: lineNo, Tool: tool));
                }
                else path.Moves.Add(new Move(ccw ? MoveType.ArcCcw : MoveType.ArcCw, to, new Point3(centre.Value.X, centre.Value.Y, to.Z), FeedKind.Cut, Line: lineNo, Tool: tool));
            }
            at = to;
        }
        return path;
    }

    /// <summary>Rapid to R, then feed to Z (in pecks of q, each returning to R, when q > 0).</summary>
    private static void AddCycle(Toolpath path, Point3 hole, double r, double z, double q, int line, int tool)
    {
        Point3 P(double zz) => new(hole.X, hole.Y, zz);
        void Add(MoveType type, double zz) => path.Moves.Add(new Move(type, P(zz), P(zz), type == MoveType.Rapid ? FeedKind.None : FeedKind.Plunge, Line: line, Tool: tool));
        Add(MoveType.Rapid, r);
        var depth = r;
        while (depth > z + 1e-9)
        {
            var next = q > 0 ? Math.Max(depth - q, z) : z;
            if (depth < r) Add(MoveType.Rapid, depth);
            Add(MoveType.Line, next);
            if (next > z + 1e-9) Add(MoveType.Rapid, r);
            depth = next;
        }
    }

    private static (double X, double Y)? ArcCentre(Point3 from, Point3 to, bool ccw, Dictionary<char, double> axes, bool absoluteCentre)
    {
        if (axes.TryGetValue('I', out var i) | axes.TryGetValue('J', out var j))
        {
            return absoluteCentre ? (i, j) : (from.X + i, from.Y + j);
        }
        if (!axes.TryGetValue('R', out var r)) return null;
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var d = Math.Sqrt(dx * dx + dy * dy);
        if (d < 1e-12 || Math.Abs(r) < d / 2 - 1e-9) return null;
        var h = Math.Sqrt(Math.Max(r * r - d * d / 4, 0));
        var side = (ccw ? 1.0 : -1.0) * (r > 0 ? 1.0 : -1.0);
        return ((from.X + to.X) / 2 + side * h * -dy / d, (from.Y + to.Y) / 2 + side * h * dx / d);
    }
}
