// WHAT: Tests of library editing, saving, post reload, drawing template and default layer colour
// (config-system.md, cam-styles-libraries.md acceptance).
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Path = System.IO.Path;

namespace CutSense.Tests;

public class LibraryEditTests
{
    private static (Workspace Ws, SystemFolder Folder, string Root) Make()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        var folder = new SystemFolder(root);
        folder.EnsureCreated();
        return (new Workspace(folder), folder, root);
    }

    [Fact]
    public void PresetEdit_SavesOnlyModifiedLibraryAndReloads()
    {
        var (ws, folder, root) = Make();
        try
        {
            var lib = ws.Libraries.Presets.First(l => l.Name == "Standard-mm");
            var preset = LibraryRows.AddPreset(ws, lib, "Brass");
            var row = LibraryRows.For(ws, preset).First(r => r.Name == "Cut Feedrate");
            row.Set!("333");
            Assert.True(ws.LibrariesModified);
            Assert.Equal(1, ws.SaveLibraries());
            Assert.False(ws.LibrariesModified);
            Assert.Equal(0, ws.SaveLibraries());
            ws.ReloadLibraries();
            var back = ws.Libraries.Presets.First(l => l.Name == "Standard-mm").Find("Brass")!;
            Assert.Equal(333.0, back.Properties.GetDouble(MopProp.CutFeedrate));
            Assert.Equal(PropState.Inherit, back.Properties.Get(MopProp.DepthIncrement).State);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ToolEdit_RenumberRenameAndDelete()
    {
        var (ws, _, root) = Make();
        try
        {
            var lib = ws.Libraries.Tools.First(l => l.Name == "Default-mm");
            var tool = LibraryRows.AddTool(ws, lib);
            Assert.Equal(6, tool.Index);
            LibraryRows.For(ws, tool).First(r => r.Name == "Diameter").Set!("4.5");
            Assert.Equal(4.5, tool.Diameter);
            LibraryRows.For(ws, lib).First(r => r.Name == "Name Format").Set!("T{$index} d{$diameter}");
            Assert.Equal("T6 d4.5", tool.Name);
            LibraryRows.RemoveTool(ws, lib, tool);
            Assert.Null(lib.Find(6));
            Assert.Equal(1, ws.SaveLibraries());
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void NewLibrary_IsSavedAsFile_AndDuplicateNameRejected()
    {
        var (ws, folder, root) = Make();
        try
        {
            ws.AddPresetLibrary("Wood-mm");
            Assert.Throws<ArgumentException>(() => ws.AddPresetLibrary("Wood-mm"));
            ws.SaveLibraries();
            Assert.True(File.Exists(Path.Combine(folder.Presets, "Wood-mm" + LibraryFiles.PresetExtension)));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ReloadPosts_PicksUpExternalEditOnly()
    {
        var (ws, folder, root) = Make();
        try
        {
            var lib = ws.Libraries.Presets[0];
            LibraryRows.AddPreset(ws, lib, "Keep");
            File.WriteAllText(Path.Combine(folder.Post, "Generic.campp"), "[Post File]\nedited\n");
            ws.ReloadPosts();
            Assert.Equal("edited", ws.Libraries.Posts.First(p => p.Name == "Generic").Text("Post File"));
            Assert.NotNull(lib.Find("Keep"));
            Assert.True(ws.LibrariesModified);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void New_UsesTemplateUnitsAndFallsBackWithWarning()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var template = Path.Combine(root, "t.cts");
            var d = new Drawing("t") { Units = Units.Inch };
            d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 2 });
            DrawingFile.Save(d, template, 0);
            var ws = new Workspace();
            ws.Options.DrawingTemplate = template;
            ws.New(Units.Mm);
            Assert.Equal(Units.Inch, ws.Drawing.Units);
            Assert.Single(ws.Drawing.AllEntities);
            Assert.Equal("", ws.Drawing.Name);
            Assert.False(ws.Dirty);

            ws.Options.DrawingTemplate = Path.Combine(root, "missing.cts");
            ws.New(Units.Mm);
            Assert.Equal(Units.Mm, ws.Drawing.Units);
            Assert.Contains(ws.Messages, m => m.Severity == Severity.Warning);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void New_AppliesDefaultLayerColour()
    {
        var ws = new Workspace();
        ws.Options.DefaultLayerColor = new Rgb(1, 2, 3);
        ws.New(Units.Mm);
        Assert.Equal(new Rgb(1, 2, 3), ws.Drawing.ActiveLayer.Color);
    }
}
