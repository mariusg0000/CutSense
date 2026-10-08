// WHAT: Tests of the theme palettes, derived from ui-theme.md (Themes, Semantic colour tokens acceptance)
// and config-system.md (view colour overrides).
// HOW: Contrast is the WCAG relative-luminance ratio computed here independently of the code under test.
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class PaletteTests
{
    public static IEnumerable<object[]> Themes => Enum.GetValues<Theme>().Select(t => new object[] { t });

    private static double Luminance(Rgb c)
    {
        static double Lin(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    private static double Contrast(Rgb a, Rgb b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Theory, MemberData(nameof(Themes))]
    public void EveryTheme_DefinesExactlyTheTokenSet(Theme theme)
    {
        var tokens = Palette.For(theme);
        Assert.Equal(Palette.Tokens.OrderBy(t => t), tokens.Keys.OrderBy(t => t));
    }

    [Theory, MemberData(nameof(Themes))]
    public void Text_MeetsAA_OnPanels(Theme theme)
    {
        var p = Palette.For(theme);
        foreach (var surface in new[] { "Surface", "SurfaceRaised", "Overlay" })
            foreach (var text in new[] { "Text", "TextMuted" })
                Assert.True(Contrast(p[text], p[surface]) >= 4.5, $"{theme}: {text} on {surface} = {Contrast(p[text], p[surface]):0.00}");
        Assert.True(Contrast(p["TextOnAccent"], p["Accent"]) >= 4.5, $"{theme}: TextOnAccent on Accent");
    }

    [Theory, MemberData(nameof(Themes))]
    public void Borders_Accent_AndStatus_Meet3To1_OnSurface(Theme theme)
    {
        var p = Palette.For(theme);
        foreach (var token in new[] { "Border", "Accent", "FocusRing", "Success", "Warning", "Error", "Info" })
            Assert.True(Contrast(p[token], p["Surface"]) >= 3, $"{theme}: {token} on Surface = {Contrast(p[token], p["Surface"]):0.00}");
    }

    [Fact]
    public void ViewBackground_IsDark_InEveryTheme()
    {
        foreach (var theme in Enum.GetValues<Theme>()) Assert.True(Luminance(Palette.For(theme)["ViewBackground"]) < 0.05);
    }

    [Fact]
    public void ViewColour_OptionOverridesTheme_AndEmptyFollowsTheme()
    {
        var o = new Options { Theme = Theme.Warm };
        Assert.Equal(Palette.For(Theme.Warm)["ViewGrid"], Palette.View(o, "ViewGrid"));
        o.GridColor = new Rgb(1, 2, 3);
        Assert.Equal(new Rgb(1, 2, 3), Palette.View(o, "ViewGrid"));
        o.Theme = Theme.Cool;
        Assert.Equal(new Rgb(1, 2, 3), Palette.View(o, "ViewGrid"));
        o.Rows().Single(r => r.Name == "Grid Color").Set!("");
        Assert.Equal(Palette.For(Theme.Cool)["ViewGrid"], Palette.View(o, "ViewGrid"));
        Assert.Equal(Palette.For(Theme.Cool)["ViewMarker"], Palette.View(o, "ViewMarker"));
    }

    [Fact]
    public void Theme_AndOverrides_RoundTripThroughJson_AndNullsAreNotWritten()
    {
        var o = new Options { Theme = Theme.Cool, SelectColor = new Rgb(9, 8, 7) };
        var json = o.ToJson();
        Assert.DoesNotContain("GridColor", json);
        var back = Options.FromJson(json);
        Assert.Equal(Theme.Cool, back.Theme);
        Assert.Equal(new Rgb(9, 8, 7), back.SelectColor);
        Assert.Null(back.GridColor);
    }
}
