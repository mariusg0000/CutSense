// WHAT: Tests of the document session and the property grid rows (T16), derived from document-model.md
// and ui-workspace.md acceptance criteria (new drawing, undo, property states, messages, Basic/Advanced).
// HOW: A Workspace without system folder uses the shipped libraries; files go to a temp folder.
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Session;
using Xunit;

namespace CamAll.Tests;

public class WorkspaceTests
{
    private static readonly DateTime Now = new(2026, 10, 7, 12, 0, 0);

    private static Workspace NewWorkspace() => new(clock: () => Now);

    private static CircleEntity AddCircle(Workspace ws, double x = 0, double y = 0, double d = 8)
    {
        var c = new CircleEntity { Center = new Point3(x, y, 0), Diameter = d };
        ws.AddEntity(c);
        return c;
    }

    private static PropertyRow Row(Workspace ws, object node, string name) => PropertyRows.For(ws, node).Single(r => r.Name == name);

    [Fact]
    public void NewDrawingHasDefaultLayerAndPart()
    {
        var ws = NewWorkspace();
        Assert.Equal("Default", ws.Drawing.Layers.Single().Name);
        Assert.Single(ws.Drawing.Machining.Parts);
        Assert.False(ws.Dirty);
    }

    [Fact]
    public void AddEntityMarksDirtyAndUndoRestores()
    {
        var ws = NewWorkspace();
        var c = AddCircle(ws);
        Assert.True(ws.Dirty);
        Assert.Contains(c, ws.Drawing.AllEntities);
        ws.UndoLast();
        Assert.Empty(ws.Drawing.AllEntities);
        ws.RedoLast();
        Assert.Contains(c, ws.Drawing.AllEntities);
    }

    [Fact]
    public void DeleteEntitiesKeepsOrderOnUndoAndClearsSelection()
    {
        var ws = NewWorkspace();
        var a = AddCircle(ws);
        var b = AddCircle(ws, 20);
        var c = AddCircle(ws, 40);
        ws.Select(new Entity[] { a, c });
        ws.DeleteEntities(ws.Selection.ToList());
        Assert.Equal(new Entity[] { b }, ws.Drawing.AllEntities);
        Assert.Empty(ws.Selection);
        ws.UndoLast();
        Assert.Equal(new Entity[] { a, b, c }, ws.Drawing.AllEntities);
    }

    [Fact]
    public void AddMopCreatesPartWhenNoneAndUndoRemovesIt()
    {
        var ws = NewWorkspace();
        ws.Drawing.Machining.Parts.Clear();
        ws.Drawing.Machining.ActivePart = null;
        var c = AddCircle(ws);
        var mop = ws.AddMop(MopType.Profile, new[] { c });
        Assert.Equal(new[] { c.Id }, mop.PrimitiveIds);
        Assert.Single(ws.Drawing.Machining.Parts);
        ws.UndoLast();
        Assert.Empty(ws.Drawing.Machining.Parts);
        ws.RedoLast();
        Assert.Same(mop, ws.Drawing.Machining.AllMops.Single());
    }

    [Fact]
    public void EntityRowEditIsUndoable()
    {
        var ws = NewWorkspace();
        var c = AddCircle(ws);
        Row(ws, c, "Diameter").Set!("12.5");
        Assert.Equal(12.5, c.Diameter);
        ws.UndoLast();
        Assert.Equal(8, c.Diameter);
        Assert.Throws<FormatException>(() => Row(ws, c, "Diameter").Set!("abc"));
    }

    [Fact]
    public void PointRowsParseAndFormat()
    {
        var ws = NewWorkspace();
        var c = AddCircle(ws, 1, 2);
        Assert.Equal("1, 2, 0", Row(ws, c, "Center").Get());
        Row(ws, c, "Center").Set!("5 6");
        Assert.Equal(new Point3(5, 6, 0), c.Center);
    }

    [Fact]
    public void EveryRowHasDescriptionOrIsReadonlyInfo()
    {
        var ws = NewWorkspace();
        var c = AddCircle(ws);
        var mop = ws.AddMop(MopType.Profile, new[] { c });
        foreach (var node in new object[] { ws.Drawing, ws.Drawing.Layers[0], c, ws.Drawing.Machining, ws.Drawing.Machining.Parts[0], mop })
            Assert.All(PropertyRows.For(ws, node), r => Assert.NotEqual("", r.Description));
    }

    [Fact]
    public void SavePreset_CopiesOnlyOwnValues_AndTheMopInheritsThemAfter()
    {
        var ws = NewWorkspace();
        var mop = ws.AddMop(MopType.Profile, new[] { AddCircle(ws) });
        mop.Properties.SetValue(MopProp.CutFeedrate, 640.0);
        var lib = ws.Libraries.Presets.First(l => l.Name == "Standard-mm");

        var preset = ws.SavePreset(mop, lib, "Fast");
        Assert.Equal("Fast", mop.Preset);
        Assert.Equal(640.0, preset.Properties.GetDouble(MopProp.CutFeedrate));
        Assert.Null(preset.Properties.GetDouble(MopProp.PlungeFeedrate)); // never set on the MOP
        Assert.Equal(PropState.Inherit, mop.Properties.Get(MopProp.CutFeedrate).State);
        Assert.Equal("Preset:Fast", ws.ContextFor(ws.Drawing.Machining.Parts[0], mop).ResolveWithSource(MopProp.CutFeedrate).Source);
        Assert.True(ws.LibrariesModified);

        ws.UndoLast();
        Assert.Null(lib.Find("Fast"));
        Assert.Equal("", mop.Preset);
        Assert.Equal(PropState.Value, mop.Properties.Get(MopProp.CutFeedrate).State);
        Assert.Throws<ArgumentException>(() => ws.SavePreset(mop, lib, "Basic"));
    }

    [Fact]
    public void UpdatePreset_WritesOwnValuesIntoTheCurrentPreset()
    {
        var ws = NewWorkspace();
        var mop = ws.AddMop(MopType.Profile, new[] { AddCircle(ws) });
        Assert.Throws<InvalidOperationException>(() => ws.UpdatePreset(mop)); // no preset chosen
        mop.Preset = "Basic";
        var basic = ws.Libraries.Presets.SelectMany(l => l.Presets).First(p => p.Name == "Basic");
        mop.Properties.SetValue(MopProp.DepthIncrement, 0.5);

        ws.UpdatePreset(mop);
        Assert.Equal(0.5, basic.Properties.GetDouble(MopProp.DepthIncrement));
        Assert.Equal(PropState.Inherit, mop.Properties.Get(MopProp.DepthIncrement).State);
        ws.UndoLast();
        Assert.Equal(1.0, basic.Properties.GetDouble(MopProp.DepthIncrement));
        Assert.Equal(0.5, mop.Properties.GetDouble(MopProp.DepthIncrement));
    }

    [Fact]
    public void MopRowsShowResolvedValueAndStates()
    {
        var ws = NewWorkspace();
        var mop = ws.AddMop(MopType.Profile, new[] { AddCircle(ws) });
        var depth = Row(ws, mop, "Target Depth");
        Assert.Equal(PropState.Inherit, depth.GetState!());
        depth.Set!("-5");
        Assert.Equal("-5", depth.Get());
        Assert.Equal(PropState.Value, depth.GetState!());
        depth.SetState!(PropState.Inherit);
        Assert.Equal(PropState.Inherit, depth.GetState!());
        ws.UndoLast();
        Assert.Equal(PropState.Value, depth.GetState!());
        Assert.Equal("Schema", Row(ws, mop, "Cut Feedrate").Inherited!());
    }

    [Fact]
    public void BasicViewHidesAdvancedUnlessExplicit()
    {
        var ws = NewWorkspace();
        var mop = ws.AddMop(MopType.Profile, new[] { AddCircle(ws) });
        var rows = PropertyRows.For(ws, mop);
        Assert.DoesNotContain(PropertyRows.Visible(rows, advanced: false), r => r.Name == "Clearance Plane");
        Assert.Contains(PropertyRows.Visible(rows, advanced: true), r => r.Name == "Clearance Plane");
        Row(ws, mop, "Clearance Plane").Set!("3");
        Assert.Contains(PropertyRows.Visible(PropertyRows.For(ws, mop), advanced: false), r => r.Name == "Clearance Plane");
    }

    [Fact]
    public void GenerateToolpathsLogsStatisticsAtLevelTwoOnly()
    {
        var ws = NewWorkspace();
        var mop = ws.AddMop(MopType.Profile, new[] { AddCircle(ws) });
        Row(ws, mop, "Tool Diameter").Set!("2");
        Row(ws, mop, "Target Depth").Set!("-2");
        Row(ws, mop, "Depth Increment").Set!("1");
        ws.GenerateToolpaths();
        Assert.True(ws.Toolpaths[mop].Moves.Count > 0);
        Assert.DoesNotContain(ws.Messages, m => m.Text.Contains("machining time"));
        ws.DiagnosticLevel = 2;
        ws.ClearMessages();
        ws.GenerateToolpaths();
        var line = Assert.Single(ws.Messages, m => m.Text.Contains("machining time"));
        Assert.Equal(mop, line.Mop);
    }

    [Fact]
    public void ErrorsAreLoggedWithTheirMopAtLevelZero()
    {
        var ws = NewWorkspace();
        ws.DiagnosticLevel = 0;
        var mop = ws.AddMop(MopType.Profile, Array.Empty<Entity>());
        ws.GenerateToolpaths();
        Assert.All(ws.Messages, m => Assert.Equal(Severity.Error, m.Severity));
        Assert.All(ws.Messages, m => Assert.Equal(mop, m.Mop));
    }

    [Fact]
    public void SaveAndOpenRoundTripKeepsTitleAndClearsDirty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "camall-ws-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var ws = NewWorkspace();
            AddCircle(ws);
            Assert.EndsWith("*", ws.Title);
            var path = Path.Combine(dir, "plate.camall");
            ws.Save(path);
            Assert.Equal("plate", ws.Title);
            var other = NewWorkspace();
            other.Open(path);
            Assert.Single(other.Drawing.AllEntities);
            Assert.False(other.Dirty);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void SelectAllSkipsHiddenAndLockedLayers()
    {
        var ws = NewWorkspace();
        var a = AddCircle(ws);
        var hidden = ws.Drawing.AddLayer("Hidden");
        ws.AddEntity(new CircleEntity { Diameter = 1 }, hidden);
        hidden.Visible = false;
        var locked = ws.Drawing.AddLayer("Locked");
        ws.AddEntity(new CircleEntity { Diameter = 1 }, locked);
        locked.Locked = true;
        ws.SelectAll();
        Assert.Equal(new Entity[] { a }, ws.Selection);
    }
}
