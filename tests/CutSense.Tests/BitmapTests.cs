using System.IO;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using SkiaSharp;
using Xunit;

namespace CutSense.Tests;

public class BitmapTests
{
    private static string Circle(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "circle.png");
        using var bmp = new SKBitmap(64, 64);
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false };
            canvas.DrawCircle(32, 32, 20, paint);
        }
        using var data = SKImage.FromBitmap(bmp).Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static string Folder() => Path.Combine(Path.GetTempPath(), $"cutsense-{Guid.NewGuid():N}");

    [Fact]
    public void DarkCircleOnWhite_GivesOneClosedOutline()
    {
        var b = BitmapEntity.Create(Circle(Folder()));
        b.Smoothing = false;
        var loops = b.Vectors();
        var box = Assert.Single(loops).Points.Select(p => p.X).ToList();
        Assert.True(loops[0].Closed);
        Assert.InRange(box.Min(), 11, 13);
        Assert.InRange(box.Max(), 51, 53);
    }

    [Fact]
    public void Invert_AddsTheOutlineOfTheImage()
    {
        var b = BitmapEntity.Create(Circle(Folder()));
        b.Invert = true;
        Assert.Equal(2, b.Vectors().Count);
    }

    [Fact]
    public void Smoothing_GivesFewerPointsThanTheRawEdge()
    {
        var b = BitmapEntity.Create(Circle(Folder()));
        b.Smoothing = false;
        var raw = b.Vectors()[0].Points.Count;
        b.Smoothing = true;
        var smooth = b.Vectors()[0].Points.Count;
        Assert.InRange(smooth, 8, raw - 1);
    }

    [Fact]
    public void SizeAndPosition_ScaleTheOutline()
    {
        var b = BitmapEntity.Create(Circle(Folder()));
        b.Smoothing = false;
        b.Width = 128;
        b.Height = 128;
        b.Position = new CutSense.Core.Geometry.Point3(10, 20, 0);
        var xs = b.Vectors()[0].Points.Select(p => p.X).ToList();
        Assert.InRange(xs.Min(), 33, 35);
        Assert.InRange(xs.Max(), 113, 115);
    }

    [Fact]
    public void ConvertToPolylines_ReplacesTheBitmapByItsOutlines()
    {
        var ws = new Workspace();
        ws.New();
        ws.InsertBitmap(Circle(Folder()));
        EditCommands.ToPolylines(ws, ws.Selection.ToList());
        Assert.DoesNotContain(ws.Drawing.AllEntities, e => e is BitmapEntity);
        Assert.Single(ws.Drawing.AllEntities.OfType<PolylineEntity>());
    }

    [Fact]
    public void Save_StoresTheImagePathRelativeAndOpenResolvesIt()
    {
        var folder = Folder();
        var image = Circle(folder);
        var ws = new Workspace();
        ws.New();
        ws.InsertBitmap(image);
        var file = Path.Combine(folder, "part.cts");
        ws.Save(file);
        Assert.Equal("circle.png", ws.Drawing.AllEntities.OfType<BitmapEntity>().Single().Source);

        var moved = Folder();
        Directory.CreateDirectory(moved);
        File.Copy(file, Path.Combine(moved, "part.cts"));
        File.Copy(image, Path.Combine(moved, "circle.png"));
        var ws2 = new Workspace();
        ws2.Open(Path.Combine(moved, "part.cts"));
        var loaded = ws2.Drawing.AllEntities.OfType<BitmapEntity>().Single();
        Assert.Equal(Path.Combine(moved, "circle.png"), loaded.FullPath);
        Assert.Single(loaded.Vectors());
    }

    [Fact]
    public void WidthRow_KeepsTheAspectRatio()
    {
        var ws = new Workspace();
        ws.New();
        var b = ws.InsertBitmap(Circle(Folder()));
        b.Height = 32;
        var width = PropertyRows.For(ws, b).Single(r => r.Name == "Width");
        width.Set!("128");
        Assert.Equal(64, b.Height);
    }

    [Fact]
    public void MissingImage_GivesNoVectors()
    {
        var b = new BitmapEntity { Source = "/nonexistent/x.png", Width = 10, Height = 10 };
        Assert.Empty(b.Vectors());
        Assert.False(b.Extents().IsEmpty);
    }
}
