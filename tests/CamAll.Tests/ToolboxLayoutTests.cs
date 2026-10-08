// WHAT: Toolbox list tests from ui-workspace.md (Configurable toolbox): default, add, remove, move, reset, persistence.
// HOW: Pure list operations plus an Options JSON round trip.
using CamAll.Core.Session;

namespace CamAll.Tests;

public class ToolboxLayoutTests
{
    [Fact]
    public void DefaultHasThirteenIds() => Assert.Equal(13, new Options().Toolbox.Count);

    [Fact]
    public void AddAppendsOnce()
    {
        var ids = new List<string> { "a" };
        ToolboxLayout.Add(ids, "b");
        ToolboxLayout.Add(ids, "b");
        Assert.Equal(new[] { "a", "b" }, ids);
    }

    [Fact]
    public void RemoveUnknownIsNoOp()
    {
        var ids = new List<string> { "a", "b" };
        ToolboxLayout.Remove(ids, "x");
        ToolboxLayout.Remove(ids, "a");
        Assert.Equal(new[] { "b" }, ids);
    }

    [Fact]
    public void MoveIsClampedAtTheEnds()
    {
        var ids = new List<string> { "a", "b", "c" };
        ToolboxLayout.Move(ids, "a", -1);
        ToolboxLayout.Move(ids, "c", 1);
        Assert.Equal(new[] { "a", "b", "c" }, ids);
        ToolboxLayout.Move(ids, "c", -1);
        Assert.Equal(new[] { "a", "c", "b" }, ids);
    }

    [Fact]
    public void ResetRestoresDefault()
    {
        var ids = new List<string> { "a" };
        ToolboxLayout.Reset(ids);
        Assert.Equal(ToolboxLayout.Default, ids);
    }

    [Fact]
    public void OptionsRoundTripKeepsOrderAndBarFlag()
    {
        var o = new Options { ShowWorkspaceBar = true };
        o.Toolbox.Clear();
        o.Toolbox.AddRange(new[] { "tx.move", "draw.line" });
        var back = Options.FromJson(o.ToJson());
        Assert.Equal(new[] { "tx.move", "draw.line" }, back.Toolbox);
        Assert.True(back.ShowWorkspaceBar);
    }
}
