// WHAT: Script entity tests from cad-scripting.md: generation, shared scripts, errors, explode, file round trip.
// HOW: Scripts are C#; geometry is checked through EntityConvert and the saved JSON.
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Scripting;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class ScriptTests
{
    private const string Seven = """
        var pl = new PolylineEntity();
        pl.Shape.Closed = true;
        for (var i = 0; i < 7; i++) pl.Shape.Points.Add(new PolyPoint(10 * Math.Cos(i * 2 * Math.PI / 7), 10 * Math.Sin(i * 2 * Math.PI / 7), 0, 0));
        Self.Entities.Add(pl);
        Self.Entities.Add(new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 4 });
        """;

    [Fact]
    public void ScriptAddsPolylineAndCircle()
    {
        var ws = new Workspace();
        var s = ws.InsertScript(Seven);
        Assert.Equal(2, s.Entities.Count);
        Assert.Equal(2, EntityConvert.ToPolylines(s).Count);
        Assert.DoesNotContain(ws.Messages, m => m.Severity == Severity.Error);
    }

    [Fact]
    public void DrawingScriptFunctionIsCallableAndRerunsOnChange()
    {
        var ws = new Workspace();
        ws.Drawing.Script = "double R() => 3;";
        var s = ws.InsertScript("Self.Entities.Add(new CircleEntity { Diameter = R() });");
        Assert.Equal(3, ((CircleEntity)s.Entities[0]).Diameter);
        ws.Drawing.Script = "double R() => 8;";
        ws.RunScripts();
        Assert.Equal(8, ((CircleEntity)s.Entities[0]).Diameter);
    }

    [Fact]
    public void ErrorReportsLineAndKeepsGeometry()
    {
        var ws = new Workspace();
        var s = ws.InsertScript("Self.Entities.Add(new CircleEntity { Diameter = 5 });");
        s.Script = "var a = 1;\nvar b = ;";
        Assert.False(ws.RunScript(s));
        Assert.Single(s.Entities);
        Assert.Contains("line 2", ws.Messages.Last(m => m.Severity == Severity.Error).Text);
    }

    [Fact]
    public void PrintGoesToMessagesAndCopiesTranslate()
    {
        var ws = new Workspace();
        ws.Drawing.AddEntity(new CircleEntity { Diameter = 2 });
        var s = ws.InsertScript("Print(\"n=\" + Doc.AllEntities.Count());\nvar c = Clone(Doc.FindEntity(1)!);\nc.Transform = Matrix4.Translation(18, 0, 0);\nSelf.Entities.Add(c);");
        Assert.Contains(ws.Messages, m => m.Text.Contains("n=1"));
        Assert.Equal(18, s.Entities[0].Extents().Center.X, 1);
    }

    [Fact]
    public void ExplodeBakesChildrenWithTransform()
    {
        var s = new ScriptEntity { Transform = Matrix4.Translation(5, 0, 0) };
        s.Entities.Add(new CircleEntity { Diameter = 2 });
        var parts = EntityConvert.Explode(s);
        Assert.Single(parts);
        Assert.Equal(5, parts[0].Extents().Center.X, 1);
    }

    [Fact]
    public void FileRoundTripKeepsScriptsAndRegenerates()
    {
        var d = new Drawing();
        d.Script = "// shared";
        d.ActiveLayer.Script = "// layer";
        d.AddEntity(new ScriptEntity { Script = "Self.Entities.Add(new CircleEntity { Diameter = 5 });", ExecuteOnUpdate = false });
        var back = DrawingFile.FromJson(DrawingFile.ToJson(d));
        Assert.Equal("// shared", back.Script);
        Assert.Equal("// layer", back.Layers[0].Script);
        var s = Assert.IsType<ScriptEntity>(back.AllEntities.Single());
        Assert.False(s.ExecuteOnUpdate);
        Assert.Empty(s.Entities);
        Assert.True(ScriptRunner.Run(back, s).Ok);
        Assert.Single(s.Entities);
    }

    [Fact]
    public void DisabledScriptingRunsNothing()
    {
        var ws = new Workspace { ScriptingEnabled = false };
        var s = ws.InsertScript(Seven);
        Assert.Empty(s.Entities);
    }
}
