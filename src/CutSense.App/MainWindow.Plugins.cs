// WHAT: Plugin commands of the main window (cad-scripting.md, Plugins): loads the plugins of the system
// folder at start and shows their commands in the Plugins group of the Output workspace and in the
// Ctrl+K search. Load problems go to the message window.
// HOW: Each plugin command becomes a "plugin.N" command; they share one icon. A failing command is
// reported and does not stop the application.
using CutSense.Core.Plugins;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private readonly List<string> _pluginIds = new();

    private void DefinePluginCommands()
    {
        if (_ws.System is null) return;
        var (commands, problems) = PluginLoader.Load(Path.Combine(_ws.System.Root, "plugins"), _ws);
        foreach (var problem in problems) _ws.Log(Severity.Warning, problem);
        foreach (var c in commands)
        {
            var id = $"plugin.{_pluginIds.Count}";
            _pluginIds.Add(id);
            Def(id, c.Title, null, () =>
            {
                try { c.Run(); }
                catch (Exception e) { _ws.Log(Severity.Error, $"Plugin {c.Plugin}: {c.Title}: {e.Message}"); }
            });
        }
    }
}
