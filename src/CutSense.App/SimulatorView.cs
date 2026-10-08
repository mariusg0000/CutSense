// WHAT: OpenGL viewport of the material removal simulator (cam-simulator.md): draws the heightmap of a
// MaterialSimulator as a silver shaded solid (top surface, side walls, bottom), the tool at its position,
// and cells where a rapid cut into material in red. Mouse: left drag rotates (Ctrl: 15 degree steps around
// one axis), middle or Shift+left drag pans, wheel zooms to the cursor; GoTo switches to an axis view.
// HOW: Only this control uses OpenGL (Avalonia OpenGlControlBase); the CAD viewport stays CPU drawn. The top
// surface has one vertex per cell (position, normal from neighbouring heights, rapid flag) and a static
// index buffer; the changed rectangle from MaterialSimulator.TakeDirty is re-uploaded row by row with
// glBufferSubData. Walls and bottom are a small buffer rebuilt when the dirty rectangle touches the border.
// Functions missing from Avalonia's GlInterface are loaded through GetProcAddress. Rendering and the
// simulator run on the UI thread, so no locking.
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using CutSense.Core.Cam.Simulation;
using static Avalonia.OpenGL.GlConsts;

namespace CutSense.App;

public sealed unsafe class SimulatorView : OpenGlControlBase
{
    private const int Floats = 7;
    private const int GlUnsignedInt = 0x1405;
    private const int GlDynamicDraw = 0x88E8;
    private const int ToolSegments = 32;

    private delegate void BufferSubDataFn(int target, IntPtr offset, IntPtr size, IntPtr data);
    private delegate void Uniform4fFn(int location, float x, float y, float z, float w);

    private BufferSubDataFn _bufferSubData = null!;
    private Uniform4fFn _uniform4f = null!;
    private int _program, _mvpLoc, _rotLoc, _colorLoc;
    private int _stockVao, _stockVbo, _stockEbo, _wallVao, _wallVbo, _toolVao, _toolVbo;
    private int _stockIndices, _wallVertices, _toolVertices;
    private MaterialSimulator? _sim;
    private bool _rebuild, _fit;
    private SimTool? _toolBuilt;
    private float[] _row = Array.Empty<float>();
    private readonly SimulatorCamera _camera = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame;
    private Point _pressed, _last;
    private bool _rotating, _panning;

    public SimulatorView()
    {
        Focusable = true;
    }

    /// <summary>The simulation shown; set a new one to replace the stock. The view fits and shows it in Iso.</summary>
    public MaterialSimulator? Simulator
    {
        get => _sim;
        set
        {
            _sim = value;
            _rebuild = true;
            _fit = value is not null;
            RequestNextFrameRendering();
        }
    }

    /// <summary>Redraws after the simulator advanced.</summary>
    public void Refresh() => RequestNextFrameRendering();

    public void GoTo(SimView view)
    {
        _camera.GoTo(view);
        RequestNextFrameRendering();
    }

    // ---- input ----

    // A transparent fill makes the control hit-testable, so it receives the pointer events.
    public override void Render(Avalonia.Media.DrawingContext context)
    {
        context.FillRectangle(Avalonia.Media.Brushes.Transparent, new Rect(Bounds.Size));
        base.Render(context);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(this);
        _pressed = _last = p.Position;
        _panning = p.Properties.IsMiddleButtonPressed || (p.Properties.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        _rotating = p.Properties.IsLeftButtonPressed && !_panning;
        if (_rotating) _camera.BeginRotate();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var at = e.GetPosition(this);
        if (_rotating)
            _camera.Rotate(at.X - _pressed.X, at.Y - _pressed.Y, e.KeyModifiers.HasFlag(KeyModifiers.Control));
        else if (_panning)
            _camera.Pan(at.X - _last.X, at.Y - _last.Y, Bounds.Width, Bounds.Height);
        else return;
        _last = at;
        RequestNextFrameRendering();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        _rotating = _panning = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        var at = e.GetPosition(this);
        var ndcX = (float)(at.X / Math.Max(Bounds.Width, 1) * 2 - 1);
        var ndcY = (float)(1 - at.Y / Math.Max(Bounds.Height, 1) * 2);
        _camera.ZoomAt((float)Math.Pow(1.15, e.Delta.Y), ndcX, ndcY, (float)(Bounds.Width / Math.Max(Bounds.Height, 1)));
        RequestNextFrameRendering();
        e.Handled = true;
    }

    // ---- OpenGL ----

    protected override void OnOpenGlInit(GlInterface gl)
    {
        _bufferSubData = Marshal.GetDelegateForFunctionPointer<BufferSubDataFn>(gl.GetProcAddress("glBufferSubData"));
        _uniform4f = Marshal.GetDelegateForFunctionPointer<Uniform4fFn>(gl.GetProcAddress("glUniform4f"));
        var es = GlVersion.Type == GlProfileType.OpenGLES;
        var header = es ? "#version 300 es\nprecision highp float;\n" : "#version 150\n";
        const string vertex = @"
in vec3 aPos; in vec3 aNormal; in float aFlag;
uniform mat4 uMvp; uniform mat4 uRot;
out vec3 vN; out float vFlag;
void main() { gl_Position = uMvp * vec4(aPos, 1.0); vN = mat3(uRot) * aNormal; vFlag = aFlag; }";
        const string fragment = @"
in vec3 vN; in float vFlag;
uniform vec4 uColor;
out vec4 outColor;
void main() {
    vec3 n = normalize(vN);
    vec3 l = normalize(vec3(-0.35, 0.45, 0.82));
    float diffuse = max(dot(n, l), 0.0);
    float spec = pow(max(dot(reflect(-l, n), vec3(0.0, 0.0, 1.0)), 0.0), 24.0);
    vec3 baseColor = mix(uColor.rgb, vec3(0.9, 0.1, 0.1), vFlag);
    outColor = vec4(baseColor * (0.3 + 0.7 * diffuse) + vec3(0.45 * spec), 1.0);
}";
        _program = Link(gl, header + vertex, header + fragment);
        _mvpLoc = gl.GetUniformLocationString(_program, "uMvp");
        _rotLoc = gl.GetUniformLocationString(_program, "uRot");
        _colorLoc = gl.GetUniformLocationString(_program, "uColor");
        (_stockVao, _stockVbo) = NewMesh(gl);
        (_wallVao, _wallVbo) = NewMesh(gl);
        (_toolVao, _toolVbo) = NewMesh(gl);
        _stockEbo = gl.GenBuffer();
        _rebuild = true;
        _toolBuilt = null;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        gl.UseProgram(0);
        gl.DeleteProgram(_program);
        foreach (var b in new[] { _stockVbo, _stockEbo, _wallVbo, _toolVbo }) gl.DeleteBuffer(b);
        foreach (var v in new[] { _stockVao, _wallVao, _toolVao }) gl.DeleteVertexArray(v);
    }

    private static int Link(GlInterface gl, string vertexSource, string fragmentSource)
    {
        var vs = gl.CreateShader(GL_VERTEX_SHADER);
        var error = gl.CompileShaderAndGetError(vs, vertexSource);
        if (error is not null) throw new InvalidOperationException("Vertex shader: " + error);
        var fs = gl.CreateShader(GL_FRAGMENT_SHADER);
        error = gl.CompileShaderAndGetError(fs, fragmentSource);
        if (error is not null) throw new InvalidOperationException("Fragment shader: " + error);
        var program = gl.CreateProgram();
        gl.AttachShader(program, vs);
        gl.AttachShader(program, fs);
        gl.BindAttribLocationString(program, 0, "aPos");
        gl.BindAttribLocationString(program, 1, "aNormal");
        gl.BindAttribLocationString(program, 2, "aFlag");
        error = gl.LinkProgramAndGetError(program);
        if (error is not null) throw new InvalidOperationException("Program: " + error);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
        return program;
    }

    private static (int Vao, int Vbo) NewMesh(GlInterface gl)
    {
        var vao = gl.GenVertexArray();
        var vbo = gl.GenBuffer();
        gl.BindVertexArray(vao);
        gl.BindBuffer(GL_ARRAY_BUFFER, vbo);
        var stride = Floats * sizeof(float);
        gl.VertexAttribPointer(0, 3, GL_FLOAT, 0, stride, IntPtr.Zero);
        gl.VertexAttribPointer(1, 3, GL_FLOAT, 0, stride, 3 * sizeof(float));
        gl.VertexAttribPointer(2, 1, GL_FLOAT, 0, stride, 6 * sizeof(float));
        gl.EnableVertexAttribArray(0);
        gl.EnableVertexAttribArray(1);
        gl.EnableVertexAttribArray(2);
        return (vao, vbo);
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        int w = Math.Max(1, (int)(Bounds.Width * scale)), h = Math.Max(1, (int)(Bounds.Height * scale));
        var now = _clock.Elapsed.TotalSeconds;
        _camera.Step((float)(now - _lastFrame));
        _lastFrame = now;

        if (_fit && _sim is not null)
        {
            _fit = false;
            var m = _sim.Map;
            _camera.Fit(new Vector3((float)m.X0, (float)m.Y0, (float)m.Bottom),
                new Vector3((float)(m.X0 + m.Nx * m.Cell), (float)(m.Y0 + m.Ny * m.Cell), (float)m.Top), (float)w / h);
            _camera.DepthRange = (float)(Math.Max(m.Nx, m.Ny) * m.Cell * 10 + 100);
            _camera.GoTo(SimView.Iso);
        }
        gl.Viewport(0, 0, w, h);
        gl.ClearColor(0.16f, 0.17f, 0.19f, 1);
        gl.Clear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
        if (_sim is not null)
        {
            Sync(gl);
            gl.Enable(GL_DEPTH_TEST);
            gl.DepthFunc(GL_LESS);
            gl.UseProgram(_program);
            var aspect = (float)w / h;
            var viewProjection = _camera.View * _camera.Projection(aspect);
            var rot = Matrix4x4.CreateFromQuaternion(_camera.Orientation);
            Matrix(gl, _rotLoc, rot);
            Matrix(gl, _mvpLoc, viewProjection);
            _uniform4f(_colorLoc, 0.78f, 0.80f, 0.83f, 1);
            gl.BindVertexArray(_stockVao);
            gl.BindBuffer(GL_ELEMENT_ARRAY_BUFFER, _stockEbo);
            gl.DrawElements(GL_TRIANGLES, _stockIndices, GlUnsignedInt, IntPtr.Zero);
            gl.BindVertexArray(_wallVao);
            gl.DrawArrays(GL_TRIANGLES, 0, _wallVertices);
            if (_sim.CurrentTool is not null && _toolVertices > 0)
            {
                var at = _sim.ToolPosition;
                Matrix(gl, _mvpLoc, Matrix4x4.CreateTranslation((float)at.X, (float)at.Y, (float)at.Z) * viewProjection);
                _uniform4f(_colorLoc, 0.95f, 0.55f, 0.12f, 1);
                gl.BindVertexArray(_toolVao);
                gl.DrawArrays(GL_TRIANGLES, 0, _toolVertices);
            }
        }
        if (_camera.Animating) RequestNextFrameRendering();
    }

    private static void Matrix(GlInterface gl, int location, Matrix4x4 m) => gl.UniformMatrix4fv(location, 1, false, &m.M11);

    // ---- mesh upload ----

    private void Sync(GlInterface gl)
    {
        var map = _sim!.Map;
        if (_rebuild)
        {
            _rebuild = false;
            AllocateStock(gl, map);
        }
        if (_sim.TakeDirty() is { } d)
        {
            UploadRows(gl, map, Math.Max(d.X0 - 1, 0), Math.Max(d.Y0 - 1, 0), Math.Min(d.X1 + 1, map.Nx - 1), Math.Min(d.Y1 + 1, map.Ny - 1));
            if (d.X0 <= 1 || d.Y0 <= 1 || d.X1 >= map.Nx - 2 || d.Y1 >= map.Ny - 2) BuildWalls(gl, map);
        }
        if (_sim.CurrentTool != _toolBuilt)
        {
            _toolBuilt = _sim.CurrentTool;
            BuildTool(gl, _toolBuilt, (float)Math.Max(map.Top - map.Bottom, 10));
        }
    }

    private void AllocateStock(GlInterface gl, StockHeightmap map)
    {
        gl.BindVertexArray(_stockVao);
        gl.BindBuffer(GL_ARRAY_BUFFER, _stockVbo);
        gl.BufferData(GL_ARRAY_BUFFER, (IntPtr)((long)map.Nx * map.Ny * Floats * sizeof(float)), IntPtr.Zero, GlDynamicDraw);
        var indices = new uint[(map.Nx - 1) * (map.Ny - 1) * 6];
        var k = 0;
        for (var y = 0; y < map.Ny - 1; y++)
            for (var x = 0; x < map.Nx - 1; x++)
            {
                var i = (uint)(y * map.Nx + x);
                var up = i + (uint)map.Nx;
                indices[k++] = i; indices[k++] = i + 1; indices[k++] = up + 1;
                indices[k++] = i; indices[k++] = up + 1; indices[k++] = up;
            }
        _stockIndices = indices.Length;
        gl.BindBuffer(GL_ELEMENT_ARRAY_BUFFER, _stockEbo);
        fixed (uint* p = indices)
            gl.BufferData(GL_ELEMENT_ARRAY_BUFFER, (IntPtr)(indices.Length * sizeof(uint)), (IntPtr)p, GL_STATIC_DRAW);
        UploadRows(gl, map, 0, 0, map.Nx - 1, map.Ny - 1);
        BuildWalls(gl, map);
    }

    private void UploadRows(GlInterface gl, StockHeightmap map, int x0, int y0, int x1, int y1)
    {
        var count = x1 - x0 + 1;
        if (_row.Length < count * Floats) _row = new float[count * Floats];
        gl.BindBuffer(GL_ARRAY_BUFFER, _stockVbo);
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var o = (x - x0) * Floats;
                var z = map.Z[y * map.Nx + x];
                var dzdx = (map.Z[y * map.Nx + Math.Min(x + 1, map.Nx - 1)] - map.Z[y * map.Nx + Math.Max(x - 1, 0)])
                    / ((Math.Min(x + 1, map.Nx - 1) - Math.Max(x - 1, 0)) * map.Cell);
                var dzdy = (map.Z[Math.Min(y + 1, map.Ny - 1) * map.Nx + x] - map.Z[Math.Max(y - 1, 0) * map.Nx + x])
                    / ((Math.Min(y + 1, map.Ny - 1) - Math.Max(y - 1, 0)) * map.Cell);
                var n = Vector3.Normalize(new Vector3((float)-dzdx, (float)-dzdy, 1));
                _row[o] = (float)map.CellX(x); _row[o + 1] = (float)map.CellY(y); _row[o + 2] = z;
                _row[o + 3] = n.X; _row[o + 4] = n.Y; _row[o + 5] = n.Z;
                _row[o + 6] = map.Flag[y * map.Nx + x];
            }
            fixed (float* p = _row)
                _bufferSubData(GL_ARRAY_BUFFER, (IntPtr)(((long)y * map.Nx + x0) * Floats * sizeof(float)), (IntPtr)(count * Floats * sizeof(float)), (IntPtr)p);
        }
    }

    /// <summary>Four side walls from the border cells down to the stock bottom, and the bottom face.</summary>
    private void BuildWalls(GlInterface gl, StockHeightmap map)
    {
        var v = new List<float>();
        void Vertex(float x, float y, float z, float nx, float ny, float nz) => v.AddRange(new[] { x, y, z, nx, ny, nz, 0 });
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            foreach (var p in new[] { a, b, c, a, c, d }) Vertex(p.X, p.Y, p.Z, n.X, n.Y, n.Z);
        }
        var bottom = (float)map.Bottom;
        void Edge(int ax, int ay, int bx, int by, Vector3 n)
        {
            var a = new Vector3((float)map.CellX(ax), (float)map.CellY(ay), map.Z[ay * map.Nx + ax]);
            var b = new Vector3((float)map.CellX(bx), (float)map.CellY(by), map.Z[by * map.Nx + bx]);
            Quad(new Vector3(a.X, a.Y, bottom), new Vector3(b.X, b.Y, bottom), b, a, n);
        }
        for (var x = 0; x < map.Nx - 1; x++)
        {
            Edge(x + 1, 0, x, 0, -Vector3.UnitY);
            Edge(x, map.Ny - 1, x + 1, map.Ny - 1, Vector3.UnitY);
        }
        for (var y = 0; y < map.Ny - 1; y++)
        {
            Edge(0, y, 0, y + 1, -Vector3.UnitX);
            Edge(map.Nx - 1, y + 1, map.Nx - 1, y, Vector3.UnitX);
        }
        var (lx, ly, hx, hy) = ((float)map.CellX(0), (float)map.CellY(0), (float)map.CellX(map.Nx - 1), (float)map.CellY(map.Ny - 1));
        Quad(new Vector3(lx, ly, bottom), new Vector3(lx, hy, bottom), new Vector3(hx, hy, bottom), new Vector3(hx, ly, bottom), -Vector3.UnitZ);
        _wallVertices = v.Count / Floats;
        Upload(gl, _wallVao, _wallVbo, v.ToArray());
    }

    /// <summary>The tool as a body of revolution: cutting profile of `tool` with the tip at the origin, then the shaft.</summary>
    private void BuildTool(GlInterface gl, SimTool? tool, float length)
    {
        if (tool is null)
        {
            _toolVertices = 0;
            return;
        }
        var radius = (float)(tool.Diameter / 2);
        var profile = new List<(float R, float Z)>();
        for (var i = 0; i <= 8; i++)
        {
            var r = radius * i / 8;
            profile.Add((r, (float)tool.Rise(r)));
        }
        profile.Add((radius, Math.Max(length, profile[^1].Z + 1)));
        var v = new List<float>();
        for (var i = 0; i < profile.Count - 1; i++)
        {
            var (r0, z0) = profile[i];
            var (r1, z1) = profile[i + 1];
            var (nr, nz) = (z1 - z0, -(r1 - r0));
            var len = MathF.Sqrt(nr * nr + nz * nz);
            if (len < 1e-9f) continue;
            (nr, nz) = (nr / len, nz / len);
            for (var s = 0; s < ToolSegments; s++)
            {
                float a0 = s * MathF.Tau / ToolSegments, a1 = (s + 1) * MathF.Tau / ToolSegments;
                var mid = (a0 + a1) / 2;
                var n = new Vector3(nr * MathF.Cos(mid), nr * MathF.Sin(mid), nz);
                foreach (var (r, z, a) in new[] { (r0, z0, a0), (r1, z1, a0), (r1, z1, a1), (r0, z0, a0), (r1, z1, a1), (r0, z0, a1) })
                    v.AddRange(new[] { r * MathF.Cos(a), r * MathF.Sin(a), z, n.X, n.Y, n.Z, 0 });
            }
        }
        _toolVertices = v.Count / Floats;
        Upload(gl, _toolVao, _toolVbo, v.ToArray());
    }

    private static void Upload(GlInterface gl, int vao, int vbo, float[] data)
    {
        gl.BindVertexArray(vao);
        gl.BindBuffer(GL_ARRAY_BUFFER, vbo);
        fixed (float* p = data)
            gl.BufferData(GL_ARRAY_BUFFER, (IntPtr)(data.Length * sizeof(float)), (IntPtr)p, GlDynamicDraw);
    }
}
