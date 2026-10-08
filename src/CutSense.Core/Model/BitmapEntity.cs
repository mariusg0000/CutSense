// WHAT: Bitmap entity (cad-surface-bitmap.md): a linked image whose edges are traced into closed polylines
// that machining operations can use as geometry. The image is not stored in the drawing, only its path.
// HOW: `Source` is stored relative to the drawing file when possible; the Workspace sets BaseDirectory so
// FullPath resolves it. Vectors() traces the image once per (file, file time, Threshold, Invert, Smoothing,
// Smooth Pixels) and scales the cached pixel outlines to Position/Width/Height on every call, so resizing
// is cheap. A missing or unreadable image gives no vectors. Tracing runs on the calling thread.
using CutSense.Core.Geometry;
using CutSense.Core.Session;
using SkiaSharp;

namespace CutSense.Core.Model;

public sealed class BitmapEntity : Entity
{
    private (string Key, int Nx, int Ny, List<List<(double X, double Y)>> Loops)? _traced;

    public string Source { get; set; } = "";
    public Point3 Position { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double Threshold { get; set; } = 0.5;
    public bool Invert { get; set; }
    public bool Smoothing { get; set; } = true;
    public double SmoothPixels { get; set; } = 2;
    public bool DisplayBitmap { get; set; } = true;
    public bool DisplayVectors { get; set; } = true;

    /// <summary>Folder of the drawing file (not saved); null while the drawing has no file.</summary>
    public string? BaseDirectory { get; set; }

    public override string TypeName => "Bitmap";

    public string FullPath => BaseDirectory is null ? Source : Path.GetFullPath(Source, BaseDirectory);

    /// <summary>A bitmap of the image at `path`, one drawing unit per pixel, lower-left corner at the origin.</summary>
    public static BitmapEntity Create(string path)
    {
        using var codec = SKCodec.Create(path) ?? throw new InvalidOperationException($"Cannot read the image {Path.GetFileName(path)}.");
        return new BitmapEntity { Source = path, Width = codec.Info.Width, Height = codec.Info.Height };
    }

    /// <summary>Stores `Source` relative to `directory` (or as is when there is none) and remembers the directory.</summary>
    public void Rebase(string? directory)
    {
        var full = FullPath;
        BaseDirectory = directory;
        Source = directory is null || !Path.IsPathRooted(full) ? full : Path.GetRelativePath(directory, full);
    }

    /// <summary>A copy of the properties (ID 0, Tag and Transform not copied).</summary>
    public BitmapEntity Duplicate() => new()
    {
        Source = Source, Position = Position, Width = Width, Height = Height, Threshold = Threshold, Invert = Invert,
        Smoothing = Smoothing, SmoothPixels = SmoothPixels, DisplayBitmap = DisplayBitmap, DisplayVectors = DisplayVectors,
        BaseDirectory = BaseDirectory,
    };

    protected override IEnumerable<Point3> OutlinePoints(double tolerance)
    {
        yield return Position;
        yield return new Point3(Position.X + Width, Position.Y, Position.Z);
        yield return new Point3(Position.X + Width, Position.Y + Height, Position.Z);
        yield return new Point3(Position.X, Position.Y + Height, Position.Z);
    }

    /// <summary>The traced outlines in drawing coordinates before the Transform.</summary>
    public List<Polyline> Vectors()
    {
        var path = FullPath;
        if (!File.Exists(path)) return new List<Polyline>();
        var key = $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{Threshold}|{Invert}|{Smoothing}|{SmoothPixels}";
        if (_traced is not { } t || t.Key != key)
        {
            try
            {
                var (nx, ny, grid) = SurfaceEdit.ReadBrightness(path);
                _traced = (key, nx, ny, BitmapTrace.Outlines(grid, nx, ny, Threshold, Invert, Smoothing, SmoothPixels));
            }
            catch (InvalidOperationException)
            {
                return new List<Polyline>();
            }
            t = _traced.Value;
        }
        var sx = Width / t.Nx;
        var sy = Height / t.Ny;
        return t.Loops.Select(loop =>
        {
            var pl = new Polyline { Closed = true };
            pl.Points.AddRange(loop.Select(p => new PolyPoint(Position.X + p.X * sx, Position.Y + p.Y * sy, Position.Z)));
            return pl;
        }).ToList();
    }
}
