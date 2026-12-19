// WHAT: The camera of the drawing view (ui-viewport.md): orientation, zoom, pan, orthographic or
// perspective projection, the standard planes and the mapping of screen points back to the drawing.
// HOW: A world point p maps to view space v = Rotation * (p - Target); the screen point is the
// viewport centre plus v.X, -v.Y times Scale (pixels per drawing unit), so the identity rotation is the
// top view of the XY plane. Perspective divides by (1 - v.Z / Distance); Unproject finds where the
// screen ray meets a horizontal plane (default Z = 0) and keeps the point under the cursor fixed when
// zooming. Rotation is always a pure rotation, so its inverse is its transpose.
namespace CutSense.Core.Geometry;

public enum ViewPlane { XY, XZ, YZ }

public sealed class ViewCamera
{
    public Matrix4 Rotation { get; set; } = Matrix4.Identity;
    public double Scale { get; set; } = 1;
    public Point3 Target { get; set; } = Point3.Origin;
    public double Width { get; set; } = 800;
    public double Height { get; set; } = 600;
    public bool Perspective { get; set; }

    /// <summary>Focal length scale: smaller means stronger perspective.</summary>
    public double FocalLength { get; set; } = 2;

    private double Distance => FocalLength * Math.Max(Width, Height) / Scale;

    public (double X, double Y, double Depth) Project(Point3 p)
    {
        var v = Rotation.Transform(new Point3(p.X - Target.X, p.Y - Target.Y, p.Z - Target.Z));
        var k = Perspective ? Distance / Math.Max(Distance - v.Z, 1e-9) : 1;
        return (Width / 2 + v.X * Scale * k, Height / 2 - v.Y * Scale * k, v.Z);
    }

    /// <summary>The point of the plane Z = `planeZ` shown at the screen point; null when the plane is seen edge-on.</summary>
    public Point3? Unproject(double sx, double sy, double planeZ = 0)
    {
        var r = Rotation;
        if (Math.Abs(r[2, 2]) < 1e-9) return null;
        double t = 0;
        double vx = 0, vy = 0;
        for (var i = 0; i < (Perspective ? 6 : 1); i++)
        {
            var k = Perspective ? Distance / Math.Max(Distance - t, 1e-9) : 1;
            vx = (sx - Width / 2) / (Scale * k);
            vy = -(sy - Height / 2) / (Scale * k);
            t = (planeZ - Target.Z - r[0, 2] * vx - r[1, 2] * vy) / r[2, 2];
        }
        return new Point3(
            r[0, 0] * vx + r[1, 0] * vy + r[2, 0] * t + Target.X,
            r[0, 1] * vx + r[1, 1] * vy + r[2, 1] * t + Target.Y,
            planeZ);
    }

    /// <summary>Zooms by `factor` keeping the drawing point under the screen position fixed.</summary>
    public void ZoomAt(double sx, double sy, double factor)
    {
        var before = Unproject(sx, sy);
        Scale = Math.Clamp(Scale * factor, 1e-6, 1e9);
        if (before is not { } b || Unproject(sx, sy) is not { } after) return;
        Target = new Point3(Target.X + b.X - after.X, Target.Y + b.Y - after.Y, Target.Z);
    }

    /// <summary>Moves the view by a screen offset in pixels (the drawing follows the mouse).</summary>
    public void Pan(double dx, double dy)
    {
        var r = Rotation;
        var (vx, vy) = (-dx / Scale, dy / Scale);
        Target = new Point3(
            Target.X + r[0, 0] * vx + r[1, 0] * vy,
            Target.Y + r[0, 1] * vx + r[1, 1] * vy,
            Target.Z + r[0, 2] * vx + r[1, 2] * vy);
    }

    /// <summary>Orbits by `yaw` degrees about the screen's vertical axis and `pitch` about its horizontal one.</summary>
    public void Rotate(double yaw, double pitch) => Rotation = Matrix4.RotationX(pitch) * Matrix4.RotationY(yaw) * Rotation;

    public void SetPlane(ViewPlane plane) => Rotation = plane switch
    {
        ViewPlane.XZ => Matrix4.RotationX(-90),
        ViewPlane.YZ => Matrix4.RotationX(-90) * Matrix4.RotationZ(-90),
        _ => Matrix4.Identity,
    };

    /// <summary>True while the view looks straight down onto the XY plane (the only plane that accepts drawing input).</summary>
    public bool IsTopView => Math.Abs(Rotation[2, 2] - 1) < 1e-9;

    /// <summary>Frames the box without changing the orientation; `margin` is the fraction of free space around it.</summary>
    public void Fit(Box3 box, double margin = 0.05)
    {
        if (box.IsEmpty) return;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var x in new[] { box.Min.X, box.Max.X })
            foreach (var y in new[] { box.Min.Y, box.Max.Y })
                foreach (var z in new[] { box.Min.Z, box.Max.Z })
                {
                    var v = Rotation.Transform(new Point3(x, y, z));
                    (minX, maxX) = (Math.Min(minX, v.X), Math.Max(maxX, v.X));
                    (minY, maxY) = (Math.Min(minY, v.Y), Math.Max(maxY, v.Y));
                }
        var w = Math.Max(maxX - minX, 1e-6);
        var h = Math.Max(maxY - minY, 1e-6);
        Scale = Math.Min(Width / w, Height / h) * (1 - 2 * margin);
        var c = box.Center;
        Target = c;
    }

    /// <summary>Shows one drawing unit as its real size on a screen with `pixelsPerInch`.</summary>
    public void ActualSize(bool inch, double pixelsPerInch = 96) => Scale = inch ? pixelsPerInch : pixelsPerInch / 25.4;

    /// <summary>The XY area shown in Width x Height pixels for a top orthographic view (Scale pixels per unit); null otherwise.</summary>
    public (double MinX, double MinY, double MaxX, double MaxY)? VisibleRect()
    {
        if (!IsTopView || Perspective) return null;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (sx, sy) in new[] { (0.0, 0.0), (Width, 0.0), (0.0, Height), (Width, Height) })
        {
            var p = Unproject(sx, sy)!.Value;
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
        }
        return (minX, minY, maxX, maxY);
    }

    /// <summary>Sets the pixel size keeping Target and Rotation; Scale shrinks by the smaller size ratio, so everything visible before stays visible.</summary>
    public void Resize(double width, double height)
    {
        if (Width > 0 && Height > 0) Scale *= Math.Min(width / Width, height / Height);
        Width = width;
        Height = height;
    }
}
