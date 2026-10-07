// WHAT: File and output operations of the main window: new, open, save, DXF import/export, the
// unsaved-changes prompt, gcode production and opening the gcode in an editor.
// HOW: Document logic stays in Core (Workspace.Open/Save, DxfReader/Writer, GcodeDestination,
// GcodeProducer.Write); this file only asks for paths and reports failures in the message window.
// Gcode destinations follow Out File Prompt: a chosen path is stored in the Out File of its scope.
using System.Diagnostics;
using CamAll.Core.Io;
using CamAll.Core.Model;
using CamAll.Core.Post;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private static readonly (string, string) NativeFilter = ("CamAll drawings", "*.camall");

    private void Remember(string path)
    {
        _options.AddRecent(path);
        _options.LastFolder = Path.GetDirectoryName(path) ?? "";
    }

    private async Task<bool> ConfirmDiscard()
    {
        if (!_ws.Dirty) return true;
        var choice = await Dialogs.Choose(this, "Unsaved changes", $"Save changes to {(_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name)}?", "Save", "Discard", "Cancel");
        if (choice == 0) return await SaveDrawing(false);
        return choice == 1;
    }

    private async Task NewDrawing()
    {
        if (!await ConfirmDiscard()) return;
        _ws.New(_options.DrawingUnits);
        _view.ResetView();
    }

    private async Task OpenDrawing()
    {
        if (!await ConfirmDiscard()) return;
        var path = await Dialogs.OpenFile(this, "Open", NativeFilter, ("DXF files", "*.dxf"), ("All files", "*"));
        if (path is not null) await OpenPath(path, confirmed: true);
    }

    private async Task OpenPath(string path, bool confirmed = false)
    {
        if (!confirmed && !await ConfirmDiscard()) return;
        try
        {
            if (path.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) ImportDxfFile(path);
            else _ws.Open(path);
            Remember(path);
            _view.ResetView();
            if (_ws.Drawing.Machining.AllMops.Any()) RegenerateNow();
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot open {path}: {e.Message}");
        }
    }

    private async Task<bool> SaveDrawing(bool saveAs)
    {
        var path = saveAs ? null : _ws.FilePath;
        if (path is null)
        {
            var name = (_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name) + ".camall";
            path = await Dialogs.SaveFile(this, "Save", name, _options.LastFolder, NativeFilter);
            if (path is null) return false;
            if (!path.EndsWith(".camall", StringComparison.OrdinalIgnoreCase)) path += ".camall";
        }
        try
        {
            _ws.Save(path);
            Remember(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot save {path}: {e.Message}");
            return false;
        }
    }

    private async Task ImportDxf()
    {
        if (!await ConfirmDiscard()) return;
        var path = await Dialogs.OpenFile(this, "Import DXF", ("DXF files", "*.dxf"));
        if (path is null) return;
        try
        {
            ImportDxfFile(path);
            _view.ResetView();
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot import {path}: {e.Message}");
        }
    }

    private void ImportDxfFile(string path)
    {
        var import = DxfReader.Read(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
        _ws.Adopt(import.Drawing);
        _ws.Log(Severity.Info, $"Imported {path}: {import.Drawing.AllEntities.Count()} entities" + (import.Skipped > 0 ? $", {import.Skipped} skipped" : "") + ".", null, 2);
        if (import.Message.Length > 0) _ws.Log(Severity.Warning, import.Message);
    }

    private async Task ExportDxf()
    {
        var name = (_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name) + ".dxf";
        var path = await Dialogs.SaveFile(this, "Export DXF", name, _options.LastFolder, ("DXF files", "*.dxf"));
        if (path is null) return;
        try
        {
            File.WriteAllText(path, DxfWriter.Write(_ws.Drawing, _options.SplineToPolylineTolerance));
            _ws.Log(Severity.Info, $"Exported {path}.", null, 2);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot export {path}: {e.Message}");
        }
    }

    private async Task ProduceGcode(Part? part, Mop? mop)
    {
        var result = _ws.ProduceGcode(part, mop);
        var target = GcodeDestination.Resolve(_ws, _options, part, mop, _options.LastFolder);
        var path = target.Path;
        if (target.Ask)
        {
            var ext = _options.DefaultGcodeExtension;
            path = await Dialogs.SaveFile(this, "Produce Gcode", target.SuggestedName, target.StartFolder, ("Gcode", "*" + ext), ("All files", "*"));
            if (path is null) return;
            _options.LastFolder = Path.GetDirectoryName(path) ?? "";
            StoreOutFile(part, mop, path);
        }
        try
        {
            GcodeProducer.Write(path!, result.Text, _options.FileBackups);
            _lastGcode = path;
            _ws.Log(Severity.Info, $"Gcode written to {path} ({result.Text.Count(c => c == '\n')} lines).", null, 2);
            if (_ws.DiagnosticLevel < 2) Notice($"Gcode written to {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot write {path}: {e.Message}");
        }
    }

    private string? _lastGcode;

    /// <summary>"The chosen path is stored": into the Part's Out File for Part or MOP scope, else the Machining's.</summary>
    private void StoreOutFile(Part? part, Mop? mop, string path)
    {
        var scopePart = part ?? (mop is null ? null : _ws.Drawing.Machining.Parts.FirstOrDefault(p => p.Mops.Contains(mop)));
        if (part is not null || mop is not null)
        {
            if (scopePart is not null && mop is null) _ws.Set("Out File", () => scopePart.OutFile, v => scopePart.OutFile = v, path);
            return;
        }
        var m = _ws.Drawing.Machining;
        _ws.Set("Out File", () => m.OutFile, v => m.OutFile = v, path);
    }

    private async Task EditGcode()
    {
        var path = _lastGcode ?? GcodeDestination.Resolve(_ws, _options, null, null, _options.LastFolder).Path;
        if (path is null || !File.Exists(path))
        {
            await Dialogs.Info(this, "Edit gcode", "There is no gcode file yet; produce the gcode first (Ctrl+W).");
            return;
        }
        try
        {
            var editor = _options.GcodeEditor.Trim();
            var info = editor.Length > 0
                ? new ProcessStartInfo(editor) { ArgumentList = { path } }
                : OperatingSystem.IsWindows() ? new ProcessStartInfo(path) { UseShellExecute = true }
                : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open") { ArgumentList = { path } };
            Process.Start(info);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _ws.Log(Severity.Error, $"Cannot start the editor: {e.Message}");
        }
    }
}
