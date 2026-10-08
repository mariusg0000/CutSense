// WHAT: File and output operations of the main window: new, open, save, DXF import/export, the
// unsaved-changes prompt, gcode production and opening the gcode in an editor.
// HOW: Document logic stays in Core (Workspace.Open/Save, DxfReader/Writer, GcodeDestination,
// GcodeProducer.Write); this file only asks for paths and reports failures in the message window.
// Gcode destinations follow Out File Prompt: a chosen path is stored in the Out File of its scope.
using System.Diagnostics;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Post;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private static readonly (string, string) NativeFilter = ("CutSense drawings", "*.cts");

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
        var path = await Dialogs.OpenFile(this, "Open", NativeFilter, ("DXF files", "*.dxf"), ("STL files", "*.stl"), ("3DS files", "*.3ds"), ("RAW triangles", "*.raw"), ("STEP files", "*.step"), ("STP files", "*.stp"), ("Gcode files", "*.nc"), ("All files", "*"));
        if (path is not null) await OpenPath(path, confirmed: true);
    }

    private async Task OpenPath(string path, bool confirmed = false)
    {
        if (!confirmed && !await ConfirmDiscard()) return;
        try
        {
            if (path.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) ImportDxfFile(path);
            else if (MeshFiles.IsMesh(path)) OpenMesh(path);
            else if (GcodeExtensions.Contains(Path.GetExtension(path).ToLowerInvariant())) OpenGcode(path);
            else _ws.Open(path);
            Remember(path);
            _view.ResetView();
            if (_ws.Drawing.Machining.AllMops.Any()) RegenerateNow();
            if (InOutput) EnterPreviewStage();
        }
        catch (Exception e) when (e is IOException or FileFormatException or FormatException or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot open {path}: {e.Message}");
        }
    }

    private async Task<bool> SaveDrawing(bool saveAs)
    {
        var path = saveAs ? null : _ws.FilePath;
        if (path is null)
        {
            var name = (_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name) + ".cts";
            path = await Dialogs.SaveFile(this, "Save", name, _options.LastFolder, NativeFilter);
            if (path is null) return false;
            if (!path.EndsWith(".cts", StringComparison.OrdinalIgnoreCase)) path += ".cts";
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

    private static readonly HashSet<string> GcodeExtensions = new() { ".nc", ".ngc", ".txt", ".tap", ".gcode" };

    /// <summary>Opening a gcode file starts a new drawing holding one NC File MOP for it.</summary>
    private void OpenGcode(string path)
    {
        _ws.Adopt(new Drawing(Path.GetFileNameWithoutExtension(path)) { Units = _options.DrawingUnits });
        _ws.AddNcFileMop(path);
        _ws.Log(Severity.Info, $"Opened {path} as an NC File MOP.", null, 2);
    }

    private async Task AddNcFile()
    {
        var path = await Dialogs.OpenFile(this, "NC File", ("Gcode files", "*.nc"), ("All files", "*"));
        if (path is null) return;
        var mop = _ws.AddNcFileMop(path);
        _generatedRevision = _ws.ContentRevision;
        _tree.Select(mop, clear: true);
    }

    private void ToolpathToGeometry(Mop mop)
    {
        var n = _ws.ToolpathToGeometry(mop);
        _ws.Log(Severity.Info, n == 0 ? "No feed moves to convert." : $"Toolpath converted to {n} polylines.", mop, 2);
    }

    /// <summary>Opening a mesh file starts a new drawing holding its surfaces.</summary>
    private void OpenMesh(string path)
    {
        var warnings = new List<string>();
        var surfaces = MeshFiles.Read(path, warnings, _options.StepResolution, _options.DrawingUnits == Units.Inch);
        if (surfaces.Count == 0) throw new InvalidOperationException("The file holds no triangles.");
        var drawing = new Drawing(Path.GetFileNameWithoutExtension(path)) { Units = _options.DrawingUnits };
        foreach (var s in surfaces) drawing.AddEntity(s);
        _ws.Adopt(drawing);
        foreach (var w in warnings) _ws.Log(Severity.Warning, w);
        _ws.Log(Severity.Info, $"Opened {path}: {surfaces.Sum(s => s.TriangleCount)} triangles.", null, 2);
    }

    private async Task InsertMesh()
    {
        var path = await Dialogs.OpenFile(this, "Insert surface", ("STL files", "*.stl"), ("3DS files", "*.3ds"), ("RAW and text triangles", "*.raw"), ("STEP files", "*.step"), ("STP files", "*.stp"), ("All files", "*"));
        if (path is null) return;
        try { _ws.Log(Severity.Info, $"Inserted {SurfaceCommands.InsertFromFile(_ws, path, _options.StepResolution)} triangles.", null, 1); }
        catch (Exception e) when (e is IOException or FileFormatException or InvalidOperationException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot insert {path}: {e.Message}");
        }
    }

    /// <summary>Writes the print PDF (options: Print group) to a temporary file and opens it in the system viewer, which prints.</summary>
    private void PrintDrawing()
    {
        var pdf = PrintPdf.Build(_ws.Drawing, _options);
        if (pdf is null) { _ws.Log(Severity.Warning, "Nothing to print."); return; }
        var path = Path.Combine(Path.GetTempPath(), "CutSense-print.pdf");
        try
        {
            File.WriteAllBytes(path, pdf);
            OpenExternal(path, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot print: {e.Message}");
        }
    }

    private async Task ExportStl()
    {
        var name = (_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name) + ".stl";
        var path = await Dialogs.SaveFile(this, "Export STL", name, _options.LastFolder, ("STL files", "*.stl"));
        if (path is null) return;
        try
        {
            MeshFiles.WriteStl(path, SurfaceCommands.Visible(_ws.Drawing));
            _ws.Log(Severity.Info, $"Exported {path}.", null, 2);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot export {path}: {e.Message}");
        }
    }

    private async Task ImportGerber()
    {
        if (!await ConfirmDiscard()) return;
        var paths = await Dialogs.OpenFiles(this, "Import Gerber and drill files", ("Gerber and drill files", "*"));
        if (paths.Count == 0) return;
        try
        {
            var o = _options;
            var import = GerberFiles.Read(paths, new GerberOptions(o.GerberFlatten, o.GerberSubtractLayers, o.GerberUnionLayers, o.GerberUnionTraces));
            _ws.Adopt(import.Drawing);
            _ws.Log(Severity.Info, $"Imported {paths.Count} file(s): {import.Drawing.AllEntities.Count()} entities.", null, 2);
            foreach (var w in import.Warnings.Distinct()) _ws.Log(Severity.Warning, w);
            _view.ResetView();
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
        {
            _ws.Log(Severity.Error, $"Cannot import Gerber files: {e.Message}");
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

    /// <summary>Export (Ctrl+W): writes exactly the preview; from another stage it first switches to Preview & Export.</summary>
    private async Task ExportPreview()
    {
        if (!InOutput) SetWorkspace(Array.FindIndex(Stages, st => st.Id == "ws.output"));
        if (!PreviewCurrent) return;
        await ProduceGcode(null, null);
    }

    private async Task ProduceGcode(Part? part, Mop? mop)
    {
        var result = part is null && mop is null ? _preview!.Result : _ws.ProduceGcode(part, mop);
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
        OpenExternal(path, _options.GcodeEditor);
    }
}
