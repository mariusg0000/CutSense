// WHAT: Tests of the gcode destination rules (config-system.md Out File Prompt, gcode-output.md).
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class GcodeDestinationTests
{
    private static (Workspace Ws, string Dir) Setup(string machiningOut = "")
    {
        var dir = Path.Combine(Path.GetTempPath(), "cutsense-dest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var ws = new Workspace();
        ws.New(Units.Mm);
        ws.Drawing.Name = "job";
        ws.Drawing.Machining.OutFile = machiningOut;
        return (ws, dir);
    }

    [Fact]
    public void NoOutFile_Asks_WithSuggestedName()
    {
        var (ws, dir) = Setup();
        var t = GcodeDestination.Resolve(ws, new Options(), null, null, dir);
        Assert.True(t.Ask);
        Assert.Null(t.Path);
        Assert.Equal("job.nc", t.SuggestedName);
        Assert.Equal(dir, t.StartFolder);
    }

    [Fact]
    public void IfExists_AsksOnlyWhenFileExists()
    {
        var (ws, dir) = Setup();
        var file = Path.Combine(dir, "out.nc");
        ws.Drawing.Machining.OutFile = file;
        var o = new Options();
        Assert.False(GcodeDestination.Resolve(ws, o, null, null, null).Ask);
        File.WriteAllText(file, "x");
        Assert.True(GcodeDestination.Resolve(ws, o, null, null, null).Ask);
        o.OutFilePrompt = OutFilePrompt.Never;
        Assert.False(GcodeDestination.Resolve(ws, o, null, null, null).Ask);
        o.OutFilePrompt = OutFilePrompt.Always;
        Assert.True(GcodeDestination.Resolve(ws, o, null, null, null).Ask);
    }

    [Fact]
    public void PartScope_UsesPartOutFile_OrSuggestsPartName()
    {
        var (ws, dir) = Setup(Path.Combine(Path.GetTempPath(), "machining.nc"));
        var part = ws.Drawing.Machining.Parts[0];
        var t = GcodeDestination.Resolve(ws, new Options(), part, null, null);
        Assert.Null(t.Path);
        Assert.True(t.Ask);
        Assert.Equal($"job.{part.Name}.nc", t.SuggestedName);
        part.OutFile = Path.Combine(dir, "part.nc");
        var t2 = GcodeDestination.Resolve(ws, new Options(), part, null, null);
        Assert.Equal(part.OutFile, t2.Path);
        Assert.False(t2.Ask);
        Assert.Equal(dir, t2.StartFolder);
    }

    [Fact]
    public void MissingFolders_AreSkipped()
    {
        var (ws, dir) = Setup(Path.Combine("/no/such/folder", "m.nc"));
        var t = GcodeDestination.Resolve(ws, new Options(), null, null, dir);
        Assert.Equal(dir, t.StartFolder);
    }
}
