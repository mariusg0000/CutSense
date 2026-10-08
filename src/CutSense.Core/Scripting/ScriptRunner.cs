// WHAT: Runs C# scripts (cad-scripting.md): composes the executed text of a script entity, runs it with
// the CutSense object model as globals and reports its output or its error with the line number.
// HOW: Roslyn scripting, in process. Executed text = header (usings) + drawing Script + layer Script +
// entity script, one part per line block, so an error line is mapped back to the entity script. The
// entity keeps its previous geometry when the script fails. Scripts run synchronously on the caller's
// thread and have full .NET access (no sandbox); Workspace.ScriptingEnabled switches them off.
using CutSense.Core.Model;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace CutSense.Core.Scripting;

/// <summary>Members visible to a script as plain names: Self (the script entity), Doc, Print, Clone.</summary>
public sealed class ScriptGlobals
{
    internal List<string> Output { get; } = new();
    public ScriptEntity? Self { get; init; }
    public Drawing Doc { get; init; } = null!;
    public void Print(object? value) => Output.Add(value?.ToString() ?? "");
    public Entity Clone(Entity e) => EntityTransform.Copy(e);
}

public sealed record ScriptResult(bool Ok, string Error, IReadOnlyList<string> Output);

public static class ScriptRunner
{
    private const string Header =
        "using System; using System.Linq; using System.Collections.Generic; using System.IO; " +
        "using CutSense.Core.Geometry; using CutSense.Core.Model; using CutSense.Core.Io;";

    /// <summary>Text to execute and the 1-based line where `script` starts in it.</summary>
    public static (string Text, int FirstLine) Compose(Drawing drawing, Layer? layer, string script)
    {
        var before = Header + "\n" + drawing.Script + "\n" + (layer?.Script ?? "") + "\n";
        return (before + script, before.Count(c => c == '\n') + 1);
    }

    /// <summary>Runs the script of `entity`; on success its Entities are replaced by the generated ones.</summary>
    public static ScriptResult Run(Drawing drawing, ScriptEntity entity)
    {
        var layer = drawing.Layers.FirstOrDefault(l => l.Entities.Contains(entity));
        var (text, first) = Compose(drawing, layer, entity.Script);
        var fresh = new ScriptEntity();
        var result = Execute(text, first, new ScriptGlobals { Self = fresh, Doc = drawing });
        if (result.Ok)
        {
            entity.Entities.Clear();
            entity.Entities.AddRange(fresh.Entities);
        }
        return result;
    }

    /// <summary>Runs the script text of a file; its entities are not kept (it may change `Doc`).</summary>
    public static ScriptResult RunFile(Drawing drawing, string path) =>
        Execute(Header + "\n" + File.ReadAllText(path), 2, new ScriptGlobals { Self = new ScriptEntity(), Doc = drawing });

    private static ScriptResult Execute(string text, int firstLine, ScriptGlobals globals)
    {
        try
        {
            CSharpScript.EvaluateAsync(text, ScriptOptions.Default.WithImports().WithReferences(typeof(ScriptRunner).Assembly,
                typeof(Enumerable).Assembly, typeof(List<>).Assembly), globals, typeof(ScriptGlobals)).GetAwaiter().GetResult();
            return new ScriptResult(true, "", globals.Output);
        }
        catch (CompilationErrorException ex)
        {
            var d = ex.Diagnostics.First(x => x.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
            var line = d.Location.GetLineSpan().StartLinePosition.Line + 1;
            return new ScriptResult(false, $"Script line {Math.Max(1, line - firstLine + 1)}: {d.GetMessage()}", globals.Output);
        }
        catch (Exception ex)
        {
            return new ScriptResult(false, $"Script error: {ex.Message}", globals.Output);
        }
    }
}
