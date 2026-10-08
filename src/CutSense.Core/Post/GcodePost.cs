// WHAT: The post processor engine (gcode-postprocessor.md, gcode-output.md): turns the toolpaths of a
// list of MOPs into gcode text by evaluating the sections and `$macros` of a PostDefinition.
// HOW: Evaluation is sequential, so output order equals evaluation order and the modal state is exact:
// `_last` holds the text last written per register and `_lastG` the last motion code; a modal macro
// (`$_x`, `$_g1`) writes only when its text differs, a coordinate set that is entirely unchanged
// writes no move. Moves are written in machine coordinates (the Part's, else the Machining's, origin
// subtracted from X and Y). Template lines that expand to nothing are dropped and spaces collapsed.
// The pipeline ends with Upper Case, line numbers and the line terminator.
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Post;

/// <summary>One MOP ready for posting: its toolpath and the tool in force (`ToolNumber` 0 = no tool change).</summary>
public sealed record MopJob(Part Part, Mop Mop, MopContext Context, Toolpath Path, int ToolNumber, ResolvedTool Tool);

public sealed record PostResult(string Text, List<string> Warnings);

public sealed partial class GcodePost
{
    private static readonly Regex Macro = MacroPattern();
    private static readonly Regex RegisterMacro = new("^(_?)([xyzabcijfrpq])(neg|abs)?$", RegexOptions.Compiled);
    private static readonly Regex GMacro = new("^(_?)g(0|1|2|3|81|82|83)$", RegexOptions.Compiled);
    private static readonly HashSet<string> FunctionMacros = new() { "check", "cuttercomp", "set", "spindle", "toolchange" };

    [GeneratedRegex(@"\{\$(?<n>-?[A-Za-z_]\w*(?:\.\w+)*)(?:\((?<a>[^)]*)\))?\}|\$(?<n>-?[A-Za-z_]\w*(?:\.\w+)*)(?:\((?<a>[^)]*)\))?")]
    private static partial Regex MacroPattern();

    private readonly Drawing _drawing;
    private readonly PostDefinition _post;
    private readonly IReadOnlyList<MopJob> _jobs;
    private readonly DateTime _now;
    private readonly Dictionary<string, string> _custom = new();
    private readonly NumberFormat _format;
    private readonly string _commentStart;
    private readonly string _commentEnd;
    private readonly List<string> _warnings = new();

    // Machine state.
    private readonly Dictionary<char, string> _last = new();
    private readonly double[] _pos = { double.NaN, double.NaN, double.NaN };
    private string? _lastG;
    private string? _spindle;
    private bool _inCycle;
    private bool _cutting;
    private MopJob? _job;
    private (int Number, ResolvedTool Tool)? _tool;
    private (int Number, ResolvedTool Tool)? _toolInContext;

    // The move being written: register values (NaN = not part of the move) and the arc angles.
    private readonly Dictionary<char, double> _move = new();
    private double _wrapRadius;
    private (double Start, double Sweep, double Radius, double K) _arc;

    private GcodePost(Drawing drawing, PostDefinition post, IReadOnlyList<MopJob> jobs, DateTime now)
    {
        _drawing = drawing;
        _post = post;
        _jobs = jobs;
        _now = now;
        _job = jobs.Count > 0 ? jobs[0] : null;
        _commentStart = post.Value("Options", "Comment", "(");
        _commentEnd = post.Value("Options", "End Comment", ")");
        var metric = drawing.Units == Units.Mm;
        var pattern = post.Value("Options", "Number Format", "");
        if (pattern == "") pattern = drawing.Machining.NumberFormat;
        if (pattern == "") pattern = metric ? "0.####" : "0.#####";
        _format = new NumberFormat(pattern);
        foreach (var (key, value) in post.Entries("Post Processor Macros")) _custom[key.ToLowerInvariant()] = value;
        foreach (var line in drawing.Machining.PostProcessorMacros.Replace("\r\n", "\n").Split('\n'))
        {
            var eq = line.IndexOf('=');
            if (eq > 0) _custom[line[..eq].Trim().TrimStart('$').ToLowerInvariant()] = line[(eq + 1)..].Trim();
        }
    }

    public static PostResult Produce(Drawing drawing, PostDefinition post, IReadOnlyList<MopJob> jobs, DateTime now)
    {
        var writer = new GcodePost(drawing, post, jobs, now);
        var text = writer.Finish(writer.Expand(post.Text("Post File")));
        return new PostResult(text, writer._warnings);
    }

    // ------------------------------------------------------------ expansion

    /// <summary>Expands a template line by line; lines that end up empty are dropped.</summary>
    private string Expand(string template)
    {
        var lines = new List<string>();
        foreach (var raw in template.Replace("\r\n", "\n").Split('\n'))
        {
            if (!raw.Contains('$')) { lines.Add(raw); continue; }
            foreach (var part in Replace(raw).Split('\n'))
            {
                var line = CollapseSpaces(part);
                if (line.Length > 0) lines.Add(line);
            }
        }
        return string.Join("\n", lines);
    }

    private static string CollapseSpaces(string s) => Regex.Replace(s, " {2,}", " ").Trim();

    private string Replace(string text) => Macro.Replace(text, m =>
    {
        var name = m.Groups["n"].Value;
        var args = m.Groups["a"].Success ? m.Groups["a"].Value : null;
        if (args is not null && !FunctionMacros.Contains(name.ToLowerInvariant()))
            return Eval(name, null) + "(" + args + ")";
        return Eval(name, args);
    });

    /// <summary>Custom text of headers and scripts: `|` starts a new line, macros are expanded.</summary>
    private string ExpandCustom(string text) => Expand(text.Replace('|', '\n'));

    private string Eval(string name, string? args)
    {
        var n = name.ToLowerInvariant();
        if (RegisterMacro.Match(n) is { Success: true } r)
            return Register(r.Groups[1].Length > 0, r.Groups[2].Value[0], r.Groups[3].Value);
        if (GMacro.Match(n) is { Success: true } g) return GCode(g.Groups[1].Length > 0, g.Groups[2].Value);
        var list = args is null ? new List<string>() : args.Split(',').Select(a => Replace(a).Trim()).ToList();
        var job = _job;
        switch (n)
        {
            case "header": return Expand(_post.Text("Header"));
            case "footer": return Expand(_post.Text("Footer"));
            case "mops": return Mops();
            case "blocks": return job is null ? "" : Blocks(job);
            case "comment": return _commentStart;
            case "endcomment": return _commentEnd;
            case "date": return _now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            case "cbfile.header": return ExpandCustom(_drawing.Machining.CustomFileHeader);
            case "cbfile.footer": return ExpandCustom(_drawing.Machining.CustomFileFooter);
            case "cbfile.name": return Safe(_drawing.Name);
            case "arccentermode": return _post.Value("G Codes", EffectiveArcMode() == ArcCenterMode.Absolute ? "Arc Center Absolute" : "Arc Center Incremental", "");
            case "clearance": return Clearance();
            case "check": return list.Count == 3 ? Check(Num(list[0]), Num(list[1]), Num(list[2])) : "";
            case "cuttercomp": return _post.Value("G Codes", list.Count > 0 ? list[0].ToLowerInvariant() switch { "l" => "Cutter Comp Left", "r" => "Cutter Comp Right", _ => "Cutter Comp Off" } : "Cutter Comp Off", "");
            case "distancemode": return _post.Value("G Codes", "Distance Absolute", "");
            case "endrewind": return _post.Value("M Codes", "End Rewind", "");
            case "repeat": return _post.Value("M Codes", "Repeat", "");
            case "stop": return _post.Value("M Codes", "Stop", "");
            case "units": return _post.Value("G Codes", _drawing.Units == Units.Mm ? "Units Metric" : "Units Inches", "");
            case "velocitymode": return VelocityMode(job);
            case "xmode": return job?.Mop.Type == MopType.Lathe ? _post.Value("G Codes", LatheXScale == 2 ? "X Mode Diameter" : "X Mode Radius", "") : "";
            case "workplane": return _post.Value("G Codes", "Workplane " + (job is null ? "XY" : job.Context.GetString(MopProp.WorkPlane).ToUpperInvariant()), "");
            case "s": return job is null || job.Context.GetDouble(MopProp.SpindleSpeed) <= 0 ? "" : "S" + Fmt(job.Context.GetDouble(MopProp.SpindleSpeed));
            case "set": Set(list); return "";
            case "spindle": return Spindle(list.Count > 0 ? list[0] : null, job);
            case "toolchange": return ToolChange(list.Count > 0 && list[0].Equals("first", StringComparison.OrdinalIgnoreCase));
            case "tooltable": return ToolTable();
            case "post.toolchange": return Expand(_post.Text("Tool Change"));
            case "part.name": return job is null ? "" : Safe(job.Part.Name);
            case "move.x": return MoveValue('x');
            case "move.y": return MoveValue('y');
            case "move.z": return MoveValue('z');
            case "arc.i": return MoveValue('i');
            case "arc.j": return MoveValue('j');
            case "arc.k": return Fmt(_arc.K);
            case "arc.radius": return Fmt(_arc.Radius);
            case "arc.start": return Fmt(_arc.Start);
            case "arc.sweep": return Fmt(_arc.Sweep);
            case "arc.end": return Fmt(_arc.Start + _arc.Sweep);
            case "stock.xsize": case "stock.width": case "stock_width": return Fmt(StockOf(job).SizeX);
            case "stock.ysize": case "stock.length": case "stock_length": return Fmt(StockOf(job).SizeY);
            case "stock.zsize": case "stock.height": case "stock_height": return Fmt(StockOf(job).SizeZ);
            case "stock.xoffset": return Fmt(StockOf(job).OffsetX);
            case "stock.yoffset": return Fmt(StockOf(job).OffsetY);
            case "-stock.xoffset": case "stock_x": return Fmt(-StockOf(job).OffsetX);
            case "-stock.yoffset": case "stock_y": return Fmt(-StockOf(job).OffsetY);
            case "stock_z": return Fmt(StockOf(job).SizeZ - StockOf(job).Surface);
        }
        if (n.StartsWith("tool.")) return ToolValue(n[5..]);
        if (n.StartsWith("mop.") && job is not null && MopValue(job, n[4..]) is { } v) return v;
        if (_custom.TryGetValue(n, out var custom)) return custom;
        return Unknown(name);
    }

    private string? MopValue(MopJob job, string name)
    {
        var c = job.Context;
        return name switch
        {
            "clearanceplane" => Fmt(c.GetDouble(MopProp.ClearancePlane)),
            "cutfeedrate" => Fmt(c.GetDouble(MopProp.CutFeedrate)),
            "depthincrement" => Fmt(c.GetDouble(MopProp.DepthIncrement)),
            "plungefeedrate" => Fmt(Feed(job, FeedKind.Plunge)),
            "stocksurface" => Fmt(c.GetDouble(MopProp.StockSurface)),
            "targetdepth" => Fmt(c.GetDouble(MopProp.TargetDepth)),
            "dwell" => Fmt(c.GetDouble(MopProp.Dwell)),
            "holediameter" => Fmt(c.GetDouble(MopProp.HoleDiameter)),
            "peckdistance" => Fmt(c.GetDouble(MopProp.PeckDistance)),
            "retractheight" => Fmt(c.GetDouble(MopProp.RetractHeight)),
            "first.x" => job.Path.Moves.Count > 0 ? Fmt(job.Path.Moves[0].End.X - OriginX(job)) : "",
            "first.y" => job.Path.Moves.Count > 0 ? Fmt(job.Path.Moves[0].End.Y - OriginY(job)) : "",
            "first.z" => job.Path.Moves.Count > 0 ? Fmt(job.Path.Moves[0].End.Z) : "",
            "header" => ExpandCustom(c.GetString(MopProp.CustomMopHeader)),
            "footer" => ExpandCustom(c.GetString(MopProp.CustomMopFooter)),
            "name" => Safe(job.Mop.Name),
            "tag" => Safe(job.Mop.Tag),
            _ => null,
        };
    }

    private string Fmt(double v) => _format.Format(v);

    private static double Num(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

    /// <summary>Text that goes into a comment: brackets replace parentheses when comments are in parentheses.</summary>
    private string Safe(string text) => _commentStart == "(" ? text.Replace('(', '[').Replace(')', ']') : text;

    private Stock StockOf(MopJob? job) => job?.Context.Stock ?? (_drawing.Machining.Stock);

    private double OriginX(MopJob job) => (job.Part.MachiningOrigin ?? _drawing.Machining.MachiningOrigin).X;
    /// <summary>
    /// Machine coordinates of a toolpath point. A Lathe MOP is written as X = turning radius (times 2 with
    /// Lathe X Mode Diameter) and Z = distance along the axis, with no Y; Lathe Tool Radius Offset moves
    /// the point from the nose centre to the virtual tool point.
    /// </summary>
    private Point3 ToMachine(MopJob job, Point3 p)
    {
        var (ox, oy) = (OriginX(job), OriginY(job));
        if (job.Mop.Type != MopType.Lathe) return new Point3(p.X - ox, p.Y - oy, p.Z);
        var shift = _post.Bool("Options", "Lathe Tool Radius Offset", false) ? job.Tool.Diameter / 2 : 0;
        var rightHand = job.Context.GetEnum<LatheCutDirection>(MopProp.LatheCutDirection) == LatheCutDirection.RightHand;
        return new Point3((oy - p.Y - shift) * LatheXScale, double.NaN, p.X - ox + (rightHand ? -shift : shift));
    }

    private double LatheXScale => _post.Value("Options", "Lathe X Mode", "Radius") == "Diameter" ? 2 : 1;

    private double OriginY(MopJob job) => (job.Part.MachiningOrigin ?? _drawing.Machining.MachiningOrigin).Y;

    // ------------------------------------------------------- registers and codes

    private string Register(bool modal, char reg, string suffix)
    {
        var v = _move.GetValueOrDefault(reg, double.NaN);
        if (double.IsNaN(v)) return "";
        if (suffix == "neg") v = -v;
        else if (suffix == "abs") v = Math.Abs(v);
        var text = Fmt(v);
        if (modal && _last.GetValueOrDefault(reg) == text) return "";
        _last[reg] = text;
        return char.ToUpperInvariant(reg) + text;
    }

    private string MoveValue(char reg)
    {
        var v = _move.GetValueOrDefault(reg, double.NaN);
        return double.IsNaN(v) ? "" : Fmt(v);
    }

    private string GCode(bool modal, string number)
    {
        var code = _post.Value("G Codes", "G" + number, "G" + number);
        if (modal && _lastG == code) return "";
        _lastG = code;
        return code;
    }

    private void Set(List<string> args)
    {
        if (args.Count != 2 || args[0].Length != 1) return;
        var reg = char.ToLowerInvariant(args[0][0]);
        var value = Num(args[1]);
        if (double.IsNaN(value)) _last.Remove(reg);
        else _last[reg] = Fmt(value);
        var axis = "xyz".IndexOf(reg);
        if (axis >= 0) _pos[axis] = value;
    }

    private ArcCenterMode EffectiveArcMode()
    {
        if (_drawing.Machining.ArcCenterMode != ArcCenterMode.Default) return _drawing.Machining.ArcCenterMode;
        return _post.Value("Options", "Arc Center Mode", "Default") switch
        {
            "Absolute" => ArcCenterMode.Absolute,
            "IncrementalP1C" => ArcCenterMode.IncrementalP1C,
            "IncrementalCP2" => ArcCenterMode.IncrementalCP2,
            "IncrementalP2C" => ArcCenterMode.IncrementalP2C,
            _ => ArcCenterMode.IncrementalCP1,
        };
    }

    private string VelocityMode(MopJob? job)
    {
        var mode = job is null ? "Default" : job.Context.GetString(MopProp.VelocityMode);
        if (mode == "Default") mode = _drawing.Machining.VelocityMode;
        return mode switch
        {
            "ConstantVelocity" => _post.Value("G Codes", "Velocity Mode ConstantVelocity", ""),
            "ExactStop" => _post.Value("G Codes", "Velocity Mode ExactStop", ""),
            _ => "",
        };
    }

    private string Spindle(string? explicitDirection, MopJob? job)
    {
        var direction = explicitDirection ?? (job is null ? "Off" : job.Context.GetString(MopProp.SpindleDirection));
        direction = direction.ToLowerInvariant() switch { "ccw" => "CCW", "off" => "Off", _ => "CW" };
        if (explicitDirection is null && _spindle == direction) return "";
        _spindle = direction;
        return _post.Value("M Codes", "Spindle " + direction, "");
    }

    // ----------------------------------------------------------------- tools

    private string ToolValue(string name)
    {
        if ((_toolInContext ?? _tool) is not { } t) return "";
        var entry = t.Tool.Entry;
        return name switch
        {
            "index" => t.Number.ToString(CultureInfo.InvariantCulture),
            "name" => Safe(entry is { Name.Length: > 0 } ? entry.Name : "T" + t.Number),
            "comment" => Safe(entry?.Comment ?? ""),
            "diameter" => Fmt(t.Tool.Diameter),
            "length" => Fmt(entry?.Length ?? 0),
            "profile" => ToolLibrary.ProfileName(t.Tool.Profile),
            "radius" => Fmt(t.Tool.Profile is ToolProfile.BallNose or ToolProfile.BullNose ? t.Tool.Diameter / 2 : 0),
            "veeangle" => Fmt(entry?.VeeAngle ?? 0),
            _ => Unknown("tool." + name),
        };
    }

    private string Unknown(string name)
    {
        var message = $"Unknown macro '${name}'.";
        if (!_warnings.Contains(message)) _warnings.Add(message);
        return "";
    }

    /// <summary>The tool change of the current MOP, or of the first MOP with a tool; blank when the tool is already in.</summary>
    private string ToolChange(bool first)
    {
        var job = first ? _jobs.FirstOrDefault(j => j.ToolNumber > 0) : _job;
        if (job is null || job.ToolNumber <= 0 || _tool?.Number == job.ToolNumber) return "";
        var tool = (job.ToolNumber, job.Tool);
        _toolInContext = tool;
        var text = job.Tool.Entry is { ToolChange.Length: > 0 } entry ? entry.ToolChange.Replace('|', '\n') : _post.Text("Tool Change");
        var result = Expand(text);
        _tool = tool;
        _toolInContext = null;
        return result;
    }

    private string ToolTable()
    {
        var lines = new List<string>();
        foreach (var job in _jobs.Where(j => j.ToolNumber > 0).GroupBy(j => j.ToolNumber).OrderBy(g => g.Key).Select(g => g.First()))
        {
            _toolInContext = (job.ToolNumber, job.Tool);
            lines.Add(Expand(_post.Text("Tool Table Item")));
        }
        _toolInContext = null;
        return string.Join("\n", lines.Where(l => l.Length > 0));
    }

    // ------------------------------------------------------------------ MOPs

    private string Mops()
    {
        var lines = new List<string>();
        foreach (var job in _jobs)
        {
            _job = job;
            _lastG = null;
            lines.Add(Expand(_post.Text("MOP")));
        }
        return string.Join("\n", lines.Where(l => l.Length > 0));
    }

    private double Feed(MopJob job, FeedKind kind)
    {
        var c = job.Context;
        var cut = c.GetDouble(MopProp.CutFeedrate);
        var feed = kind switch
        {
            FeedKind.Plunge => c.GetDouble(MopProp.PlungeFeedrate),
            FeedKind.Stepover => c.GetDouble(MopProp.StepoverFeedrate),
            FeedKind.LeadIn => c.GetDouble(MopProp.LeadInFeedrate),
            FeedKind.LeadOut => c.GetDouble(MopProp.LeadOutFeedrate),
            _ => cut,
        };
        return feed > 0 ? feed : cut;
    }

    private double PlungeHeight()
    {
        var h = _drawing.Machining.FastPlungeHeight;
        return h >= 0 ? h : _drawing.Units == Units.Mm ? 0.1 : 0.004;
    }

    private string Blocks(MopJob job)
    {
        if (job.Path.VerbatimText is { } verbatim) return verbatim.TrimEnd();
        var lines = new List<string>();
        void Add(string s)
        {
            if (s.Length > 0) lines.Add(s);
        }
        var (ox, oy) = (OriginX(job), OriginY(job));
        Point3 Machine(Point3 p) => ToMachine(job, p);
        var hasCutSections = _post.Text("Start Cut").Length > 0 || _post.Text("End Cut").Length > 0;
        var surface = job.Context.GetDouble(MopProp.StockSurface);
        _wrapRadius = _post.Bool("Options", "Rotary Wrap", false) && surface > 0 ? surface : 0;
        var moves = job.Path.Moves;
        Point3? prev = null;
        for (var i = 0; i < moves.Count; i++)
        {
            var m = moves[i];
            if (_inCycle && m.Type == MoveType.Rapid && i + 1 < moves.Count && moves[i + 1] is { Type: MoveType.Drill } next
                && Math.Abs(next.End.X - m.End.X) < 1e-9 && Math.Abs(next.End.Y - m.End.Y) < 1e-9)
            {
                prev = m.End;
                continue;
            }
            if (_inCycle && m.Type != MoveType.Drill) Add(EndCycle());
            if (hasCutSections)
            {
                var cutting = m.Type is not (MoveType.Rapid or MoveType.Script) && m.End.Z < surface - 1e-9;
                if (cutting != _cutting)
                {
                    _cutting = cutting;
                    Add(Expand(_post.Text(cutting ? "Start Cut" : "End Cut")));
                }
            }
            var end = Machine(m.End);
            switch (m.Type)
            {
                case MoveType.Rapid:
                    Add(WriteMove("Rapid", end.X, end.Y, end.Z, double.NaN));
                    break;
                case MoveType.Line:
                    var h = PlungeHeight();
                    if (m.Feed == FeedKind.Plunge && h > 0 && prev is { } p && SameXY(p, m.End) && p.Z > m.End.Z + h + 1e-9)
                        Add(WriteMove("Rapid", end.X, end.Y, end.Z + h, double.NaN));
                    Add(WriteMove("Feed Move", end.X, end.Y, end.Z, Feed(job, m.Feed)));
                    break;
                case MoveType.ArcCw:
                case MoveType.ArcCcw:
                    Add(Arc(job, prev ?? m.End, m, ox, oy));
                    break;
                case MoveType.Drill:
                    Add(Drill(job, m, end));
                    break;
                case MoveType.Script:
                    Add(Expand((m.Script ?? "").Replace('|', '\n')));
                    _last.Clear();
                    _lastG = null;
                    break;
            }
            prev = m.End;
        }
        if (_inCycle) Add(EndCycle());
        if (_cutting && hasCutSections)
        {
            _cutting = false;
            Add(Expand(_post.Text("End Cut")));
        }
        return string.Join("\n", lines);
    }

    private static bool SameXY(Point3 a, Point3 b) => Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9;

    private string EndCycle()
    {
        _inCycle = false;
        _lastG = null;
        return _post.Value("G Codes", "Canned Cycle End", "");
    }

    private string Drill(MopJob job, Move m, Point3 end)
    {
        var cycle = m.Cycle!;
        var lines = new List<string>();
        if (!_inCycle)
        {
            _inCycle = true;
            lines.Add(_post.Value("G Codes", "Canned Cycle Start", ""));
        }
        SetMove(end.X, end.Y, cycle.Bottom, Feed(job, m.Feed));
        _move['r'] = cycle.Retract;
        var key = cycle.Peck > 0 ? "Drill Peck" : cycle.Dwell > 0 ? "Drill Dwell" : "Drill";
        if (cycle.Dwell > 0) _move['p'] = cycle.Dwell;
        if (cycle.Peck > 0) _move['q'] = cycle.Peck;
        lines.Add(Expand(_post.Value("Canned Cycles", key, "")));
        _pos[0] = end.X;
        _pos[1] = end.Y;
        _pos[2] = end.Z;
        return string.Join("\n", lines.Where(l => l.Length > 0));
    }

    private void SetMove(double x, double y, double z, double f)
    {
        _move.Clear();
        _move['x'] = x;
        _move['y'] = y;
        _move['z'] = z;
        _move['f'] = f;
    }

    /// <summary>Writes a rapid or feed move from the template of that name; blank when no coordinate changes.</summary>
    private string WriteMove(string template, double x, double y, double z, double f)
    {
        var turn = (Letter: char.ToLowerInvariant(_post.Value("Options", "Rotary Axis", "A")[0]), Angle: double.NaN);
        if (_wrapRadius > 0)
        {
            // Rotary Wrap: the unrolled coordinate becomes the angle of the rotary axis (arc length / radius).
            var spinX = _post.Value("Options", "Axis Of Spin", "X") == "X";
            turn.Angle = (spinX ? y : x) / _wrapRadius * 180 / Math.PI;
            if (spinX) y = double.NaN;
            else x = double.NaN;
        }
        var changed = false;
        foreach (var (reg, v) in new[] { ('x', x), ('y', y), ('z', z), (turn.Letter, turn.Angle) })
            if (!double.IsNaN(v) && _last.GetValueOrDefault(reg) != Fmt(v)) changed = true;
        if (!changed) return "";
        SetMove(x, y, z, f);
        _move[turn.Letter] = turn.Angle;
        var line = Expand(_post.Value("Moves", template, ""));
        if (!double.IsNaN(x)) _pos[0] = x;
        if (!double.IsNaN(y)) _pos[1] = y;
        if (!double.IsNaN(z)) _pos[2] = z;
        return line;
    }

    private string Arc(MopJob job, Point3 from, Move m, double ox, double oy)
    {
        var feed = Feed(job, m.Feed);
        var ccw = m.Type == MoveType.ArcCcw;
        var (cx, cy) = (m.Center.X, m.Center.Y);
        var radius = Math.Sqrt((from.X - cx) * (from.X - cx) + (from.Y - cy) * (from.Y - cy));
        var a0 = Math.Atan2(from.Y - cy, from.X - cx);
        var sweep = Math.Atan2(m.End.Y - cy, m.End.X - cx) - a0;
        if (SameXY(from, m.End)) sweep = ccw ? 2 * Math.PI : -2 * Math.PI;
        else if (ccw) while (sweep <= 0) sweep += 2 * Math.PI;
        else while (sweep >= 0) sweep -= 2 * Math.PI;
        var length = Math.Abs(sweep) * radius;
        var dz = m.End.Z - from.Z;
        var mode = _post.Value("Options", "Arc Output", "Normal");
        var asLines = _wrapRadius > 0 || mode == "ConvertToLines" || (mode == "HelixConvertToLines" && Math.Abs(dz) > 1e-9)
            || length < _post.Double("Options", "Min Arc Length", 1e-4) || radius > _post.Double("Options", "Max Arc Radius", 1e6);
        if (asLines)
        {
            var tolerance = _post.Double("Options", "Arc To Lines Tolerance", 0.001);
            var step = radius <= tolerance ? Math.PI : 2 * Math.Acos(1 - tolerance / radius);
            var count = length < _post.Double("Options", "Min Arc Length", 1e-4) || radius > _post.Double("Options", "Max Arc Radius", 1e6)
                ? 1 : Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / step));
            var lines = new List<string>();
            for (var k = 1; k <= count; k++)
            {
                var angle = a0 + sweep * k / count;
                var (x, y, z) = k == count ? (m.End.X, m.End.Y, m.End.Z)
                    : (cx + radius * Math.Cos(angle), cy + radius * Math.Sin(angle), from.Z + dz * k / count);
                var line = WriteMove("Feed Move", x - ox, y - oy, z, feed);
                if (line.Length > 0) lines.Add(line);
            }
            return string.Join("\n", lines);
        }
        var (p1x, p1y, p2x, p2y) = (from.X - ox, from.Y - oy, m.End.X - ox, m.End.Y - oy);
        var (ccx, ccy) = (cx - ox, cy - oy);
        var (i, j) = EffectiveArcMode() switch
        {
            ArcCenterMode.Absolute => (ccx, ccy),
            ArcCenterMode.IncrementalP1C => (p1x - ccx, p1y - ccy),
            ArcCenterMode.IncrementalCP2 => (ccx - p2x, ccy - p2y),
            ArcCenterMode.IncrementalP2C => (p2x - ccx, p2y - ccy),
            _ => (ccx - p1x, ccy - p1y),
        };
        SetMove(p2x, p2y, m.End.Z, feed);
        _move['i'] = i;
        _move['j'] = j;
        _arc = (a0 * 180 / Math.PI, sweep * 180 / Math.PI, Math.Abs(sweep) <= Math.PI ? radius : -radius, 0);
        var text = Expand(_post.Value("Moves", ccw ? "Arc CCW" : "Arc CW", ""));
        _pos[0] = p2x;
        _pos[1] = p2y;
        _pos[2] = m.End.Z;
        return text;
    }

    /// <summary>Rapid to the clearance plane of the current MOP, unless the tool is there or above it and Rapid Down To Clearance is off.</summary>
    private string Clearance()
    {
        if (_job is null) return "";
        var z = _job.Context.GetDouble(MopProp.ClearancePlane);
        if (_job.Mop.Type == MopType.Lathe)
            return !double.IsNaN(_pos[0]) && _pos[0] > z * LatheXScale ? "" : WriteMove("Rapid", z * LatheXScale, double.NaN, double.NaN, double.NaN);
        if (!double.IsNaN(_pos[2]) && _pos[2] > z && !_post.Bool("Options", "Rapid Down To Clearance", true)) return "";
        return WriteMove("Rapid", double.NaN, double.NaN, z, double.NaN);
    }

    private string Check(double x, double y, double z)
    {
        if (_job is null || double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z)) return "";
        var atXY = Fmt(_pos[0]) == Fmt(x) && Fmt(_pos[1]) == Fmt(y);
        if (atXY && Fmt(_pos[2]) == Fmt(z)) return "";
        var lines = new List<string>();
        void Add(string s)
        {
            if (s.Length > 0) lines.Add(s);
        }
        var clearance = _job.Context.GetDouble(MopProp.ClearancePlane);
        if (!atXY)
        {
            Add(WriteMove("Rapid", double.NaN, double.NaN, Math.Max(clearance, double.IsNaN(_pos[2]) ? clearance : _pos[2]), double.NaN));
            Add(WriteMove("Rapid", x, y, double.NaN, double.NaN));
        }
        Add(z >= clearance
            ? WriteMove("Rapid", double.NaN, double.NaN, z, double.NaN)
            : WriteMove("Feed Move", double.NaN, double.NaN, z, Feed(_job, FeedKind.Plunge)));
        return string.Join("\n", lines);
    }

    // --------------------------------------------------------------- output

    /// <summary>Upper Case, line numbers and the line terminator.</summary>
    private string Finish(string text)
    {
        var upper = _post.Bool("Options", "Upper Case", false);
        var numbered = _post.Bool("Line Numbering", "Add Line Numbers", false);
        var end = Unescape(_post.Value("Options", "End Of Line", "\\n"));
        var skip = _post.Value("Line Numbering", "Line Number Skip", "(%");
        var pattern = _post.Value("Line Numbering", "Line Number Format", "0000");
        var prefix = _post.Value("Line Numbering", "Line Number Prefix", "N");
        var space = _post.Bool("Line Numbering", "Line Number Space After", false);
        var increment = (int)_post.Double("Line Numbering", "Line Number Increment", 10);
        var number = (int)_post.Double("Line Numbering", "Line Number Start", 10);
        var sb = new StringBuilder();
        foreach (var raw in text.Split('\n'))
        {
            var line = upper ? raw.ToUpperInvariant() : raw;
            var first = line.TrimStart();
            if (numbered && first.Length > 0 && !skip.Contains(first[0]))
            {
                var digits = number.ToString(CultureInfo.InvariantCulture);
                var padded = new StringBuilder();
                for (var k = 0; k < pattern.Length - digits.Length; k++) padded.Append(pattern[k] == '0' ? '0' : ' ');
                padded.Append(digits);
                line = prefix + padded + (space ? " " : "") + line;
                number += increment;
            }
            sb.Append(line).Append(end);
        }
        return sb.ToString();
    }

    private static string Unescape(string s) => s.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
}
