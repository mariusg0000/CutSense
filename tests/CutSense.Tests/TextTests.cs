// WHAT: Tests of text outlines (T15b), derived from the acceptance criteria of cad-entities.md (Text).
// HOW: Outlines of a system font are measured through their extents; assertions are relative (centring,
// spacing, scale) so they hold for whichever fallback font the machine provides.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class TextTests
{
    private static TextEntity Text(string s, HorizontalAlign h = HorizontalAlign.Left, double charSpace = 1) =>
        new() { Text = s, Height = 10, Location = new Point3(100, 50, 0), HorizontalAlignment = h, CharSpace = charSpace };

    private static Box3 Box(TextEntity t) => t.Extents(0.01);

    [Fact]
    public void TextBecomesClosedOutlines()
    {
        var shapes = EntityConvert.ToPolylines(Text("Hi"));
        Assert.True(shapes.Count >= 2);
        Assert.All(shapes, s => Assert.True(s.Closed));
        Assert.True(Box(Text("Hi")).Height > 3);
    }

    [Fact]
    public void LetterWithCounterHasInnerContour()
    {
        var shapes = EntityConvert.ToPolylines(Text("O"));
        Assert.Equal(2, shapes.Count);
        Assert.Single(Shapes2D.Nest(shapes, 0.01), n => n.Holes.Count == 1);
    }

    [Fact]
    public void CentreAlignmentCentresTextAboutLocation()
    {
        var left = Box(Text("Hello"));
        var centre = Box(Text("Hello", HorizontalAlign.Center));
        var right = Box(Text("Hello", HorizontalAlign.Right));
        Assert.Equal(left.Width, centre.Width, 6);
        Assert.InRange((centre.Min.X + centre.Max.X) / 2, 98, 102); // ink centre within the side bearings of the location
        Assert.True(right.Max.X <= 100.5);
        Assert.True(left.Min.X >= 99.5);
    }

    [Fact]
    public void CharSpaceWidensGapsButNotGlyphs()
    {
        var one = EntityConvert.ToPolylines(Text("II", charSpace: 1));
        var two = EntityConvert.ToPolylines(Text("II", charSpace: 2));
        Assert.Equal(one[0].Extents().Width, two[0].Extents().Width, 6); // glyph unchanged
        Assert.True(Box(Text("II", charSpace: 2)).Width > Box(Text("II", charSpace: 1)).Width + 1);
    }

    [Fact]
    public void BaselineIsAtLocationForBottomAlignment()
    {
        var box = Box(Text("H"));
        Assert.InRange(box.Min.Y, 49.9, 50.1);
        var top = Text("H");
        top.VerticalAlignment = VerticalAlign.Top;
        Assert.True(Box(top).Max.Y <= 50.1);
    }

    [Fact]
    public void LineSpaceScalesDistanceBetweenLines()
    {
        var single = Box(Text("H"));
        var two = Text("H\nH");
        var gap1 = Box(two).Height - single.Height;
        two.LineSpace = 2;
        var gap2 = Box(two).Height - single.Height;
        Assert.Equal(gap1 * 2, gap2, 3);
    }

    [Fact]
    public void ExplodeGivesClosedPolylinesAndTransformIsKept()
    {
        var t = Text("A");
        t.Transform = Matrix4.Translation(5, 0, 0);
        var parts = EntityConvert.Explode(t);
        Assert.NotEmpty(parts);
        Assert.All(parts, p => Assert.True(p is PolylineEntity { Shape.Closed: true }));
        Assert.Equal(t.Extents().Min.X, parts.Min(p => p.Extents().Min.X), 6);
    }
}
