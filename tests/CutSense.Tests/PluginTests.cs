// WHAT: Plugin loading contract (cad-scripting.md, Plugins): a plugin assembly in the folder registers
// commands that act on the workspace; a broken assembly is reported and skipped.
// HOW: The test compiles a small plugin with Roslyn into a temp folder.
using CutSense.Core.Plugins;
using CutSense.Core.Session;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CutSense.Tests;

public class PluginTests
{
    private const string Source = @"
using CutSense.Core.Plugins;
using CutSense.Core.Model;
public class Hello : IPlugin
{
    public string Name => ""Hello"";
    public void Register(IPluginHost host) =>
        host.AddCommand(""Add Circle"", () => host.Workspace.Drawing.Layers[0].Entities.Add(new CircleEntity { Diameter = 4 }));
}";

    private static string Folder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cutsense-plugins-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void Compile(string path)
    {
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(IPlugin).Assembly.Location).Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(Path.GetFileNameWithoutExtension(path),
            new[] { CSharpSyntaxTree.ParseText(Source) }, refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.True(compilation.Emit(path).Success);
    }

    [Fact]
    public void PluginCommandActsOnWorkspace()
    {
        var dir = Folder();
        Compile(Path.Combine(dir, "Hello.dll"));
        var ws = new Workspace();
        var (commands, problems) = PluginLoader.Load(dir, ws);
        Assert.Empty(problems);
        var command = Assert.Single(commands);
        Assert.Equal("Add Circle", command.Title);
        command.Run();
        Assert.Single(ws.Drawing.Layers[0].Entities);
    }

    [Fact]
    public void BrokenAssemblyIsReportedAndSkipped()
    {
        var dir = Folder();
        File.WriteAllText(Path.Combine(dir, "Bad.dll"), "not an assembly");
        var (commands, problems) = PluginLoader.Load(dir, new Workspace());
        Assert.Empty(commands);
        Assert.Contains("Bad.dll", Assert.Single(problems));
    }

    [Fact]
    public void MissingFolderLoadsNothing() =>
        Assert.Empty(PluginLoader.Load(Path.Combine(Folder(), "none"), new Workspace()).Commands);
}
