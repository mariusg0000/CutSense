// WHAT: Tests of the configuration (config-system.md: Options dialog and persistence).
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class OptionsTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "cutsense-opt-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ChangeSaveReload_ValuePersists()
    {
        var dir = Temp();
        var path = Path.Combine(dir, Options.FileName);
        var o = new Options { SelectColor = new Rgb(1, 2, 3), FileBackups = 3, RotationMode = RotationMode.LeftMiddle };
        o.GridMetric.Major = 25;
        o.Save(path, 2);
        var back = Options.Load(path, out var problem);
        Assert.Null(problem);
        Assert.Equal(new Rgb(1, 2, 3), back.SelectColor);
        Assert.Equal(3, back.FileBackups);
        Assert.Equal(RotationMode.LeftMiddle, back.RotationMode);
        Assert.Equal(25, back.GridMetric.Major);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void CorruptFile_DefaultsAndMessage()
    {
        var dir = Temp();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Options.FileName);
        File.WriteAllText(path, "{ not json");
        var o = Options.Load(path, out var problem);
        Assert.NotNull(problem);
        Assert.Equal(new Options().FileBackups, o.FileBackups);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void MissingFile_DefaultsWithoutMessage()
    {
        var o = Options.Load(Path.Combine(Temp(), "x.json"), out var problem);
        Assert.Null(problem);
        Assert.True(o.ShowGrid);
    }

    [Fact]
    public void UnknownKeys_AreKept()
    {
        var o = Options.FromJson("{\"FutureOption\": 5, \"FileBackups\": 4}");
        Assert.Equal(4, o.FileBackups);
        Assert.Contains("FutureOption", o.ToJson());
    }

    [Fact]
    public void Rows_EditApplies_AndRejectsBadText()
    {
        var o = new Options();
        var changes = 0;
        var rows = o.Rows(() => changes++);
        rows.Single(r => r.Name == "File Backups").Set!("5");
        rows.Single(r => r.Name == "Rotation Mode").Set!("leftright");
        rows.Single(r => r.Name == "Toolpath Rapid Color").Set!("#FF0000");
        rows.Single(r => r.Name == "Grid Metric").Set!("0, 0, 100, 100, 20, 2");
        Assert.Equal(5, o.FileBackups);
        Assert.Equal(RotationMode.LeftRight, o.RotationMode);
        Assert.Equal(new Rgb(255, 0, 0), o.ToolpathRapidColor);
        Assert.Equal(20, o.GridMetric.Major);
        Assert.Equal(4, changes);
        Assert.Throws<FormatException>(() => rows.Single(r => r.Name == "File Backups").Set!("x"));
        Assert.Throws<FormatException>(() => rows.Single(r => r.Name == "Rotation Mode").Set!("sideways"));
    }

    [Fact]
    public void SaveRotatesBackups()
    {
        var dir = Temp();
        var path = Path.Combine(dir, Options.FileName);
        var o = new Options();
        o.Save(path, 2); o.Save(path, 2); o.Save(path, 2);
        Assert.True(File.Exists(path + ".b1"));
        Assert.True(File.Exists(path + ".b2"));
        Assert.False(File.Exists(path + ".b3"));
        Directory.Delete(dir, true);
    }
}
