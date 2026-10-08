// WHAT: The interactive Draw commands (cad-entities.md, ui-workspace.md) as UI-independent state
// machines: Polyline, Line, Circle, Arc, Rectangle, Point list, Spline, Ellipse and Text. The view
// feeds them clicks, cursor moves, keys and typed coordinates; they expose a prompt and a preview
// and add the finished entity to the Workspace (one undo step each).
// HOW: Click(p) advances the tool; Move(p) only updates the cursor used by Preview(). Finish keys:
// Enter / middle click finish open shapes, C closes a polyline, Esc cancels the unfinished shape.
// Typed input is "x, y[, z]" (absolute) or "@dx, dy[, dz]" (relative to the last point); a bare
// number answers a distance prompt (circle radius). Done becomes true when the tool has nothing
// left to do, so the host can restart it when Repeat Commands is on.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public abstract class DrawTool
{
    protected readonly Workspace Ws;
    protected DrawTool(Workspace ws) => Ws = ws;

    public abstract string Name { get; }
    public abstract string Prompt { get; }

    /// <summary>True when the command has finished or was cancelled; the host decides whether to restart it.</summary>
    public bool Done { get; protected set; }

    protected Point3 Cursor { get; private set; }
    protected Point3? Last { get; set; }

    /// <summary>Shift held: used by the arc to invert its direction.</summary>
    public bool Shift { get; set; }

    /// <summary>Ctrl held at the click: the move command uses it to add a second source point.</summary>
    public bool Ctrl { get; set; }

    /// <summary>Pick distance in drawing units at the current zoom; set by the view for tools that pick entities.</summary>
    public double PickTolerance { get; set; } = 1;

    public abstract void Click(Point3 p);

    public virtual void Move(Point3 p) => Cursor = p;

    /// <summary>Enter or middle click: finishes an open shape; commands without such a step ignore it.</summary>
    public virtual void Finish() { }

    /// <summary>Esc: abandons the unfinished shape and ends the command.</summary>
    public virtual void Cancel() => Done = true;

    /// <summary>The "C" key; only the polyline uses it.</summary>
    public virtual void Close() { }

    /// <summary>Entities showing the shape as it would be created at the cursor; they are not in the drawing.</summary>
    public abstract IReadOnlyList<Entity> Preview();

    /// <summary>Answers the prompt with typed text; returns false when the text is not understood.</summary>
    public virtual bool Type(string text)
    {
        text = text.Trim();
        var relative = text.StartsWith('@');
        try
        {
            var p = RowText.ParsePoint(relative ? text[1..] : text);
            if (relative && Last is { } l) p = new Point3(l.X + p.X, l.Y + p.Y, l.Z + p.Z);
            Click(p);
            Cursor = p;
            return true;
        }
        catch (FormatException) { return false; }
    }

    protected void Add(Entity e)
    {
        Ws.AddEntity(e);
        Ws.Select(new[] { e });
    }

    protected static LineEntity LinePreview(IEnumerable<Point3> points)
    {
        var e = new LineEntity();
        e.Points.AddRange(points);
        return e;
    }
}

public sealed class PolylineTool : DrawTool
{
    private readonly List<Point3> _points = new();

    public PolylineTool(Workspace ws) : base(ws) { }

    public override string Name => "Polyline";
    public override string Prompt => _points.Count == 0 ? "Polyline: click the first point" : "Polyline: next point, Enter to finish, C to close, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_points.Count >= 2 && p.DistanceTo(_points[0]) < 1e-9) { Close(); return; }
        if (_points.Count > 0 && p.DistanceTo(_points[^1]) < 1e-9) return;
        _points.Add(p);
        Last = p;
    }

    public override void Finish() => Build(false);

    public override void Close() => Build(true);

    public override void Cancel()
    {
        _points.Clear();
        Done = true;
    }

    private void Build(bool closed)
    {
        if (_points.Count >= 2)
        {
            var e = new PolylineEntity();
            foreach (var p in _points) e.Shape.Points.Add(new PolyPoint(p.X, p.Y, p.Z));
            e.Shape.Closed = closed && _points.Count >= 3;
            Add(e);
        }
        _points.Clear();
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview()
    {
        if (_points.Count == 0) return Array.Empty<Entity>();
        return new[] { LinePreview(_points.Append(Cursor)) };
    }
}

public sealed class LineTool : DrawTool
{
    private readonly List<Point3> _points = new();

    public LineTool(Workspace ws) : base(ws) { }

    public override string Name => "Line";
    public override string Prompt => _points.Count == 0 ? "Line: click the first point" : "Line: next point, Enter to finish, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_points.Count > 0 && p.DistanceTo(_points[^1]) < 1e-9) return;
        _points.Add(p);
        Last = p;
    }

    public override void Finish()
    {
        if (_points.Count >= 2)
        {
            var e = new LineEntity();
            e.Points.AddRange(_points);
            Add(e);
        }
        _points.Clear();
        Done = true;
    }

    public override void Cancel()
    {
        _points.Clear();
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview() =>
        _points.Count == 0 ? Array.Empty<Entity>() : new[] { LinePreview(_points.Append(Cursor)) };
}

public sealed class PointListTool : DrawTool
{
    private readonly List<Point3> _points = new();

    public PointListTool(Workspace ws) : base(ws) { }

    public override string Name => "Points";
    public override string Prompt => "Points: click each point, Enter to finish, Esc to cancel";

    public override void Click(Point3 p)
    {
        _points.Add(p);
        Last = p;
    }

    public override void Finish()
    {
        if (_points.Count > 0)
        {
            var e = new PointListEntity();
            e.Points.AddRange(_points);
            Add(e);
        }
        _points.Clear();
        Done = true;
    }

    public override void Cancel()
    {
        _points.Clear();
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview()
    {
        if (_points.Count == 0) return Array.Empty<Entity>();
        var e = new PointListEntity();
        e.Points.AddRange(_points);
        e.Points.Add(Cursor);
        return new[] { e };
    }
}

public sealed class SplineTool : DrawTool
{
    private readonly List<Point3> _points = new();

    public SplineTool(Workspace ws) : base(ws) { }

    public override string Name => "Spline";
    public override string Prompt => _points.Count == 0 ? "Spline: click the first control point" : "Spline: next control point, Enter to finish, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_points.Count > 0 && p.DistanceTo(_points[^1]) < 1e-9) return;
        _points.Add(p);
        Last = p;
    }

    public override void Finish()
    {
        if (_points.Count >= 2)
        {
            var e = new SplineEntity();
            e.ControlPoints.AddRange(_points);
            e.Weights.AddRange(_points.Select(_ => 1.0));
            Add(e);
        }
        _points.Clear();
        Done = true;
    }

    public override void Cancel()
    {
        _points.Clear();
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview()
    {
        if (_points.Count == 0) return Array.Empty<Entity>();
        var e = new SplineEntity();
        e.ControlPoints.AddRange(_points.Append(Cursor));
        e.Weights.AddRange(e.ControlPoints.Select(_ => 1.0));
        return new Entity[] { e };
    }
}

public sealed class CircleTool : DrawTool
{
    private Point3? _center;

    public CircleTool(Workspace ws) : base(ws) { }

    public override string Name => "Circle";
    public override string Prompt => _center is null ? "Circle: click the centre" : "Circle: click or type the radius, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_center is not { } c)
        {
            _center = p;
            Last = p;
            return;
        }
        Create(c, c.DistanceTo(p));
    }

    public override bool Type(string text)
    {
        if (_center is { } c && !text.Contains(',') && !text.StartsWith('@'))
        {
            try { Create(c, RowText.ParseNumber(text)); return true; }
            catch (FormatException) { return false; }
        }
        return base.Type(text);
    }

    private void Create(Point3 c, double radius)
    {
        if (radius > 1e-9) Add(new CircleEntity { Center = c, Diameter = radius * 2 });
        _center = null;
        Done = true;
    }

    public override void Cancel()
    {
        _center = null;
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview() =>
        _center is { } c && c.DistanceTo(Cursor) > 1e-9
            ? new Entity[] { new CircleEntity { Center = c, Diameter = c.DistanceTo(Cursor) * 2 } }
            : Array.Empty<Entity>();
}

public sealed class ArcTool : DrawTool
{
    private readonly List<Point3> _ends = new();

    public ArcTool(Workspace ws) : base(ws) { }

    public override string Name => "Arc";
    public override string Prompt => _ends.Count switch
    {
        0 => "Arc: click the start point",
        1 => "Arc: click the end point",
        _ => "Arc: click to place the centre (Shift inverts the direction), Esc to cancel",
    };

    public override void Click(Point3 p)
    {
        if (_ends.Count < 2)
        {
            if (_ends.Count == 1 && p.DistanceTo(_ends[0]) < 1e-9) return;
            _ends.Add(p);
            Last = p;
            return;
        }
        if (Build(p) is { } arc) Add(arc);
        _ends.Clear();
        Done = true;
    }

    public override void Cancel()
    {
        _ends.Clear();
        Done = true;
    }

    /// <summary>
    /// The centre is the click projected onto the perpendicular bisector of the two end points, so the
    /// arc always passes through both. Counter-clockwise from the first to the second point unless Shift.
    /// </summary>
    private ArcEntity? Build(Point3 click)
    {
        var (a, b) = (_ends[0], _ends[1]);
        var mid = new Point3((a.X + b.X) / 2, (a.Y + b.Y) / 2, a.Z);
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var len = Math.Sqrt(dx * dx + dy * dy);
        var (nx, ny) = (-dy / len, dx / len);
        var t = (click.X - mid.X) * nx + (click.Y - mid.Y) * ny;
        var center = new Point3(mid.X + nx * t, mid.Y + ny * t, a.Z);
        var radius = center.DistanceTo(new Point3(a.X, a.Y, a.Z));
        if (radius < 1e-9) return null;
        var start = Math.Atan2(a.Y - center.Y, a.X - center.X) * 180 / Math.PI;
        var end = Math.Atan2(b.Y - center.Y, b.X - center.X) * 180 / Math.PI;
        var sweep = end - start;
        if (!Shift) { while (sweep <= 0) sweep += 360; }
        else { while (sweep >= 0) sweep -= 360; }
        return new ArcEntity { Center = center, Radius = radius, Start = start, Sweep = sweep };
    }

    public override IReadOnlyList<Entity> Preview()
    {
        if (_ends.Count == 1) return new[] { LinePreview(new[] { _ends[0], Cursor }) };
        if (_ends.Count == 2 && Build(Cursor) is { } arc) return new Entity[] { arc };
        return Array.Empty<Entity>();
    }
}

public sealed class RectangleTool : DrawTool
{
    private Point3? _corner;

    public RectangleTool(Workspace ws) : base(ws) { }

    public override string Name => "Rectangle";
    public override string Prompt => _corner is null ? "Rectangle: click the first corner" : "Rectangle: click the opposite corner, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_corner is not { } c)
        {
            _corner = p;
            Last = p;
            return;
        }
        if (Build(c, p) is { } rect) Add(rect);
        _corner = null;
        Done = true;
    }

    private static RectangleEntity? Build(Point3 a, Point3 b)
    {
        var (w, h) = (Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
        if (w < 1e-9 || h < 1e-9) return null;
        return new RectangleEntity { LowerLeft = new Point3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), a.Z), Width = w, Height = h };
    }

    public override void Cancel()
    {
        _corner = null;
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview() =>
        _corner is { } c && Build(c, Cursor) is { } r ? new Entity[] { r } : Array.Empty<Entity>();
}

/// <summary>Ellipse from its bounding rectangle, stored as a closed polyline of arcs-free points (72 vertices).</summary>
public sealed class EllipseTool : DrawTool
{
    private Point3? _corner;

    public EllipseTool(Workspace ws) : base(ws) { }

    public override string Name => "Ellipse";
    public override string Prompt => _corner is null ? "Ellipse: click the first corner of its bounding rectangle" : "Ellipse: click the opposite corner, Esc to cancel";

    public override void Click(Point3 p)
    {
        if (_corner is not { } c)
        {
            _corner = p;
            Last = p;
            return;
        }
        if (Build(c, p) is { } e) Add(e);
        _corner = null;
        Done = true;
    }

    private static PolylineEntity? Build(Point3 a, Point3 b)
    {
        var (rx, ry) = (Math.Abs(b.X - a.X) / 2, Math.Abs(b.Y - a.Y) / 2);
        if (rx < 1e-9 || ry < 1e-9) return null;
        var (cx, cy) = ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var e = new PolylineEntity();
        for (var i = 0; i < 72; i++)
        {
            var t = i * 2 * Math.PI / 72;
            e.Shape.Points.Add(new PolyPoint(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t), a.Z));
        }
        e.Shape.Closed = true;
        return e;
    }

    public override void Cancel()
    {
        _corner = null;
        Done = true;
    }

    public override IReadOnlyList<Entity> Preview() =>
        _corner is { } c && Build(c, Cursor) is { } e ? new Entity[] { e } : Array.Empty<Entity>();
}

/// <summary>
/// Text: a click chooses the location and `request` asks the host for the text (a dialog); the host
/// answers with Place. The command stays active until cancelled, as the text repeat in ui-workspace.md requires.
/// </summary>
public sealed class TextTool : DrawTool
{
    private readonly Action<Point3> _request;

    public TextTool(Workspace ws, Action<Point3> request) : base(ws) => _request = request;

    public override string Name => "Text";
    public override string Prompt => "Text: click the location, Esc to finish";

    public override void Click(Point3 p)
    {
        Last = p;
        _request(p);
    }

    /// <summary>Adds the text entity at `location`; empty text adds nothing.</summary>
    public void Place(Point3 location, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Add(new TextEntity { Text = text, Location = location, Height = Ws.Drawing.Units == Units.Inch ? 0.5 : 10 });
    }

    public override IReadOnlyList<Entity> Preview() => Array.Empty<Entity>();
}
