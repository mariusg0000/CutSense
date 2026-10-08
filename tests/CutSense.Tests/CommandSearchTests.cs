// WHAT: Tests of the command search ranking (ui-workspace.md, Command search).
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class CommandSearchTests
{
    private static readonly List<CommandEntry> All = new()
    {
        new("mop.Profile", "Profile", "Machining > Operations", null, true),
        new("mop.Pocket", "Pocket", "Machining > Operations", null, true),
        new("edit.undo", "Undo", "Edit", "Ctrl+Z", true),
        new("edit.redo", "Redo", "Edit", "Ctrl+Y", false),
        new("view.toolpaths", "Show Toolpaths", "Machining > Toolpaths", null, true),
        new("mach.generate", "Generate Toolpaths", "Machining > Toolpaths", "Ctrl+T", true),
    };

    [Fact]
    public void PrefixFindsCommandAndKeepsShortcut()
    {
        var r = CommandSearch.Find(All, "pock", new List<string>());
        Assert.Equal("mop.Pocket", Assert.Single(r).Id);
        Assert.Equal("Ctrl+Z", CommandSearch.Find(All, "UNDO", new List<string>()).Single().Shortcut);
    }

    [Fact]
    public void TitleMatchesRankBeforePathMatchesAndPrefixBeforeSubstring()
    {
        var r = CommandSearch.Find(All, "tool", new List<string>()).Select(c => c.Id).ToList();
        Assert.Equal(new[] { "view.toolpaths", "mach.generate" }, r); // word prefix, catalogue order
        var path = CommandSearch.Find(All, "operations", new List<string>()).Select(c => c.Id);
        Assert.Equal(new[] { "mop.Profile", "mop.Pocket" }, path);
        Assert.Equal("mop.Profile", CommandSearch.Find(All, "ro", new List<string>()).First().Id);
    }

    [Fact]
    public void DisabledCommandsAreListedButFlagged()
    {
        Assert.False(CommandSearch.Find(All, "redo", new List<string>()).Single().Enabled);
    }

    [Fact]
    public void EmptyQueryListsRecentCommandsOnly()
    {
        var recent = new List<string> { "edit.redo", "gone", "mop.Pocket" };
        Assert.Equal(new[] { "edit.redo", "mop.Pocket" }, CommandSearch.Find(All, "  ", recent).Select(c => c.Id));
        Assert.Empty(CommandSearch.Find(All, "", new List<string>()));
    }

    [Fact]
    public void RecentListIsLimitedToFive()
    {
        var many = Enumerable.Range(0, 8).Select(i => new CommandEntry("c" + i, "C" + i, "", null, true)).ToList();
        Assert.Equal(CommandSearch.RecentCount, CommandSearch.Find(many, "", many.Select(c => c.Id).ToList()).Count);
    }
}
