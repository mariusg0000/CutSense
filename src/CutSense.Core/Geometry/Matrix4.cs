// WHAT: Immutable 4x4 affine transform (the entity Transform property of the specs).
// HOW: Column-vector convention, p' = M * p, stored row-major. `a * b` applies b first, then a.
// Rotations follow the right-hand rule about the axis, angles in degrees (product-overview conventions).
namespace CutSense.Core.Geometry;

public sealed class Matrix4 : IEquatable<Matrix4>
{
    private readonly double[] _m; // row-major, 16 values

    public Matrix4(IReadOnlyList<double> rowMajor)
    {
        if (rowMajor.Count != 16) throw new ArgumentException("A 4x4 matrix needs 16 values.");
        _m = rowMajor.ToArray();
    }

    public static readonly Matrix4 Identity = new(new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 });

    public double this[int row, int col] => _m[row * 4 + col];

    public bool IsIdentity => Equals(Identity);

    public double[] ToArray() => (double[])_m.Clone();

    public static Matrix4 Translation(double x, double y, double z) =>
        new(new double[] { 1, 0, 0, x, 0, 1, 0, y, 0, 0, 1, z, 0, 0, 0, 1 });

    public static Matrix4 Scale(double x, double y, double z) =>
        new(new double[] { x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1 });

    public static Matrix4 RotationX(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(new double[] { 1, 0, 0, 0, 0, c, -s, 0, 0, s, c, 0, 0, 0, 0, 1 });
    }

    public static Matrix4 RotationY(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(new double[] { c, 0, s, 0, 0, 1, 0, 0, -s, 0, c, 0, 0, 0, 0, 1 });
    }

    public static Matrix4 RotationZ(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(new double[] { c, -s, 0, 0, s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 });
    }

    public static Matrix4 operator *(Matrix4 a, Matrix4 b)
    {
        var r = new double[16];
        for (var i = 0; i < 4; i++)
            for (var j = 0; j < 4; j++)
            {
                double sum = 0;
                for (var k = 0; k < 4; k++) sum += a[i, k] * b[k, j];
                r[i * 4 + j] = sum;
            }
        return new Matrix4(r);
    }

    public Point3 Transform(Point3 p) => new(
        _m[0] * p.X + _m[1] * p.Y + _m[2] * p.Z + _m[3],
        _m[4] * p.X + _m[5] * p.Y + _m[6] * p.Z + _m[7],
        _m[8] * p.X + _m[9] * p.Y + _m[10] * p.Z + _m[11]);

    public bool Equals(Matrix4? other) => other is not null && _m.AsSpan().SequenceEqual(other._m);
    public override bool Equals(object? obj) => Equals(obj as Matrix4);
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var v in _m) h.Add(v);
        return h.ToHashCode();
    }

    private static (double sin, double cos) SinCos(double degrees)
    {
        var r = degrees * Math.PI / 180.0;
        return (Math.Sin(r), Math.Cos(r));
    }
}
