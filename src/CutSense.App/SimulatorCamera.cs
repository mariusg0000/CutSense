// WHAT: Orthographic orbit camera of the simulator view (cam-simulator.md): free trackball rotation, pan,
// zoom to the cursor, standard axis views with a short animated transition, and 15 degree axis-locked
// rotation.
// HOW: World is Z up. Orientation is a world-to-view quaternion (row-vector convention of System.Numerics:
// Quaternion.Concatenate(a, b) applies a first); view X is right, Y up, Z toward the viewer. A drag is
// applied as a delta in view space to the orientation held at BeginRotate, so there is no drift.
// Scale is half the visible height in world units.
using System.Numerics;

namespace CutSense.App;

public enum SimView { Top, Front, Right, Left, Back, Bottom, Iso }

public sealed class SimulatorCamera
{
    private const double SnapStep = 15 * Math.PI / 180;
    private const double LockPixels = 6;
    private const float TransitionSeconds = 0.3f;
    private Quaternion _start = Quaternion.Identity;
    private Quaternion _from, _to;
    private float _transition = 1;
    private int _lockedAxis;

    public Quaternion Orientation { get; private set; } = Quaternion.Identity;
    public Vector3 Target { get; set; }
    public float Scale { get; set; } = 1;
    public bool Animating => _transition < 1;

    /// <summary>Centres the camera on a box and fits it to a view of `aspect` (width / height).</summary>
    public void Fit(Vector3 min, Vector3 max, float aspect)
    {
        Target = (min + max) / 2;
        var radius = Vector3.Distance(min, max) / 2;
        Scale = Math.Max(radius * 0.8f / Math.Min(aspect, 1), 1e-3f);
    }

    /// <summary>Half the depth range kept in front of and behind the target.</summary>
    public float DepthRange { get; set; } = 1000;

    public Matrix4x4 View => Matrix4x4.CreateTranslation(-Target) * Matrix4x4.CreateFromQuaternion(Orientation);

    public Matrix4x4 Projection(float aspect) =>
        Matrix4x4.CreateOrthographic(2 * Scale * aspect, 2 * Scale, -DepthRange, DepthRange);

    public Vector3 ViewToWorld(Vector3 v) => Vector3.Transform(v, Quaternion.Inverse(Orientation));

    /// <summary>Remembers the orientation a rotating drag starts from.</summary>
    public void BeginRotate()
    {
        _transition = 1;
        _start = Orientation;
        _lockedAxis = 0;
    }

    /// <summary>
    /// Rotates by the total mouse movement `dx`, `dy` (pixels, y down) since BeginRotate. Free: both axes, `radiansPerPixel`
    /// each. Snap: only the axis of the dominant first movement (1 = view up, 2 = view right), in 15 degree steps.
    /// </summary>
    public void Rotate(double dx, double dy, bool snap, double radiansPerPixel = 0.008)
    {
        double ax = dx * radiansPerPixel, ay = dy * radiansPerPixel;
        if (snap)
        {
            if (_lockedAxis == 0 && Math.Max(Math.Abs(dx), Math.Abs(dy)) >= LockPixels)
                _lockedAxis = Math.Abs(dx) >= Math.Abs(dy) ? 1 : 2;
            ax = _lockedAxis == 1 ? Math.Round(ax / SnapStep) * SnapStep : 0;
            ay = _lockedAxis == 2 ? Math.Round(ay / SnapStep) * SnapStep : 0;
        }
        var delta = Quaternion.Concatenate(
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)ax),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)ay));
        Orientation = Quaternion.Normalize(Quaternion.Concatenate(_start, delta));
    }

    /// <summary>Moves the scene with the mouse by `dx`, `dy` pixels in a viewport of `width` x `height` pixels.</summary>
    public void Pan(double dx, double dy, double width, double height)
    {
        var aspect = (float)(width / height);
        var v = new Vector3((float)(-dx * 2 * Scale * aspect / width), (float)(dy * 2 * Scale / height), 0);
        Target += ViewToWorld(v);
    }

    /// <summary>Scales the view by 1 / `factor` keeping the point under the cursor (normalised -1..1, y up) fixed.</summary>
    public void ZoomAt(float factor, float ndcX, float ndcY, float aspect)
    {
        var under = new Vector3(ndcX * Scale * aspect, ndcY * Scale, 0);
        var before = ViewToWorld(under);
        Scale = Math.Clamp(Scale / factor, 1e-3f, 1e5f);
        under = new Vector3(ndcX * Scale * aspect, ndcY * Scale, 0);
        Target += before - ViewToWorld(under);
    }

    public void GoTo(SimView view)
    {
        _from = Orientation;
        _to = ViewOrientation(view);
        _transition = 0;
    }

    /// <summary>Advances the view transition by `seconds`.</summary>
    public void Step(float seconds)
    {
        if (!Animating) return;
        _transition = Math.Min(1, _transition + seconds / TransitionSeconds);
        var t = _transition * _transition * (3 - 2 * _transition);
        Orientation = Quaternion.Normalize(Quaternion.Slerp(_from, _to, t));
    }

    public static Quaternion ViewOrientation(SimView view)
    {
        var (right, up, back) = view switch
        {
            SimView.Top => (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            SimView.Front => (Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY),
            SimView.Back => (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            SimView.Right => (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX),
            SimView.Left => (-Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX),
            SimView.Bottom => (Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ),
            _ => IsoBasis(),
        };
        var m = new Matrix4x4(
            right.X, up.X, back.X, 0,
            right.Y, up.Y, back.Y, 0,
            right.Z, up.Z, back.Z, 0,
            0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
    }

    private static (Vector3, Vector3, Vector3) IsoBasis()
    {
        var back = Vector3.Normalize(new Vector3(1, -1, 1));
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, back));
        return (right, Vector3.Cross(back, right), back);
    }
}
