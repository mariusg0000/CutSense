// WHAT: Tests of the print output (ui-viewport.md, Printing): page size, colours, hidden layers, border.
// HOW: The PDF is plain text, so the content stream is checked as a string.
using System.Text;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class PrintPdfTests
{
    private static Drawing Sample(Rgb color)
    {
        var d = new Drawing("t");
        d.Layers[0].Color = color;
        d.AddEntity(new LineEntity { Points = { new Point3(0, 0, 0), new Point3(100, 50, 0) } }, d.Layers[0]);
        return d;
    }

    private static string Text(byte[]? pdf) => Encoding.Latin1.GetString(pdf!);

    [Fact]
    public void Empty_drawing_prints_nothing() => Assert.Null(PrintPdf.Build(new Drawing("t"), new Options()));

    [Fact]
    public void Landscape_a4_page_and_layer_colour()
    {
        var text = Text(PrintPdf.Build(Sample(new Rgb(255, 0, 0)), new Options()));
        Assert.StartsWith("%PDF-1.4", text);
        Assert.Contains("/MediaBox [0 0 841.89 595.276]", text.Replace("841.890", "841.89"));
        Assert.Contains("1 0 0 RG", text);
    }

    [Fact]
    public void White_layer_prints_black_and_monochrome_uses_grey()
    {
        Assert.Contains("0 0 0 RG", Text(PrintPdf.Build(Sample(new Rgb(255, 255, 255)), new Options())));
        var grey = Text(PrintPdf.Build(Sample(new Rgb(255, 0, 0)), new Options { PrintColor = PrintColor.Monochrome }));
        Assert.Contains("0.299 0.299 0.299 RG", grey);
    }

    [Fact]
    public void Hidden_layer_is_not_printed()
    {
        var d = Sample(new Rgb(255, 0, 0));
        d.Layers[0].Visible = false;
        Assert.Null(PrintPdf.Build(d, new Options()));
    }

    [Fact]
    public void Border_adds_a_rectangle_only_when_size_is_set()
    {
        Assert.DoesNotContain(" re S", Text(PrintPdf.Build(Sample(new Rgb(0, 255, 0)), new Options())));
        Assert.Contains(" re S", Text(PrintPdf.Build(Sample(new Rgb(0, 255, 0)), new Options { PrintBorderSize = 0.5 })));
    }

    [Fact]
    public void Small_drawing_keeps_true_size()
    {
        // 100 mm wide line: x ends at (10 + 100 + centring) mm; start point is centred, never enlarged.
        var text = Text(PrintPdf.Build(Sample(new Rgb(0, 255, 0)), new Options()));
        var m = System.Text.RegularExpressions.Regex.Match(text, @"([\d.]+) ([\d.]+) m\n([\d.]+) ([\d.]+) l");
        Assert.Equal(100 * 72 / 25.4, double.Parse(m.Groups[3].Value) - double.Parse(m.Groups[1].Value), 1);
    }
}
