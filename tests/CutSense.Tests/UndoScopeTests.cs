// WHAT: UndoStack scopes: each command remembers the scope current when it executed.
// HOW: Scope is set between Execute calls; NextUndoScope/NextRedoScope follow undo and redo.
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class UndoScopeTests
{
    [Fact]
    public void ScopesFollowUndoAndRedo()
    {
        var u = new UndoStack();
        Assert.Null(u.NextUndoScope);
        Assert.Null(u.NextRedoScope);
        u.Scope = "ws.design";
        u.Execute("a", () => { }, () => { });
        u.Scope = "ws.machining";
        u.Execute("b", () => { }, () => { });
        Assert.Equal("ws.machining", u.NextUndoScope);
        u.Undo();
        Assert.Equal("ws.design", u.NextUndoScope);
        Assert.Equal("ws.machining", u.NextRedoScope);
        u.Scope = "ws.output";
        u.Redo();
        Assert.Equal("ws.machining", u.NextUndoScope);
        Assert.Null(u.NextRedoScope);
    }

    [Fact]
    public void OutputStageStepIsUndoableOnlyInItsOwnScope()
    {
        var u = new UndoStack { Scope = "ws.design" };
        u.Execute("a", () => { }, () => { });
        Assert.NotEqual("ws.output", u.NextUndoScope);
        u.Scope = "ws.output";
        u.Execute("b", () => { }, () => { });
        Assert.Equal("ws.output", u.NextUndoScope);
    }
}
