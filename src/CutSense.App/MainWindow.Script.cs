// WHAT: Script commands of the main window (cad-scripting.md): insert a script entity, run the selected
// script entities (F5), run a script file. Print output and errors go to the message window.
// HOW: The work is done by Workspace.RunScript/InsertScript in the Core; the commands are disabled while
// scripting is switched off. Scripts run synchronously on the UI thread.
using CutSense.Core.Model;

namespace CutSense.App;

public partial class MainWindow
{
    private void DefineScriptCommands()
    {
        bool On() => _ws.ScriptingEnabled;
        bool Scripts() => On() && _ws.Selection.OfType<ScriptEntity>().Any();
        Def("script.insert", "Script Object", null, () => { _ws.InsertScript(); Notice("Script inserted."); }, On);
        Def("script.run", "Run Selected Script", "F5", () => { _ws.RunSelectedScripts(); Notice("Script run."); }, Scripts);
        Def("script.runFile", "Run Script File...", null, () => _ = RunScriptFile(), On);
    }

    private async Task RunScriptFile()
    {
        var path = await Dialogs.OpenFile(this, "Run script file", ("C# script", "*.csx"), ("All files", "*"));
        if (path is null) return;
        Notice(_ws.RunScriptFile(path) ? "Script finished." : "Script failed; see the messages.");
    }
}
