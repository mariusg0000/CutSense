// WHAT: Application plugins (cad-scripting.md, Plugins): the contract a plugin assembly implements and the
// loader that finds plugins in the plugins folder of the system folder.
// HOW: A plugin is a .NET assembly (*.dll) with public classes implementing IPlugin and a parameterless
// constructor. Register runs once at start and adds menu commands that act on the Workspace (document and
// CAD API). A plugin that fails to load or register is reported and skipped; the application goes on.
// Plugin MOP types and importers are not supported.
using System.Reflection;
using CutSense.Core.Session;

namespace CutSense.Core.Plugins;

/// <summary>Implemented by plugin classes; `Register` is called once with the host.</summary>
public interface IPlugin
{
    string Name { get; }
    void Register(IPluginHost host);
}

public interface IPluginHost
{
    Workspace Workspace { get; }

    /// <summary>Adds a menu command under Plugins.</summary>
    void AddCommand(string title, Action run);
}

public sealed record PluginCommand(string Plugin, string Title, Action Run);

public static class PluginLoader
{
    /// <summary>Loads every plugin assembly of `folder`; the problems are returned as messages.</summary>
    public static (List<PluginCommand> Commands, List<string> Problems) Load(string folder, Workspace workspace)
    {
        var commands = new List<PluginCommand>();
        var problems = new List<string>();
        if (!Directory.Exists(folder)) return (commands, problems);
        foreach (var file in Directory.GetFiles(folder, "*.dll").Order())
        {
            try
            {
                var assembly = Assembly.LoadFrom(file);
                foreach (var type in assembly.GetExportedTypes().Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IPlugin).IsAssignableFrom(t)))
                {
                    var plugin = (IPlugin)Activator.CreateInstance(type)!;
                    plugin.Register(new Host(workspace, plugin.Name, commands));
                }
            }
            catch (Exception e)
            {
                problems.Add($"Plugin {Path.GetFileName(file)} not loaded: {(e is TargetInvocationException { InnerException: { } inner } ? inner : e).Message}");
            }
        }
        return (commands, problems);
    }

    private sealed class Host(Workspace workspace, string plugin, List<PluginCommand> commands) : IPluginHost
    {
        public Workspace Workspace => workspace;
        public void AddCommand(string title, Action run) => commands.Add(new PluginCommand(plugin, title, run));
    }
}
