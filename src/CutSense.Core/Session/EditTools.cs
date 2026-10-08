// WHAT: The interactive edit commands that need clicks in the view (cad-editing.md): Move with one or
// two point pairs, Rotate with reference angle and axis, Trim by click, and a generic point
// picker used by Mirror, Polar array, Set start point and Measure.
// HOW: They are DrawTools, so the viewport drives them like the drawing commands: Click, Move, Finish
// (middle click), Type, Cancel and Preview. They act on the entities given at construction and apply
// the result through EditCommands (one undo step).
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

/// <summary>Collects a fixed number of points and hands them to `done`.</summary>
public sealed class PickPointsTool : DrawTool
{
    private readonly string _name;
    private readonly string[] _prompts;
    private readonly Action<IReadOnlyList<Point3>> _done;
    private readonly bool _constrain;
    private readonly List<Point3> _points = new();

    /// <param name="constrain">With Shift held, points after the first snap to the angles 0, 30, 45, 60 and 90 degrees (mirror line).</param>
    public PickPointsTool(Workspace ws, string name, string[] prompts, Action<IReadOnlyList<Point3>> done, bool constrain = false) : base(ws)
    {
        (_name, _prompts, _done, _constrain) = (name, prompts, done, constrain);
    }

    public override string Name => _name;
    public override string Prompt => $"{_name}: {_prompts[Math.Min(_points.Count, _prompts.Length - 1)]}, Esc to cancel";

    public override void Click(Point3 p)
    {
        p = Constrained(p);
        _points.Add(p);
        Last = p;
        if (_points.Count < _prompts.Length) return;
        Done = true;
        _done(_points);
    }

    private Point3 Constrained(Point3 p)
    {
        if (!_constrain || !Shift || _points.Count == 0) return p;
        var o = _points[0];
        var angle = Math.Atan2(p.Y - o.Y, p.X - o.X) * 180.0 / Math.PI;
        var snapped = new[] { 0.0, 30, 45, 60, 90, 120, 135, 150, 180, -30, -45, -60, -90, -120, -135, -150, -180 }
            .OrderBy(a => Math.Abs(a - angle)).First() * Math.PI / 180.0;
        var d = o.DistanceTo(p);
        return new Point3(o.X + d * Math.Cos(snapped), o.Y + d * Math.Sin(snapped), p.Z);
    }

    public override IReadOnlyList<Entity> Preview() =>
        _points.Count == 0 ? Array.Empty<Entity>() : new Entity[] { LinePreview(new[] { _points[^1], Constrained(Cursor) }) };
}

/// <summary>Move: source point(s), then destination point(s); Ctrl+click adds a second source point (rotating move).</summary>
public sealed class MoveTool : DrawTool
{
    private readonly IReadOnlyList<Entity> _targets;
    private readonly List<Point3> _from = new();
    private readonly List<Point3> _to = new();
    private bool _picking = true;

    public MoveTool(Workspace ws, IReadOnlyList<Entity> targets) : base(ws) => _targets = targets;

    public override string Name => "Move";
    public override string Prompt => _picking
        ? "Move: click the source point (Ctrl+click adds a second point), Esc to cancel"
        : $"Move: click destination {_to.Count + 1} of {_from.Count}, Esc to cancel";

    public override void Click(Point3 p)
    {
        Last = p;
        if (_picking)
        {
            _from.Add(p);
            if (!Ctrl || _from.Count == 2) _picking = false;
            return;
        }
        _to.Add(p);
        if (_to.Count < _from.Count) return;
        Done = true;
        EditCommands.MoveByPoints(Ws, _targets, _from, _to);
    }

    public override IReadOnlyList<Entity> Preview() =>
        _picking || _from.Count == 0 ? Array.Empty<Entity>()
            : new Entity[] { LinePreview(new[] { _from[_to.Count], Cursor }) };
}

/// <summary>Rotate: centre, optional reference point (middle click skips), then the angle by click or typed degrees.</summary>
public sealed class RotateTool : DrawTool
{
    private readonly IReadOnlyList<Entity> _targets;
    private Point3? _center;
    private double? _reference;
    private Point3? _referencePoint;
    private char _axis = 'Z';

    public RotateTool(Workspace ws, IReadOnlyList<Entity> targets) : base(ws) => _targets = targets;

    /// <summary>Snap the angle to multiples of 30 and 45 degrees (Snap To Grid on).</summary>
    public bool SnapAngles { get; set; }

    public override string Name => "Rotate";
    public override string Prompt => (_center, _reference) switch
    {
        (null, _) => "Rotate: click the centre of rotation, Esc to cancel",
        (_, null) => "Rotate: click a reference angle point (middle click: 0 degrees), Esc to cancel",
        _ => $"Rotate about {_axis}: click or type the angle, X/Y/Z selects the axis, Esc to cancel",
    };

    public override void Click(Point3 p)
    {
        if (_center is not { } c)
        {
            _center = p;
            Last = p;
        }
        else if (_reference is null)
        {
            _reference = Math.Atan2(p.Y - c.Y, p.X - c.X) * 180.0 / Math.PI;
            _referencePoint = p;
        }
        else Apply(Angle(p));
    }

    public override void Finish()
    {
        if (_center is not null && _reference is null) _reference = 0;
    }

    public override bool Type(string text)
    {
        text = text.Trim().ToUpperInvariant();
        if (text is "X" or "Y" or "Z")
        {
            _axis = text[0];
            return true;
        }
        if (_center is null || _reference is null || text.Contains(',') || text.StartsWith('@')) return base.Type(text);
        try { Apply(RowText.ParseNumber(text)); return true; }
        catch (FormatException) { return false; }
    }

    private double Angle(Point3 p)
    {
        var c = _center!.Value;
        var angle = Math.Atan2(p.Y - c.Y, p.X - c.X) * 180.0 / Math.PI - _reference!.Value;
        if (!SnapAngles) return angle;
        var best = angle;
        var distance = 3.0; // snaps only near a multiple
        foreach (var step in new[] { 30.0, 45.0 })
        {
            var near = Math.Round(angle / step) * step;
            if (Math.Abs(near - angle) < distance)
            {
                best = near;
                distance = Math.Abs(near - angle);
            }
        }
        return best;
    }

    private void Apply(double degrees)
    {
        Done = true;
        EditCommands.Rotate(Ws, _targets, _center!.Value, degrees, _axis);
    }

    public override IReadOnlyList<Entity> Preview()
    {
        if (_center is not { } c) return Array.Empty<Entity>();
        var list = new List<Entity> { LinePreview(new[] { c, Cursor }) };
        if (_referencePoint is { } r) list.Add(LinePreview(new[] { c, r }));
        return list;
    }
}

/// <summary>Trim: click the part of an object to delete; the selected objects (cutters) mark where it is cut.</summary>
public sealed class TrimTool : DrawTool
{
    private readonly IReadOnlyList<Entity> _cutters;

    public TrimTool(Workspace ws, IReadOnlyList<Entity> cutters) : base(ws) => _cutters = cutters;

    public override string Name => "Trim";
    public override string Prompt => "Trim: click the part to delete, Esc to finish";

    public override void Click(Point3 p)
    {
        var target = Picking.Pick(Ws.Drawing, p, PickTolerance);
        if (target is null || _cutters.Contains(target)) return;
        if (!EditCommands.TrimAt(Ws, target, _cutters, p)) Ws.Log(Severity.Info, "Nothing to trim there.", null, 1);
    }

    public override IReadOnlyList<Entity> Preview() => Array.Empty<Entity>();
}

/// <summary>
/// MOP geometry pick mode: starts with the MOP's current sources, a click toggles the entity under the cursor,
/// Finish stores the set through <see cref="Workspace.SetMopSources"/> (one undo step), Esc keeps the old sources.
/// </summary>
public sealed class PickSourcesTool : DrawTool
{
    private readonly Mop _mop;
    private readonly HashSet<Entity> _picked;

    public PickSourcesTool(Workspace ws, Mop mop) : base(ws)
    {
        _mop = mop;
        var ids = mop.SourceIds(ws.Drawing).ToHashSet();
        _picked = ws.Drawing.Layers.SelectMany(l => l.Entities).Where(e => ids.Contains(e.Id)).ToHashSet();
    }

    public override string Name => "MOP geometry";
    public override string Prompt => "MOP geometry: click shapes to add or remove, Enter to finish, Esc to cancel";

    /// <summary>The working set, drawn highlighted by the view.</summary>
    public IReadOnlyCollection<Entity> Picked => _picked;

    public override void Click(Point3 p)
    {
        if (Picking.Pick(Ws.Drawing, p, PickTolerance) is { } hit && !_picked.Remove(hit)) _picked.Add(hit);
    }

    public override void Finish()
    {
        Ws.SetMopSources(_mop, _picked);
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview() => Array.Empty<Entity>();
}
