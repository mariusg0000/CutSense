// WHAT: The AutoCAD Color Index (ACI, 1 to 255) as RGB values, for DXF layer colours.
// HOW: Indices 1 to 9 and 250 to 255 are fixed; 10 to 249 are generated: 24 hues in steps of 15 degrees,
// ten indices per hue (full and half tint at five brightness levels), matching the standard table.
using CutSense.Core.Model;

namespace CutSense.Core.Io;

public static class AciColors
{
    private static readonly Rgb[] Table = Build();

    public static Rgb ToRgb(int index) => index is >= 1 and <= 255 ? Table[index] : new Rgb(255, 255, 255);

    /// <summary>The index whose colour is nearest to `color`; an exact match wins.</summary>
    public static int Nearest(Rgb color)
    {
        var best = 7;
        var bestDistance = int.MaxValue;
        for (var i = 1; i <= 255; i++)
        {
            var c = Table[i];
            var distance = Square(c.R - color.R) + Square(c.G - color.G) + Square(c.B - color.B);
            if (distance < bestDistance) (best, bestDistance) = (i, distance);
        }
        return best;
    }

    private static int Square(int v) => v * v;

    private static Rgb[] Build()
    {
        var t = new Rgb[256];
        t[1] = new(255, 0, 0); t[2] = new(255, 255, 0); t[3] = new(0, 255, 0); t[4] = new(0, 255, 255);
        t[5] = new(0, 0, 255); t[6] = new(255, 0, 255); t[7] = new(255, 255, 255);
        t[8] = new(65, 65, 65); t[9] = new(128, 128, 128);
        double[] brightness = { 1, 1, 0.8, 0.8, 0.6, 0.6, 0.5, 0.5, 0.3, 0.3 };
        for (var i = 10; i <= 249; i++)
        {
            var (group, position) = ((i - 10) / 10, (i - 10) % 10);
            var hue = Hue(group * 15.0);
            var v = brightness[position] * 255;
            var tint = position % 2 == 1;
            byte Channel(double c) => (byte)(tint ? (c * v + v) / 2 : c * v);
            t[i] = new Rgb(Channel(hue.R), Channel(hue.G), Channel(hue.B));
        }
        byte[] grey = { 51, 91, 132, 173, 214, 255 };
        for (var i = 250; i <= 255; i++) t[i] = new Rgb(grey[i - 250], grey[i - 250], grey[i - 250]);
        return t;
    }

    /// <summary>Fully saturated colour of a hue in degrees, channels 0 to 1.</summary>
    private static (double R, double G, double B) Hue(double degrees)
    {
        var sector = degrees / 60.0;
        var x = 1 - Math.Abs(sector % 2 - 1);
        return (int)sector switch
        {
            0 => (1, x, 0),
            1 => (x, 1, 0),
            2 => (0, 1, x),
            3 => (0, x, 1),
            4 => (x, 0, 1),
            _ => (1, 0, x),
        };
    }
}
