// WHAT: Tests of text outlines (T15b), derived from the acceptance criteria of cad-entities.md (Text).
// HOW: Outlines of a system font are measured through their extents; assertions are relative (centring,
// spacing, scale) so they hold for whichever fallback font the machine provides.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using SkiaSharp;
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

    private static SKFontStyle RegularStyle =>
        new(SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);

    private static SKTypeface DefaultTypeface()
    {
        var family = TextOutline.DefaultFont;
        return (family.Length > 0 ? SKTypeface.FromFamilyName(family, RegularStyle) : null)
            ?? SKTypeface.FromFamilyName(null, RegularStyle) ?? SKTypeface.Default;
    }

    private static (int CodePoint, string FamilyName)? FindFallback()
    {
        using var defaultFont = new SKFont(DefaultTypeface(), 1000) { Subpixel = true, Hinting = SKFontHinting.None };
        foreach (var codepoint in new[] { 0x4E2D, 0x2212, 0x0416, 0x03A9 })
        {
            if (defaultFont.GetGlyph(codepoint) != 0) continue;
            var fallback = SKFontManager.Default.MatchCharacter(TextOutline.DefaultFont, RegularStyle, null, codepoint);
            if (fallback is null) continue;
            var familyName = fallback.FamilyName;
            bool hasGlyph;
            using (var fallbackFont = new SKFont(fallback, 1000) { Subpixel = true, Hinting = SKFontHinting.None })
                hasGlyph = fallbackFont.GetGlyph(codepoint) != 0;
            if (hasGlyph) return (codepoint, familyName);
        }
        return null;
    }

    private static void AssertPolylinesEqual(List<Polyline> expected, List<Polyline> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Closed, actual[i].Closed);
            Assert.Equal(expected[i].Points.Count, actual[i].Points.Count);
            for (var j = 0; j < expected[i].Points.Count; j++)
            {
                var e = expected[i].Points[j];
                var a = actual[i].Points[j];
                Assert.True(Math.Abs(e.X - a.X) <= 1e-9 && Math.Abs(e.Y - a.Y) <= 1e-9
                    && Math.Abs(e.Z - a.Z) <= 1e-9 && Math.Abs(e.Bulge - a.Bulge) <= 1e-9,
                    $"polyline {i} point {j}: expected ({e.X}, {e.Y}, {e.Z}), got ({a.X}, {a.Y}, {a.Z})");
            }
        }
    }

    private static double GlyphWidth(SKTypeface typeface, int codepoint)
    {
        using var font = new SKFont(typeface, 1000) { Subpixel = true, Hinting = SKFontHinting.None };
        return font.GetGlyphWidths(new[] { font.GetGlyph(codepoint) })[0];
    }

    [Fact]
    public void FallbackGlyphEqualsDirectFont()
    {
        var found = FindFallback();
        if (found is null) return;
        var (codepoint, familyName) = found.Value;
        var text = char.ConvertFromUtf32(codepoint) + char.ConvertFromUtf32(codepoint);
        var direct = Text(text);
        direct.Font = familyName;
        var fallbackOutlines = TextOutline.Convert(Text(text), 0.01);
        var directOutlines = TextOutline.Convert(direct, 0.01);
        Assert.NotEmpty(directOutlines);
        AssertPolylinesEqual(directOutlines, fallbackOutlines);
    }

    [Fact]
    public void FallbackAdvanceIncludedInCentredWidth()
    {
        var found = FindFallback();
        if (found is null) return;
        var (codepoint, familyName) = found.Value;
        var fallbackTypeface = SKTypeface.FromFamilyName(familyName, RegularStyle);
        if (fallbackTypeface is null) return;
        var defaultTypeface = DefaultTypeface();
        var width = GlyphWidth(defaultTypeface, 'a') + GlyphWidth(fallbackTypeface, codepoint) + GlyphWidth(defaultTypeface, 'b');
        var text = "a" + char.ConvertFromUtf32(codepoint) + "b";
        var leftText = Text(text);
        var centreText = Text(text, HorizontalAlign.Center);
        var left = TextOutline.Convert(leftText, 0.01);
        var centre = TextOutline.Convert(centreText, 0.01);
        Assert.NotEmpty(left);
        Assert.Equal(left.Count, centre.Count);
        var shift = -width / 2 * (leftText.Height / 1000);
        for (var i = 0; i < left.Count; i++)
        {
            Assert.Equal(left[i].Points.Count, centre[i].Points.Count);
            for (var j = 0; j < left[i].Points.Count; j++)
            {
                var l = left[i].Points[j];
                var c = centre[i].Points[j];
                Assert.True(Math.Abs(c.X - (l.X + shift)) <= 1e-9 && Math.Abs(c.Y - l.Y) <= 1e-9
                    && Math.Abs(c.Z - l.Z) <= 1e-9 && Math.Abs(c.Bulge - l.Bulge) <= 1e-9,
                    $"polyline {i} point {j}: expected ({l.X + shift}, {l.Y}, {l.Z}), got ({c.X}, {c.Y}, {c.Z})");
            }
        }
    }

    [Fact]
    public void UnmatchedCodePointUsesNotdefGlyph()
    {
        var matched = SKFontManager.Default.MatchCharacter(TextOutline.DefaultFont, RegularStyle, null, 0x10FFFD);
        if (matched is not null) return;
        var unmatched = TextOutline.Convert(Text("\U0010FFFD"), 0.01);
        var other = TextOutline.Convert(Text("\U0010FFFC"), 0.01);
        AssertPolylinesEqual(other, unmatched);
        using var font = new SKFont(DefaultTypeface(), 1000) { Subpixel = true, Hinting = SKFontHinting.None };
        using var path = font.GetGlyphPath(0);
        var contours = 0;
        if (path is not null)
        {
            var points = new SKPoint[4];
            using var iterator = path.CreateRawIterator();
            SKPathVerb verb;
            while ((verb = iterator.Next(points)) != SKPathVerb.Done)
                if (verb == SKPathVerb.Move) contours++;
        }
        Assert.Equal(contours, unmatched.Count);
        if (contours > 0) Assert.NotEmpty(unmatched);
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
