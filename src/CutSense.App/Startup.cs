// WHAT: First-start and start-up sequence of the application (config-system.md): finds the system
// folder, creates and fills it, loads the settings and builds the Workspace.
// HOW: The System Path option lives inside the settings file, which lives inside the system folder, so
// the chosen path is also written to a one-line pointer file in the user's application-data folder
// (`CutSense.path`); without the pointer the default {$user}/CutSense is used. A corrupt settings file gives
// defaults and a message in the message window.
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public sealed record AppState(Workspace Workspace, Options Options, string SettingsPath);

public static class Startup
{
    /// <summary>`systemOverride` replaces the pointer file (used by tests and the --system argument).</summary>
    public static AppState Create(string? systemOverride = null)
    {
        var pointer = PointerFile();
        var configured = systemOverride
            ?? (File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : SystemFolder.DefaultPath);
        var folder = new SystemFolder(Path.GetFullPath(SystemFolder.Expand(configured)));
        folder.EnsureCreated();
        var settingsPath = Path.Combine(folder.Root, Options.FileName);
        var options = Options.Load(settingsPath, out var problem);
        var ws = new Workspace(folder);
        Apply(ws, options);
        if (Translations.Load(folder.Root, options.Language) is { } missing) ws.Log(Severity.Warning, missing);
        ws.New(options.DrawingUnits);
        if (problem is not null) ws.Log(Severity.Warning, problem);
        return new AppState(ws, options, settingsPath);
    }

    /// <summary>Copies the options the Workspace uses itself.</summary>
    public static void Apply(Workspace ws, Options options)
    {
        ws.Options = options;
        ws.DiagnosticLevel = options.DiagnosticLevel;
        TextOutline.DefaultFont = options.DefaultFontFamily;
        TextOutline.CurveTolerance = options.TextCurveTolerance;
        ws.Backups = options.FileBackups;
        ws.Undo.Depth = Math.Max(1, options.UndoDepth);
    }

    public static void Save(AppState state)
    {
        state.Workspace.SaveLibraries();
        state.Options.Save(state.SettingsPath, state.Options.FileBackups);
        File.WriteAllText(PointerFile(), state.Options.SystemPath);
    }

    private static string PointerFile() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CutSense.path");
}
