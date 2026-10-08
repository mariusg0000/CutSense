// WHAT: Toolbox list tests from ui-workspace.md (Configurable toolbox): default, add, remove, move, reset, persistence.
// HOW: Pure list operations plus an Options JSON round trip.
using CutSense.Core.Session;

namespace CutSense.Tests;

public class ToolboxLayoutTests
{
    [Fact]
    public void DefaultsPerWorkspace()
    {
        var o = new Options();
        Assert.Equal(10, o.Toolboxes["ws.design"].Count);
        Assert.Equal(7, o.Toolboxes["ws.machining"].Count);
        Assert.Equal(new[] { "mach.produce", "mach.editGcode", "file.exportDxf" }, o.Toolboxes["ws.output"]);
    }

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
        ToolboxLayout.Reset(ids, "ws.machining");
        Assert.Equal(ToolboxLayout.Defaults["ws.machining"], ids);
    }

    [Fact]
    public void OptionsRoundTripKeepsOrderAndBarFlag()
    {
        var o = new Options { ShowWorkspaceBar = true };
        o.Toolboxes["ws.design"] = new List<string> { "tx.move", "draw.line" };
        var back = Options.FromJson(o.ToJson());
        Assert.Equal(new[] { "tx.move", "draw.line" }, back.Toolboxes["ws.design"]);
        Assert.Equal(7, back.Toolboxes["ws.machining"].Count);
        Assert.Equal(3, back.Toolboxes["ws.output"].Count);
        Assert.True(back.ShowWorkspaceBar);
    }
}
