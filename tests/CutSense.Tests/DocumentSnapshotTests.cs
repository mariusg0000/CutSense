// WHAT: Tests of the snapshot and diff engine (platform-agent-mcp.md, "Change detection and diff"):
// add, remove, modify, rename, selection-only, library change, derived data left out.
// HOW: Documents are built in code; each test takes a snapshot, changes the workspace, and diffs.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class DocumentSnapshotTests
{
    private static (Workspace Ws, CircleEntity Circle) Sample()
    {
        var ws = new Workspace();
        var circle = new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 10 };
        ws.Drawing.AddEntity(circle);
        return (ws, circle);
    }

    [Fact]
    public void Unchanged_HasNoDiff()
    {
        var (ws, _) = Sample();
        Assert.Empty(DocumentSnapshot.Take(ws).Diff(DocumentSnapshot.Take(ws)));
    }

    [Fact]
    public void AddedAndRemovedEntity_AreListedByReference()
    {
        var (ws, circle) = Sample();
        var before = DocumentSnapshot.Take(ws);
        var added = new CircleEntity { Diameter = 3 };
        ws.Drawing.AddEntity(added);
        ws.Drawing.RemoveEntity(circle);
        var changes = before.Diff(DocumentSnapshot.Take(ws));
        Assert.Contains(changes, c => c.Ref == $"entity:{added.Id}" && c.Kind == "added");
        Assert.Contains(changes, c => c.Ref == $"entity:{circle.Id}" && c.Kind == "removed");
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void ModifiedEntity_ListsOnlyTheChangedProperty_WithOldAndNew()
    {
        var (ws, circle) = Sample();
        var before = DocumentSnapshot.Take(ws);
        circle.Diameter = 12;
        var change = Assert.Single(before.Diff(DocumentSnapshot.Take(ws)));
        Assert.Equal($"entity:{circle.Id}", change.Ref);
        Assert.Equal("modified", change.Kind);
        var p = Assert.Single(change.Properties);
        Assert.Equal("diameter", p.Name);
        Assert.Equal(10, p.Old!.GetValue<double>());
        Assert.Equal(12, p.New!.GetValue<double>());
    }

    [Fact]
    public void Rename_IsOneModifiedName_NotDeleteAndAdd()
    {
        var (ws, _) = Sample();
        var layer = ws.Drawing.ActiveLayer;
        var part = ws.Drawing.Machining.Parts[0];
        var before = DocumentSnapshot.Take(ws);
        TreeCommands.Rename(ws, layer, "Cuts");
        TreeCommands.Rename(ws, part, "Top side");
        var changes = before.Diff(DocumentSnapshot.Take(ws));
        Assert.Equal(2, changes.Count);
        Assert.All(changes, c => Assert.Equal("modified", c.Kind));
        Assert.All(changes, c => Assert.Equal("name", Assert.Single(c.Properties).Name));
        Assert.Contains(changes, c => c.Ref == $"layer:{layer.Id}");
        Assert.Contains(changes, c => c.Ref == $"part:{part.Id}");
    }

    [Fact]
    public void MovedEntity_ShowsNewLayer()
    {
        var (ws, circle) = Sample();
        var other = TreeCommands.AddLayer(ws, "Other");
        var before = DocumentSnapshot.Take(ws);
        TreeCommands.MoveToLayer(ws, new Entity[] { circle }, other);
        var change = Assert.Single(before.Diff(DocumentSnapshot.Take(ws)), c => c.Ref == $"entity:{circle.Id}");
        Assert.Equal("layer", Assert.Single(change.Properties).Name);
    }

    [Fact]
    public void SelectionOnly_IsNoDiff()
    {
        var (ws, circle) = Sample();
        var before = DocumentSnapshot.Take(ws);
        ws.Select(new Entity[] { circle });
        Assert.Empty(before.Diff(DocumentSnapshot.Take(ws)));
    }

    [Fact]
    public void MopChange_ShowsParameterOnly_NotCachedValues()
    {
        var (ws, circle) = Sample();
        var mop = ws.AddMop(MopType.Profile, new Entity[] { circle });
        var before = DocumentSnapshot.Take(ws);
        // Resolving defaults fills the cache; that is derived data and must not show.
        mop.Properties.SetCached("CutDepth", 3.0);
        Assert.Empty(before.Diff(DocumentSnapshot.Take(ws)));
        TreeCommands.Rename(ws, mop, "Outline");
        var change = Assert.Single(before.Diff(DocumentSnapshot.Take(ws)));
        Assert.Equal($"mop:{mop.Id}", change.Ref);
        Assert.Equal("name", Assert.Single(change.Properties).Name);
    }

    [Fact]
    public void LibraryChange_IsListed()
    {
        var (ws, _) = Sample();
        var lib = ws.Libraries.Tools.First();
        var tool = lib.Tools.First();
        var before = DocumentSnapshot.Take(ws);
        tool.Diameter += 1;
        lib.Add(new Tool { Index = lib.Tools.Max(t => t.Index) + 1, Diameter = 2 });
        var changes = before.Diff(DocumentSnapshot.Take(ws));
        Assert.Contains(changes, c => c.Ref == $"tool:{lib.Name}/{tool.Index}" && c.Properties.Any(p => p.Name == "diameter"));
        Assert.Contains(changes, c => c.Kind == "added" && c.Ref.StartsWith($"tool:{lib.Name}/"));
    }
}
