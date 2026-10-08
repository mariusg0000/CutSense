// WHAT: Icon set contract (ui-theme.md, Icons): every id resolves to a valid path data and an unknown id fails loudly.
using CutSense.App;

namespace CutSense.Tests;

public class IconTests
{
    [Fact]
    public void EveryIconHasPathData()
    {
        Assert.NotEmpty(Icons.Ids);
        foreach (var id in Icons.Ids)
            Assert.Matches(@"^M[MmLlHhVvCcSsQqTtAaZz0-9eE\s,.\-]+$", Icons.Data(id)); // path syntax only; parsing needs a render platform
    }

    [Theory]
    [InlineData("file.save"), InlineData("draw.polyline"), InlineData("mop.Profile3D"), InlineData("view.fit"), InlineData("mach.produce")]
    public void CoreCommandsHaveIcons(string id) => Assert.True(Icons.Has(id));

    [Fact]
    public void UnknownIconThrows() => Assert.Throws<KeyNotFoundException>(() => Icons.Data("nope"));
}
