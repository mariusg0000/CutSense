// WHAT: Basic gcode interpreter for the NC File MOP (cam-ncfile-backplot.md): turns G0, G1, G2 and G3
// (centre or R form, helix through Z) into toolpath moves for display; everything else is skipped.
// HOW: Modal state is only motion mode, distance mode (G90/G91) and arc centre mode (G90.1/G91.1), seeded
// by the MOP options. The tool starts at the origin. Known harmless words (M, T, S, F, units, offsets,
// G4, G17, G54..G59) are ignored; the first line holding anything else is reported once. Only the XY plane
// is drawn.
using System.Globalization;
using System.Text.RegularExpressions;
using CamAll.Core.Geometry;

namespace CamAll.Core.Cam;

public enum NcArcCenterMode { Relative, Absolute }

public enum NcDistanceMode { Absolute, Relative }

public static class NcInterpreter
{
    private static readonly Regex Comments = new(@"\([^)]*\)|;.*$", RegexOptions.Compiled);
    private static readonly Regex Words = new(@"([A-Za-z])\s*([-+]?(?:\d+\.?\d*|\.\d+))", RegexOptions.Compiled);
    private static readonly HashSet<string> Ignored = new() { "4", "17", "20", "21", "40", "41", "42", "43", "49", "54", "55", "56", "57", "58", "59", "61", "64", "94", "95", "98", "99" };

    /// <summary>Moves of `text`; the first line that cannot be interpreted is added to `path.Warnings`.</summary>
    public static Toolpath Parse(string text, NcDistanceMode distance, NcArcCenterMode arcCenter)
    {
        var path = new Toolpath();
        var at = new Point3(0, 0, 0);
        path.Moves.Add(new Move(MoveType.Rapid, at, at, FeedKind.None));
        var absolute = distance == NcDistanceMode.Absolute;
        var absoluteCentre = arcCenter == NcArcCenterMode.Absolute;
        string? motion = null;
        var lineNo = 0;
        var reported = false;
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
                        case "90": absolute = true; break;
                        case "91": absolute = false; break;
                        case "90.1": absoluteCentre = true; break;
                        case "91.1": absoluteCentre = false; break;
                        default: unknown |= !Ignored.Contains(code); break;
                    }
                }
                else if (letter is 'X' or 'Y' or 'Z' or 'I' or 'J' or 'R') axes[letter] = value;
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
            if (motion == "0") path.Moves.Add(new Move(MoveType.Rapid, to, to, FeedKind.None));
            else if (motion == "1") path.Moves.Add(new Move(MoveType.Line, to, to, FeedKind.Cut));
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
                    path.Moves.Add(new Move(MoveType.Line, to, to, FeedKind.Cut));
                }
                else path.Moves.Add(new Move(ccw ? MoveType.ArcCcw : MoveType.ArcCw, to, new Point3(centre.Value.X, centre.Value.Y, to.Z), FeedKind.Cut));
            }
            at = to;
        }
        return path;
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
