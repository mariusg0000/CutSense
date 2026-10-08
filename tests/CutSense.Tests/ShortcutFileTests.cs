// WHAT: Tests of the shortcut override file (ui-workspace.md, Keyboard shortcuts).
// HOW: Round trip through a temporary folder; a corrupt file reports a problem and gives no overrides.
using CutSense.Core.Session;

namespace CutSense.Tests;

public class ShortcutFileTests
{
    private static string Temp()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cutsense-sc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void RoundTripKeepsEmptyGestures()
    {
        var dir = Temp();
        ShortcutFile.Save(dir, new Dictionary<string, string> { ["file.new"] = "Ctrl+N", ["view.fit"] = "" });
        var loaded = ShortcutFile.Load(dir, out var problem);
        Assert.Null(problem);
        Assert.Equal("Ctrl+N", loaded["file.new"]);
        Assert.Equal("", loaded["view.fit"]);
    }

    [Fact]
    public void MissingFileMeansNoOverrides()
    {
        Assert.Empty(ShortcutFile.Load(Temp(), out var problem));
        Assert.Null(problem);
    }

    [Fact]
    public void CorruptFileReportsProblem()
    {
        var dir = Temp();
        File.WriteAllText(Path.Combine(dir, ShortcutFile.FileName), "{ nope");
        Assert.Empty(ShortcutFile.Load(dir, out var problem));
        Assert.NotNull(problem);
    }
}
