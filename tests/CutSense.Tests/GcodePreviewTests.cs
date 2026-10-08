// WHAT: Tests of the Preview & Export gcode result (ui-stages.md): currency by ContentRevision and the text to export.
// HOW: Plain Workspace with one Profile MOP.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Post;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class GcodePreviewTests
{
    private static (Workspace Ws, Mop Mop) Setup()
    {
        var ws = new Workspace();
        var rect = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 10, Height = 10 };
        ws.AddEntity(rect);
        var mop = ws.AddMop(MopType.Profile, new Entity[] { rect });
        return (ws, mop);
    }

    [Fact]
    public void Produce_IsCurrent_UntilContentChanges()
    {
        var (ws, _) = Setup();
        var preview = GcodePreview.Produce(ws);
        Assert.True(preview.IsCurrent(ws));
        ws.AddEntity(new RectangleEntity { LowerLeft = new Point3(30, 0, 0), Width = 5, Height = 5 });
        Assert.False(preview.IsCurrent(ws));
    }

    [Fact]
    public void DisplayToggle_KeepsPreviewCurrent()
    {
        var (ws, _) = Setup();
        var preview = GcodePreview.Produce(ws);
        ws.TouchView();
        Assert.True(preview.IsCurrent(ws));
    }

    [Fact]
    public void Write_StoresExactlyResultText()
    {
        var (ws, _) = Setup();
        var preview = GcodePreview.Produce(ws);
        var path = Path.Combine(Path.GetTempPath(), $"preview-{Guid.NewGuid():N}.nc");
        try
        {
            GcodeProducer.Write(path, preview.Result.Text, 0);
            Assert.Equal(preview.Result.Text, File.ReadAllText(path));
            Assert.NotEmpty(preview.Result.Text);
        }
        finally { File.Delete(path); }
    }
}
