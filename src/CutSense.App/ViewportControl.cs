// WHAT: The drawing view (ui-viewport.md): grid, axes, stock, entities, toolpaths, snap marker and
// command preview, with the mouse navigation, selection and drawing-command input of the view.
// HOW: Drawn with Avalonia's DrawingContext through the Core ViewCamera projection (no GPU back-end).
// Geometry is batched into one StreamGeometry per pen and rebuilt only when the camera, the
// document revision, the selection or the display options change, so cursor moves only repaint
// cached geometry. Entities are flattened in world space for the current zoom (cached per
// revision and zoom bucket); all interaction logic that is not pure input routing lives in Core.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public sealed class ViewportControl : Control, IDisposable
{
    private readonly record struct Batch(IPen? Pen, Geometry Geometry, IBrush? Fill = null);

    private readonly Workspace _ws;
    private readonly Options _options;
    private readonly List<Batch> _scene = new();
    private readonly Dictionary<Entity, List<Point3[]>> _flat = new();
    private int _flatRevision = -1;
    private int _flatBucket;
    private bool _sceneDirty = true;
    private (double, double, double, double, double, double, double, bool, double, double) _cameraKey;

    private Point _pressPoint;
    private bool _dragging;
    private bool _freeMove;
    private bool _leftDown, _middleDown, _rightDown;
    private bool _rotating, _panning, _rectSelecting;
    private Point _last;
    private Point3? _cursor;
    private SnapResult _snap;

    public ViewportControl(Workspace ws, Options options)
    {
        _ws = ws;
        _options = options;
        Focusable = true;
        ClipToBounds = true;
        _ws.Changed += MarkDirty;
        _ws.SelectionChanged += MarkDirty;
        ApplyProjection();
    }

    /// <summary>Removes the workspace subscriptions (the workspace outlives an offscreen control) and releases cached bitmaps.</summary>
    public void Dispose()
    {
        _ws.Changed -= MarkDirty;
        _ws.SelectionChanged -= MarkDirty;
        foreach (var cached in _images.Values) cached.Image?.Dispose();
        _images.Clear();
    }

    public ViewCamera Camera { get; } = new();

    /// <summary>The running drawing command, or null.</summary>
    public DrawTool? Tool { get; private set; }

    /// <summary>MOPs whose toolpaths are shown when the drawing's visibility is Selected Only.</summary>
    public HashSet<Mop> SelectedMops { get; } = new();

    public bool ShowAxis { get; set; } = true;

    /// <summary>Entities drawn in the Accent colour: the geometry of the MOP shown in Properties (or the working set of the pick mode).</summary>
    public IReadOnlyCollection<Entity> Highlight { get; set; } = Array.Empty<Entity>();

    /// <summary>Screenshot annotation (ticks, origin, scale bar, entity labels); null in the live view.</summary>
    public ViewAnnotation? Annotation { get; set; }

    /// <summary>Toolpath view filter (Ctrl+F): null shows everything.</summary>
    public ToolpathFilter? Filter { get; set; }

    /// <summary>Cursor position in the drawing plane (null outside the view or when it cannot be found).</summary>
    public event Action<Point3?>? CursorMoved;

    /// <summary>The command state or its prompt changed.</summary>
    public event Action? ToolChanged;

    /// <summary>The user clicked with the right button; the position is in view coordinates.</summary>
    public event Action<Point>? ContextMenuRequested;

    /// <summary>Double click on an entity (text editing).</summary>
    public event Action<Entity>? EntityDoubleClicked;

    /// <summary>True while the CAD geometry is locked: no double-click edit and no free move; selection still works.</summary>
    public bool Locked { get; set; }

    /// <summary>Free View: left drag orbits, middle or Shift+left drag pans; selection, drawing and editing gestures are off.</summary>
    public bool FreeView { get; set; }

    // ------------------------------------------------------------------ commands

    /// <param name="repeat">False for edit commands, which never restart under Repeat Commands.</param>
    public void StartTool(Func<DrawTool> factory, bool repeat = true)
    {
        _toolFactory = repeat ? factory : null;
        Tool = factory();
        Tool.Move(_cursor ?? Point3.Origin);
        ToolChanged?.Invoke();
        InvalidateVisual();
    }

    private Func<DrawTool>? _toolFactory;

    public void EndTool()
    {
        Tool = null;
        _toolFactory = null;
        ToolChanged?.Invoke();
        InvalidateVisual();
    }

    /// <summary>Esc: cancels the step in progress and keeps the drawing tool; with nothing in progress it leaves the tool; with no tool, clears the selection.</summary>
    public void Escape()
    {
        if (Tool is { } t)
        {
            var inProgress = t.Preview().Count > 0;
            t.Cancel();
            if (inProgress && _toolFactory is { } f)
            {
                Tool = f();
                Tool.Move(_cursor ?? Point3.Origin);
                ToolChanged?.Invoke();
                InvalidateVisual();
            }
            else EndTool();
        }
        else if (_ws.Selection.Count > 0) _ws.Select(Array.Empty<Entity>());
    }

    public void ToolKey(string key)
    {
        if (Tool is not { } t) return;
        if (key == "Enter") t.Finish();
        else if (key == "C") t.Close();
        AfterToolStep(t);
    }

    public bool ToolType(string text)
    {
        if (Tool is not { } t) return false;
        var ok = t.Type(text);
        AfterToolStep(t);
        return ok;
    }

    private void AfterToolStep(DrawTool t)
    {
        if (t.Done)
        {
            if (_toolFactory is { } f && !_stopRepeat)
            {
                Tool = f();
                Tool.Move(_cursor ?? Point3.Origin);
            }
            else EndTool();
        }
        _stopRepeat = false;
        ToolChanged?.Invoke();
        InvalidateVisual();
    }

    private bool _stopRepeat;

    public void ApplyProjection()
    {
        Camera.Perspective = _options.ViewProjectionMode == ProjectionMode.Perspective;
        Camera.FocalLength = _options.ViewFocalLengthScale;
        MarkDirty();
    }

    public void ZoomFit()
    {
        var box = Box3.Empty;
        foreach (var e in _ws.Drawing.VisibleEntities)
        {
            var b = e.Extents();
            if (!b.IsEmpty) box = box.Union(b);
        }
        if (box.IsEmpty)
        {
            var stock = _ws.Drawing.Machining.Stock;
            if (stock.IsDefined) box = new Box3(new Point3(stock.OffsetX, stock.OffsetY, 0), new Point3(stock.OffsetX + stock.SizeX, stock.OffsetY + stock.SizeY, 0));
            else box = new Box3(new Point3(-10, -10, 0), new Point3(100, 100, 0));
        }
        ZoomTo(box);
    }

    public void ZoomTo(Box3 box)
    {
        Camera.Width = Math.Max(Bounds.Width, 1);
        Camera.Height = Math.Max(Bounds.Height, 1);
        Camera.Fit(box);
        MarkDirty();
    }

    public void ResetView()
    {
        Camera.SetPlane(ViewPlane.XY);
        ZoomFit();
    }

    public void SetPlane(ViewPlane plane)
    {
        Camera.SetPlane(plane);
        MarkDirty();
    }

    public void Zoom(double factor)
    {
        Camera.ZoomAt(Bounds.Width / 2, Bounds.Height / 2, factor);
        MarkDirty();
    }

    public void ActualSize()
    {
        Camera.ActualSize(_ws.Drawing.Units == Units.Inch);
        MarkDirty();
    }

    public void PanBy(double dx, double dy)
    {
        Camera.Pan(dx, dy);
        MarkDirty();
    }

    public void MarkDirty()
    {
        _sceneDirty = true;
        InvalidateVisual();
    }

    // ------------------------------------------------------------------ input

    private Point3? World(Point p) => Camera.Unproject(p.X, p.Y);

    private double Tolerance => 8 / Camera.Scale;

    private double MinorGrid => _options.GridFor(_ws.Drawing.Units).Minor;

    private SnapResult Snapped(Point3 p)
    {
        if (!_options.SnapToGrid && !_options.SnapToPoints) return new SnapResult(p, SnapKind.None);
        return Picking.Snap(_ws.Drawing, p, Tolerance, _options.SnapToGrid ? MinorGrid : 0, _options.SnapToPoints);
    }

    private bool RotateGesture(PointerPressedEventArgs e, PointerPointProperties props) => _options.RotationMode switch
    {
        RotationMode.AltLeft => props.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Alt),
        RotationMode.LeftMiddle => props.IsLeftButtonPressed && _middleDown,
        _ => props.IsLeftButtonPressed && _rightDown,
    };

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        var pos = e.GetPosition(this);
        _last = _pressPoint = pos;
        _dragging = false;
        switch (props.PointerUpdateKind)
        {
            case PointerUpdateKind.MiddleButtonPressed:
                _middleDown = true;
                _panning = _options.RotationMode != RotationMode.LeftMiddle;
                break;
            case PointerUpdateKind.RightButtonPressed:
                _rightDown = true;
                break;
            case PointerUpdateKind.LeftButtonPressed:
                _leftDown = true;
                if (e.ClickCount == 2 && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) { ResetView(); break; }
                if (FreeView)
                {
                    _panning = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                    _rotating = !_panning;
                    break;
                }
                if (_middleDown && _options.RotationMode == RotationMode.LeftMiddle || _rightDown && _options.RotationMode == RotationMode.LeftRight
                    || _options.RotationMode == RotationMode.AltLeft && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
                {
                    _rotating = true;
                    _panning = false;
                    break;
                }
                if (Tool is { } t)
                {
                    if (!Camera.IsTopView || World(pos) is not { } w) break;
                    t.Shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                    t.Ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
                    t.PickTolerance = Tolerance;
                    var p = Snapped(w).Point;
                    t.Click(p);
                    t.Move(p);
                    AfterToolStep(t);
                    break;
                }
                if (!Locked && e.ClickCount == 2 && World(pos) is { } dw && Picking.Pick(_ws.Drawing, dw, Tolerance) is { } hit)
                {
                    EntityDoubleClicked?.Invoke(hit);
                    break;
                }
                if (!Locked && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && _ws.Selection.Count > 0 && Camera.IsTopView)
                {
                    _freeMove = true;
                    break;
                }
                _rectSelecting = true;
                break;
        }
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var pos = e.GetPosition(this);
        var (dx, dy) = (pos.X - _last.X, pos.Y - _last.Y);
        _last = pos;
        if (Math.Abs(pos.X - _pressPoint.X) + Math.Abs(pos.Y - _pressPoint.Y) > 4) _dragging = true;
        if (_rotating && _leftDown)
        {
            Camera.Rotate(dx * 0.5, dy * 0.5);
            MarkDirty();
        }
        else if (_panning && (_middleDown || FreeView && _leftDown))
        {
            Camera.Pan(dx, dy);
            MarkDirty();
        }
        _cursor = World(pos);
        if (_cursor is { } c && Tool is { } t && Camera.IsTopView)
        {
            _snap = Snapped(c);
            t.Move(_snap.Point);
        }
        else _snap = default;
        CursorMoved?.Invoke(_snap.Kind != SnapKind.None ? _snap.Point : _cursor);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var kind = e.InitialPressMouseButton;
        var pos = e.GetPosition(this);
        if (kind == MouseButton.Left)
        {
            if (_rectSelecting && Tool is null && World(pos) is { } w)
            {
                var additive = e.KeyModifiers.HasFlag(KeyModifiers.Control);
                if (_dragging && World(_pressPoint) is { } a)
                {
                    var inside = Picking.Inside(_ws.Drawing, a, w);
                    _ws.SelectExpanded(additive ? _ws.Selection.Union(inside) : inside);
                }
                else
                {
                    var hit = Picking.Pick(_ws.Drawing, w, Tolerance);
                    if (hit is null) { if (!additive) _ws.Select(Array.Empty<Entity>()); }
                    else if (additive) _ws.ToggleSelection(hit);
                    else _ws.SelectExpanded(new[] { hit });
                }
            }
            if (_freeMove && _dragging && World(_pressPoint) is { } from && World(pos) is { } to)
                EditCommands.Move(_ws, _ws.Selection.ToList(), to.X - from.X, to.Y - from.Y);
            _leftDown = _rotating = _rectSelecting = _freeMove = false;
            _panning = _middleDown;
        }
        else if (kind == MouseButton.Middle)
        {
            if (!_dragging && !FreeView && Tool is { } t)
            {
                if (t.Preview().Count == 0) _stopRepeat = true;
                t.Finish();
                AfterToolStep(t);
                if (_stopRepeat || t.Done && Tool is null) EndTool();
            }
            _middleDown = _panning = false;
        }
        else if (kind == MouseButton.Right)
        {
            if (!_dragging) ContextMenuRequested?.Invoke(pos);
            _rightDown = false;
        }
        e.Pointer.Capture(null);
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        var pos = e.GetPosition(this);
        Camera.ZoomAt(pos.X, pos.Y, e.Delta.Y > 0 ? 1.15 : 1 / 1.15);
        MarkDirty();
    }

    // ------------------------------------------------------------------ drawing

    private static Color ToColor(Rgb c, byte alpha = 255) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>A view colour: the option when set, else the token of the active theme.</summary>
    private Rgb Tok(string token) => Palette.View(_options, token);

    private Color Col(string token, byte alpha = 255) => ToColor(Tok(token), alpha);

    private static Color Blend(Rgb c, Rgb background, double fade) => Color.FromRgb(
        (byte)(c.R * (1 - fade) + background.R * fade), (byte)(c.G * (1 - fade) + background.G * fade), (byte)(c.B * (1 - fade) + background.B * fade));

    private Point Screen(Point3 p)
    {
        var (x, y, _) = Camera.Project(p);
        return new Point(x, y);
    }

    public override void Render(DrawingContext context)
    {
        Camera.Width = Math.Max(Bounds.Width, 1);
        Camera.Height = Math.Max(Bounds.Height, 1);
        var r = Camera.Rotation;
        var key = (Camera.Scale, Camera.Target.X, Camera.Target.Y, Camera.Target.Z, r[0, 0] + r[0, 1] * 7 + r[0, 2] * 13 + r[1, 0] * 17 + r[1, 1] * 19 + r[1, 2] * 23,
            r[2, 0] + r[2, 1] * 3 + r[2, 2] * 5, Camera.Width, Camera.Perspective, Camera.Height, Camera.FocalLength);
        if (key != _cameraKey) { _cameraKey = key; _sceneDirty = true; }

        context.FillRectangle(new SolidColorBrush(Col("ViewBackground")), new Rect(Bounds.Size));
        DrawBitmaps(context);
        if (_sceneDirty) Rebuild();
        foreach (var b in _scene) context.DrawGeometry(b.Fill, b.Pen, b.Geometry);
        DrawOverlay(context);
        if (Annotation is { } annotation) DrawAnnotation(context, annotation);
    }

    private readonly Dictionary<BitmapEntity, (string Key, Avalonia.Media.Imaging.Bitmap? Image)> _images = new();

    // The image is mapped to the screen through three projected corners, so it follows any view orientation.
    private void DrawBitmaps(DrawingContext context)
    {
        foreach (var e in _ws.Drawing.VisibleEntities.OfType<BitmapEntity>())
        {
            if (!e.DisplayBitmap) continue;
            var path = e.FullPath;
            var key = File.Exists(path) ? path + File.GetLastWriteTimeUtc(path).Ticks : "";
            if (!_images.TryGetValue(e, out var cached) || cached.Key != key)
            {
                cached.Image?.Dispose();
                Avalonia.Media.Imaging.Bitmap? image = null;
                try { if (key != "") image = new Avalonia.Media.Imaging.Bitmap(path); }
                catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException) { }
                _images[e] = cached = (key, image);
            }
            if (cached.Image is not { } bmp || e.Width <= 0 || e.Height <= 0) continue;
            Point Corner(double dx, double dy) => Screen(e.Transform.Transform(new Point3(e.Position.X + dx, e.Position.Y + dy, e.Position.Z)));
            Point topLeft = Corner(0, e.Height), topRight = Corner(e.Width, e.Height), bottomLeft = Corner(0, 0);
            var ux = (topRight.X - topLeft.X) / bmp.PixelSize.Width;
            var uy = (topRight.Y - topLeft.Y) / bmp.PixelSize.Width;
            var vx = (bottomLeft.X - topLeft.X) / bmp.PixelSize.Height;
            var vy = (bottomLeft.Y - topLeft.Y) / bmp.PixelSize.Height;
            using (context.PushTransform(new Matrix(ux, uy, vx, vy, topLeft.X, topLeft.Y)))
                context.DrawImage(bmp, new Rect(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height));
        }
    }

    private void Rebuild()
    {
        _sceneDirty = false;
        _scene.Clear();
        var drawing = _ws.Drawing;
        var bucket = (int)Math.Floor(Math.Log2(Math.Max(Camera.Scale, 1e-9)) * 2);
        if (_flatRevision != _ws.Revision || _flatBucket != bucket)
        {
            _flat.Clear();
            (_flatRevision, _flatBucket) = (_ws.Revision, bucket);
        }
        var tolerance = Math.Max(0.5 / Camera.Scale, 1e-6);
        var background = Tok("ViewBackground");
        var hasSelection = _ws.Selection.Count > 0;
        var fade = hasSelection ? Math.Clamp(_options.SelectFade / 100, 0, 1) : 0;
        var selected = new HashSet<Entity>(_ws.Selection);
        var highlighted = new HashSet<Entity>(Tool is PickSourcesTool pick ? pick.Picked : Highlight);

        if (_options.ShowGrid) AddGrid();
        if (ShowAxis) AddAxes();
        if (drawing.ShowStock) AddStock();

        var geoms = new Dictionary<(Color, bool), StreamGeometryContext>();
        var made = new List<((Color, bool), StreamGeometry)>();
        StreamGeometryContext Ctx((Color, bool) k)
        {
            if (geoms.TryGetValue(k, out var c)) return c;
            var g = new StreamGeometry();
            made.Add((k, g));
            return geoms[k] = g.Open();
        }

        foreach (var layer in drawing.Layers)
        {
            if (!layer.Visible) continue;
            foreach (var e in layer.Entities)
            {
                if (!e.Visible) continue;
                var isSel = selected.Contains(e) || highlighted.Contains(e);
                var colour = selected.Contains(e) ? Col("ViewSelection") : highlighted.Contains(e) ? Col("Accent") : fade > 0 ? Blend(layer.Color, background, fade) : ToColor(layer.Color);
                var ctx = Ctx((colour, isSel));
                if (e is PointListEntity pl)
                {
                    foreach (var p in pl.Points.Select(q => e.Transform.IsIdentity ? q : e.Transform.Transform(q)))
                    {
                        var s = Screen(p);
                        ctx.BeginFigure(new Point(s.X - 3, s.Y), false);
                        ctx.LineTo(new Point(s.X + 3, s.Y));
                        ctx.EndFigure(false);
                        ctx.BeginFigure(new Point(s.X, s.Y - 3), false);
                        ctx.LineTo(new Point(s.X, s.Y + 3));
                        ctx.EndFigure(false);
                    }
                    continue;
                }
                if (e is SurfaceEntity sf)
                {
                    if (_options.View3DWireframe) AddWireframe(sf, ctx);
                    else AddShaded(sf, colour);
                    continue;
                }
                if (e is BitmapEntity { DisplayVectors: false }) continue;
                if (!_flat.TryGetValue(e, out var shapes))
                    _flat[e] = shapes = EntityConvert.ToPolylines(e, tolerance).Select(p => p.Flatten(tolerance).ToArray()).ToList();
                foreach (var pts in shapes)
                {
                    if (pts.Length < 2) continue;
                    ctx.BeginFigure(Screen(pts[0]), false);
                    for (var i = 1; i < pts.Length; i++) ctx.LineTo(Screen(pts[i]));
                    ctx.EndFigure(false);
                }
            }
        }
        foreach (var (k, g) in made)
        {
            geoms[k].Dispose();
            _scene.Add(new Batch(new Pen(new SolidColorBrush(k.Item1), k.Item2 ? 2 : 1), g));
        }
        if (drawing.ShowToolpaths) AddToolpaths();
        if (drawing.ShowNests && Camera.IsTopView) AddNests();
    }

    private void AddWireframe(SurfaceEntity sf, StreamGeometryContext ctx)
    {
        var edges = new HashSet<(int, int)>();
        for (var i = 0; i + 2 < sf.Faces.Count; i += 3)
            for (var k = 0; k < 3; k++)
            {
                int a = sf.Faces[i + k], b = sf.Faces[i + (k + 1) % 3];
                if (!edges.Add((Math.Min(a, b), Math.Max(a, b)))) continue;
                ctx.BeginFigure(Screen(sf.Transform.Transform(sf.Vertices[a])), false);
                ctx.LineTo(Screen(sf.Transform.Transform(sf.Vertices[b])));
                ctx.EndFigure(false);
            }
    }

    /// <summary>Fills the triangles back to front (painter's order), lighter the more a face looks at the viewer;
    /// consecutive faces of the same shade share one geometry.</summary>
    private void AddShaded(SurfaceEntity sf, Color colour)
    {
        const int Levels = 12;
        var faces = new List<(double Depth, int Level, Point A, Point B, Point C)>();
        for (var i = 0; i + 2 < sf.Faces.Count; i += 3)
        {
            Point3 a = sf.Transform.Transform(sf.Vertices[sf.Faces[i]]), b = sf.Transform.Transform(sf.Vertices[sf.Faces[i + 1]]), c = sf.Transform.Transform(sf.Vertices[sf.Faces[i + 2]]);
            var facing = SurfaceShading.Facing(a, b, c, Camera.Rotation);
            if (facing <= 0 && _options.BackfaceCulling) continue;
            var (pa, pb, pc) = (Camera.Project(a), Camera.Project(b), Camera.Project(c));
            var level = (int)Math.Round(Math.Abs(facing) * (Levels - 1));
            faces.Add(((pa.Depth + pb.Depth + pc.Depth) / 3, level, new Point(pa.X, pa.Y), new Point(pb.X, pb.Y), new Point(pc.X, pc.Y)));
        }
        faces.Sort((x, y) => x.Depth.CompareTo(y.Depth));
        StreamGeometry? geom = null;
        StreamGeometryContext? ctx = null;
        var current = -1;
        void Flush()
        {
            if (ctx is null) return;
            ctx.Dispose();
            var f = 0.25 + 0.75 * current / (Levels - 1);
            var fill = new SolidColorBrush(Color.FromRgb((byte)(colour.R * f), (byte)(colour.G * f), (byte)(colour.B * f)));
            _scene.Add(new Batch(new Pen(fill, 0.7), geom!, fill)); // the stroke hides seams between faces
            ctx = null;
        }
        foreach (var f in faces)
        {
            if (f.Level != current) { Flush(); current = f.Level; geom = new StreamGeometry(); ctx = geom.Open(); }
            ctx!.BeginFigure(f.A, true);
            ctx.LineTo(f.B);
            ctx.LineTo(f.C);
            ctx.EndFigure(true);
        }
        Flush();
    }

    private void AddGrid()
    {
        var g = _options.GridFor(_ws.Drawing.Units);
        var top = Camera.IsTopView;
        double x0 = g.MinX, x1 = g.MaxX, y0 = g.MinY, y1 = g.MaxY;
        if (top && Camera.Unproject(0, Camera.Height) is { } bl && Camera.Unproject(Camera.Width, 0) is { } tr)
        {
            x0 = Math.Max(x0, bl.X); x1 = Math.Min(x1, tr.X);
            y0 = Math.Max(y0, bl.Y); y1 = Math.Min(y1, tr.Y);
        }
        if (x1 <= x0 || y1 <= y0) return;
                void Lines(double step, string token)
        {
            var color = Col(token);
            if (step <= 0 || (x1 - x0) / step > 2000 || (y1 - y0) / step > 2000) return;
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                for (var x = Math.Ceiling(x0 / step - 1e-9) * step; x <= x1 + 1e-9; x += step)
                {
                    ctx.BeginFigure(Screen(new Point3(x, g.MinY < y0 ? y0 : g.MinY, 0)), false);
                    ctx.LineTo(Screen(new Point3(x, y1, 0)));
                    ctx.EndFigure(false);
                }
                for (var y = Math.Ceiling(y0 / step - 1e-9) * step; y <= y1 + 1e-9; y += step)
                {
                    ctx.BeginFigure(Screen(new Point3(x0, y, 0)), false);
                    ctx.LineTo(Screen(new Point3(x1, y, 0)));
                    ctx.EndFigure(false);
                }
            }
            _scene.Add(new Batch(new Pen(new SolidColorBrush(color), 1), geom));
        }
        if (g.Minor * Camera.Scale >= 5) Lines(g.Minor, "ViewGrid");
        if (g.Major * Camera.Scale >= 5) Lines(g.Major, "ViewGridMajor");
    }

    private void AddAxes()
    {
        var len = 50 / Camera.Scale;
        void Axis(Point3 to, Color c)
        {
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(Screen(Point3.Origin), false);
                ctx.LineTo(Screen(to));
                ctx.EndFigure(false);
            }
            _scene.Add(new Batch(new Pen(new SolidColorBrush(c), 1.5), geom));
        }
        Axis(new Point3(len, 0, 0), Col("ViewAxisX"));
        Axis(new Point3(0, len, 0), Col("ViewAxisY"));
        if (!Camera.IsTopView) Axis(new Point3(0, 0, len), Col("ViewAxisZ"));
    }

    private void AddStock()
    {
        var stock = _ws.Drawing.Machining.Stock;
        if (!stock.IsDefined) return;
        var (x0, y0, x1, y1) = (stock.OffsetX, stock.OffsetY, stock.OffsetX + stock.SizeX, stock.OffsetY + stock.SizeY);
        var (z0, z1) = (stock.Surface - stock.SizeZ, stock.Surface);
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            foreach (var z in new[] { z0, z1 })
            {
                ctx.BeginFigure(Screen(new Point3(x0, y0, z)), false);
                ctx.LineTo(Screen(new Point3(x1, y0, z)));
                ctx.LineTo(Screen(new Point3(x1, y1, z)));
                ctx.LineTo(Screen(new Point3(x0, y1, z)));
                ctx.EndFigure(true);
            }
            foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) })
            {
                ctx.BeginFigure(Screen(new Point3(x, y, z0)), false);
                ctx.LineTo(Screen(new Point3(x, y, z1)));
                ctx.EndFigure(false);
            }
        }
        _scene.Add(new Batch(new Pen(new SolidColorBrush(ToColor(stock.Color)), 1, DashStyle.Dash), geom));
    }

    private void AddToolpaths()
    {
        var drawing = _ws.Drawing;
        var selectedOnly = drawing.ToolpathVisibility == ToolpathVisibility.SelectedOnly;
        var arcStep = Math.Max(_options.ArcDisplayDegrees, 0.5) * Math.PI / 180;
        var feed = new StreamGeometry();
        var arcs = new StreamGeometry();
        var rapids = new StreamGeometry();
        var current = new StreamGeometry();
        var widthBatches = new List<Batch>();
        using (var feedCtx = feed.Open())
        using (var arcCtx = arcs.Open())
        using (var rapidCtx = rapids.Open())
        using (var currentCtx = current.Open())
        {
            var index = 0;
            foreach (var part in drawing.Machining.Parts)
                foreach (var mop in part.Mops)
                {
                    if (!_ws.Toolpaths.TryGetValue(mop, out var path)) continue;
                    if (selectedOnly && !SelectedMops.Contains(mop)) continue;
                    index++;
                    if (Filter is { } f && !f.Shows(index)) continue;
                    var diameter = drawing.ShowCutWidths && Camera.IsTopView ? CutDiameter(part, mop) : 0;
                    var followDiameter = diameter > 0 && path.FollowUp is not null ? FollowUpDiameter(part, mop) : 0;
                    var widths = new StreamGeometry();
                    var followWidths = new StreamGeometry();
                    var highlight = Filter is { Highlight: true, MaxIndex: var max } && max == index;
                    var lineCtx = highlight ? currentCtx : feedCtx;
                    var curveCtx = highlight ? currentCtx : arcCtx;
                    var arrowDone = false;
                    using (var mainCtx = widths.Open())
                    using (var followCtx = followWidths.Open())
                    {
                        Point3? at = null;
                        var moveNo = 0;
                        foreach (var m in path.FollowUp is null ? path.Moves : path.Moves.Concat(path.FollowUp.Moves))
                        {
                            // The V-Carve flat clearing (FollowUp) is cut by its own tool, so its width differs.
                            var widthCtx = moveNo++ < path.Moves.Count ? mainCtx : followCtx;
                            var width = widthCtx == mainCtx ? diameter : followDiameter;
                            if (at is { } from)
                            {
                                switch (m.Type)
                                {
                                    case MoveType.Rapid when drawing.ShowRapids:
                                        rapidCtx.BeginFigure(Screen(from), false);
                                        rapidCtx.LineTo(Screen(m.End));
                                        rapidCtx.EndFigure(false);
                                        break;
                                    case MoveType.Line:
                                        lineCtx.BeginFigure(Screen(from), false);
                                        lineCtx.LineTo(Screen(m.End));
                                        lineCtx.EndFigure(false);
                                        if (!arrowDone) { arrowDone = true; Arrow(lineCtx, Screen(from), Screen(m.End)); }
                                        if (width > 0)
                                        {
                                            widthCtx.BeginFigure(Screen(from), false);
                                            widthCtx.LineTo(Screen(m.End));
                                            widthCtx.EndFigure(false);
                                        }
                                        break;
                                    case MoveType.ArcCw or MoveType.ArcCcw:
                                        var pts = ArcPoints(from, m, arcStep);
                                        curveCtx.BeginFigure(Screen(from), false);
                                        foreach (var p in pts) curveCtx.LineTo(Screen(p));
                                        curveCtx.EndFigure(false);
                                        if (!arrowDone) { arrowDone = true; Arrow(curveCtx, Screen(from), Screen(pts[0])); }
                                        if (width > 0)
                                        {
                                            widthCtx.BeginFigure(Screen(from), false);
                                            foreach (var p in pts) widthCtx.LineTo(Screen(p));
                                            widthCtx.EndFigure(false);
                                        }
                                        break;
                                    case MoveType.Drill when m.Cycle is { } c:
                                        feedCtx.BeginFigure(Screen(new Point3(m.End.X, m.End.Y, c.Retract)), false);
                                        feedCtx.LineTo(Screen(new Point3(m.End.X, m.End.Y, c.Bottom)));
                                        feedCtx.EndFigure(false);
                                        break;
                                }
                            }
                            if (m.Type != MoveType.Script) at = m.End;
                        }
                    }
                    foreach (var (d, g) in new[] { (diameter, widths), (followDiameter, followWidths) })
                        if (d > 0)
                            widthBatches.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewCutWidth", 70)), Math.Max(d * Camera.Scale, 1), null, PenLineCap.Round, PenLineJoin.Round), g));
                }
        }
        _scene.AddRange(widthBatches);
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewRapid")), 1, new DashStyle(new double[] { 2, 4 }, 0)), rapids));
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewToolpathLine")), 1.2), feed));
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewToolpathArc")), 1.2), arcs));
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewSelection")), 2), current));
    }

    /// <summary>Dotted outline and a red triangle for every nest copy of the Parts that have nesting.</summary>
    private void AddNests()
    {
        var outlines = new StreamGeometry();
        var marks = new StreamGeometry();
        using (var o = outlines.Open())
        using (var t = marks.Open())
            foreach (var part in _ws.Drawing.Machining.Parts.Where(p => p.Nesting.Method != NestMethod.None))
            {
                var (extent, offsets) = _ws.NestLayout(part);
                if (extent.IsEmpty) continue;
                var z = extent.Min.Z;
                foreach (var at in offsets)
                {
                    var (x0, y0, x1, y1) = (extent.Min.X + at.X, extent.Min.Y + at.Y, extent.Max.X + at.X, extent.Max.Y + at.Y);
                    o.BeginFigure(Screen(new Point3(x0, y0, z)), false);
                    o.LineTo(Screen(new Point3(x1, y0, z)));
                    o.LineTo(Screen(new Point3(x1, y1, z)));
                    o.LineTo(Screen(new Point3(x0, y1, z)));
                    o.EndFigure(true);
                    var c = Screen(new Point3((x0 + x1) / 2, (y0 + y1) / 2, z));
                    t.BeginFigure(new Point(c.X, c.Y - 5), true);
                    t.LineTo(new Point(c.X + 5, c.Y + 4));
                    t.LineTo(new Point(c.X - 5, c.Y + 4));
                    t.EndFigure(true);
                }
            }
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Col("ViewCutWidth", 160)), 1, new DashStyle(new double[] { 1, 3 }, 0)), outlines));
        _scene.Add(new Batch(new Pen(new SolidColorBrush(Colors.Red), 1), marks));
    }

    /// <summary>Draws a small arrow head at `from` pointing toward `to` (shows the toolpath direction).</summary>
    private static void Arrow(StreamGeometryContext ctx, Point from, Point to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-9) return;
        dx /= len;
        dy /= len;
        var tip = new Point(from.X + dx * 9, from.Y + dy * 9);
        ctx.BeginFigure(new Point(tip.X - dx * 7 - dy * 3.5, tip.Y - dy * 7 + dx * 3.5), false);
        ctx.LineTo(tip);
        ctx.LineTo(new Point(tip.X - dx * 7 + dy * 3.5, tip.Y - dy * 7 - dx * 3.5));
        ctx.EndFigure(false);
    }

    private double CutDiameter(Part part, Mop mop)
    {
        var ctx = _ws.ContextFor(part, mop);
        return ctx.ResolveTool(_ws.ToolsFor(ctx)).Diameter;
    }

    private double FollowUpDiameter(Part part, Mop mop)
    {
        var ctx = _ws.ContextFor(part, mop);
        return ctx.ResolveTool(_ws.ToolsFor(ctx), MopProp.FlatClearingTool).Entry?.Diameter ?? 0;
    }

    private static List<Point3> ArcPoints(Point3 from, Move m, double step)
    {
        var a0 = Math.Atan2(from.Y - m.Center.Y, from.X - m.Center.X);
        var a1 = Math.Atan2(m.End.Y - m.Center.Y, m.End.X - m.Center.X);
        var radius = Math.Sqrt((from.X - m.Center.X) * (from.X - m.Center.X) + (from.Y - m.Center.Y) * (from.Y - m.Center.Y));
        var sweep = a1 - a0;
        if (m.Type == MoveType.ArcCcw) while (sweep <= 1e-12) sweep += 2 * Math.PI;
        else while (sweep >= -1e-12) sweep -= 2 * Math.PI;
        var n = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / step));
        var pts = new List<Point3>(n);
        for (var i = 1; i <= n; i++)
        {
            var a = a0 + sweep * i / n;
            pts.Add(i == n ? m.End : new Point3(m.Center.X + radius * Math.Cos(a), m.Center.Y + radius * Math.Sin(a), from.Z + (m.End.Z - from.Z) * i / n));
        }
        return pts;
    }

    private void DrawOverlay(DrawingContext context)
    {
        var red = new Pen(new SolidColorBrush(Col("ViewMarker")), 1.5);
        foreach (var mop in _ws.Drawing.Machining.Parts.SelectMany(p => p.Mops))
            if (mop.StartPoint is { } sp && Camera.IsTopView && (SelectedMops.Contains(mop) || _ws.Toolpaths.ContainsKey(mop)))
                context.DrawEllipse(null, red, Screen(sp), 4, 4);
        foreach (var mop in SelectedMops.Where(m => m.TabPoints.Count > 0))
            foreach (var tab in mop.TabPoints)
                context.DrawRectangle(null, red, new Rect(Screen(tab).X - 5, Screen(tab).Y - 5, 10, 10));
        if (Camera.IsTopView && _ws.Drawing.Machining.MachiningOrigin is { } mo)
        {
            var o = Screen(mo);
            context.DrawLine(red, new Point(o.X - 5, o.Y - 5), new Point(o.X + 5, o.Y + 5));
            context.DrawLine(red, new Point(o.X - 5, o.Y + 5), new Point(o.X + 5, o.Y - 5));
        }
        if (Tool is { } t)
        {
            var colour = new SolidColorBrush(Col("ViewHover"));
            var pen = new Pen(colour, 1.5, DashStyle.Dash);
            var tol = Math.Max(0.5 / Camera.Scale, 1e-6);
            foreach (var e in t.Preview())
            {
                foreach (var poly in EntityConvert.ToPolylines(e, tol))
                {
                    var pts = poly.Flatten(tol);
                    for (var i = 1; i < pts.Count; i++) context.DrawLine(pen, Screen(pts[i - 1]), Screen(pts[i]));
                }
                if (e is PointListEntity pl)
                    foreach (var p in pl.Points) context.DrawEllipse(colour, null, Screen(p), 2.5, 2.5);
            }
            if (_snap.Kind != SnapKind.None)
            {
                var s = Screen(_snap.Point);
                var marker = new Pen(new SolidColorBrush(Col("ViewMarker")), 2);
                if (_snap.Kind == SnapKind.Grid) context.DrawLine(marker, new Point(s.X - 4, s.Y), new Point(s.X + 4, s.Y));
                context.DrawRectangle(null, marker, new Rect(s.X - 5, s.Y - 5, 10, 10));
            }
        }
        if (_freeMove && _dragging && World(_pressPoint) is { } a && World(_last) is { } b)
        {
            var ghost = new Pen(new SolidColorBrush(Col("ViewHover")), 1.5, DashStyle.Dash);
            var tol = Math.Max(0.5 / Camera.Scale, 1e-6);
            foreach (var e in _ws.Selection)
                foreach (var poly in EntityConvert.ToPolylines(e, tol))
                {
                    var pts = poly.Flatten(tol);
                    for (var i = 1; i < pts.Count; i++)
                        context.DrawLine(ghost, Screen(new Point3(pts[i - 1].X + b.X - a.X, pts[i - 1].Y + b.Y - a.Y, pts[i - 1].Z)), Screen(new Point3(pts[i].X + b.X - a.X, pts[i].Y + b.Y - a.Y, pts[i].Z)));
                }
        }
        if (_rectSelecting && _dragging && _leftDown && Tool is null)
        {
            var rect = new Rect(Math.Min(_pressPoint.X, _last.X), Math.Min(_pressPoint.Y, _last.Y), Math.Abs(_last.X - _pressPoint.X), Math.Abs(_last.Y - _pressPoint.Y));
            context.DrawRectangle(new SolidColorBrush(Col("ViewHover", 40)), new Pen(new SolidColorBrush(Col("ViewHover")), 1, DashStyle.Dash), rect);
        }
    }

    /// <summary>Draws the screenshot annotation after the overlay: edge ticks and values, origin, scale bar and entity labels.</summary>
    private void DrawAnnotation(DrawingContext context, ViewAnnotation annotation)
    {
        var w = Math.Max(Bounds.Width, 1);
        var h = Math.Max(Bounds.Height, 1);
        var textBrush = new SolidColorBrush(Col("ViewText"));
        var backBrush = new SolidColorBrush(Col("ViewBackground"));
        var tickPen = new Pen(new SolidColorBrush(Col("ViewGridMajor")), 1);
        FormattedText Text(string s) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 11, textBrush);
        void Label(FormattedText ft, Point topLeft)
        {
            var p = new Point(
                Math.Clamp(topLeft.X, 0, Math.Max(0, w - ft.Width)),
                Math.Clamp(topLeft.Y, 0, Math.Max(0, h - ft.Height)));
            context.FillRectangle(backBrush, new Rect(p.X - 1, p.Y - 1, ft.Width + 2, ft.Height + 2));
            context.DrawText(ft, p);
        }
        foreach (var t in annotation.XTicks)
        {
            context.DrawLine(tickPen, new Point(t.Position, h), new Point(t.Position, h - 6));
            var ft = Text(ViewAnnotation.FormatValue(t.Value));
            Label(ft, new Point(t.Position - ft.Width / 2, h - 6 - ft.Height - 2));
        }
        foreach (var t in annotation.YTicks)
        {
            context.DrawLine(tickPen, new Point(0, t.Position), new Point(6, t.Position));
            var ft = Text(ViewAnnotation.FormatValue(t.Value));
            Label(ft, new Point(8, t.Position - ft.Height / 2));
        }
        if (annotation.Origin is { } o)
        {
            var markerPen = new Pen(new SolidColorBrush(Col("ViewMarker")), 1.5);
            var p = new Point(o.X, o.Y);
            context.DrawEllipse(null, markerPen, p, 4, 4);
            Label(Text("0,0"), new Point(p.X + 6, p.Y + 6));
        }
        if (annotation.ScaleBar is { } bar)
        {
            var x1 = w - 10;
            var x0 = x1 - bar.PixelLength;
            var y = h - 30;
            var barPen = new Pen(textBrush, 1.5);
            context.DrawLine(barPen, new Point(x0, y), new Point(x1, y));
            context.DrawLine(barPen, new Point(x0, y - 3), new Point(x0, y + 3));
            context.DrawLine(barPen, new Point(x1, y - 3), new Point(x1, y + 3));
            var ft = Text(bar.Label);
            Label(ft, new Point((x0 + x1) / 2 - ft.Width / 2, y - ft.Height - 3));
        }
        foreach (var label in annotation.Labels)
            Label(Text(label.EntityId.ToString(CultureInfo.InvariantCulture)), new Point(label.X + 4, label.Y + 4));
    }

}

/// <summary>Toolpath view filter state (ui-viewport.md): shows toolpaths up to an index in execution order.</summary>
public sealed class ToolpathFilter
{
    public int MaxIndex { get; set; } = int.MaxValue;

    /// <summary>Draws the toolpath at MaxIndex in a highlight colour.</summary>
    public bool Highlight { get; set; } = true;
    public bool Shows(int index) => index <= MaxIndex;
}
