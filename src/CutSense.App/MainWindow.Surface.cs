// WHAT: Surface menu commands of the main window (cad-surface-bitmap.md): Draw - Surface (mesh file, bitmap,
// extrude, extrude solid, fill), Edit - Surface (plane slice, silhouette, invert faces, edge detect, project
// lines) and the Heightmap generator.
// HOW: Parameters come from one text prompt each (comma separated numbers where a command has several); the work
// is done by SurfaceEdit in the Core, one undo step per command. Errors from the Core surface in the notice line.
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private void DefineSurfaceCommands()
    {
        bool Surfaces() => _ws.Selection.OfType<SurfaceEntity>().Any();
        Def("surf.extrude", "Extrude...", null, () => _ = Numbers("Extrude", "Extrusion height, steps:", "10, 30", 2,
            v => $"{SurfaceEdit.Extrude(_ws, Sel(), v[0], (int)v[1])} triangles created."), HasSel);
        Def("surf.extrudeSolid", "Extrude Solid...", null, () => _ = Numbers("Extrude Solid", "Thickness, arc expand tolerance:", "10, 0.01", 2,
            v => $"{SurfaceEdit.ExtrudeSolid(_ws, Sel(), v[0], v[1])} triangles created."), HasSel);
        Def("surf.fill", "Fill...", null, () => _ = Numbers("Fill", "Arc expand tolerance:", "0.01", 1,
            v => $"{SurfaceEdit.Fill(_ws, Sel(), v[0])} triangles created."), HasSel);
        Def("surf.bitmap", "From Bitmap...", null, () => _ = FromBitmap());
        Def("surf.sliceX", "Plane Slice X...", null, () => _ = Slice(0), Surfaces);
        Def("surf.sliceY", "Plane Slice Y...", null, () => _ = Slice(1), Surfaces);
        Def("surf.sliceZ", "Plane Slice Z...", null, () => _ = Slice(2), Surfaces);
        Def("surf.silhouette", "Silhouette...", null, () => _ = Numbers("Silhouette", "Slice interval:", "5", 1,
            v => $"{SurfaceEdit.Silhouette(_ws, Sel(), v[0])} polylines created."), Surfaces);
        Def("surf.invert", "Invert Faces", null, () => Guard(() => $"{SurfaceEdit.InvertFaces(_ws, Sel())} surfaces inverted."), Surfaces);
        Def("surf.edges", "Edge Detect...", null, () => _ = Numbers("Edge Detect", "Sharp edge angle in degrees:", "30", 1,
            v => $"{SurfaceEdit.EdgeDetect(_ws, Sel(), v[0])} lines created."), Surfaces);
        Def("surf.project", "Project Lines to Surface...", null, () => _ = Numbers("Project Lines", "Projection resolution:", "1", 1,
            v => $"{SurfaceEdit.ProjectLines(_ws, Sel(), v[0])} polylines created."), Surfaces);
        Def("tools.heightmap", "Heightmap Generator...", null, () => _ = Heightmap());
    }

    private void Guard(Func<string> run)
    {
        try { Notice(run()); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException or FormatException)
        {
            Notice(e.Message);
        }
    }

    /// <summary>Asks for `count` comma separated numbers (defaults in `initial`) and runs the command with them.</summary>
    private async Task Numbers(string title, string prompt, string initial, int count, Func<double[], string> run)
    {
        var text = await Dialogs.Ask(this, title, prompt, initial);
        _view.Focus();
        if (text is null) return;
        var parts = text.Split(',', StringSplitOptions.TrimEntries);
        double[] values;
        try { values = parts.Select(RowText.ParseNumber).ToArray(); }
        catch (FormatException) { Notice($"Not numbers: {text}"); return; }
        if (values.Length != count) { Notice($"Give {count} number(s): {prompt}"); return; }
        Guard(() => run(values));
    }

    private Task Slice(int axis) => Numbers("Plane Slice " + "XYZ"[axis], "Slice interval:", "5", 1,
        v => $"{SurfaceEdit.PlaneSlice(_ws, Sel(), axis, v[0])} polylines created.");

    private async Task<string?> PickImage(string title) => await Dialogs.OpenFile(this, title,
        ("Images", "*.png"), ("JPEG", "*.jpg"), ("Bitmap", "*.bmp"), ("GIF", "*.gif"), ("TIFF", "*.tif"), ("All files", "*"));

    private async Task InsertBitmap()
    {
        var path = await PickImage("Insert bitmap");
        if (path is null) return;
        Guard(() =>
        {
            var bitmap = _ws.InsertBitmap(path);
            return $"{bitmap.Label} inserted; {bitmap.Vectors().Count} outlines traced.";
        });
    }

    private async Task FromBitmap()
    {
        var path = await PickImage("Surface from bitmap");
        if (path is null) return;
        await Numbers("Surface from Bitmap", "X size, Y size (0 = by aspect), grid step (0 = pixel), Z min, Z max, invert (0/1):", "100, 0, 0, -5, 0, 0", 6,
            v => $"{SurfaceEdit.SurfaceFromBitmap(_ws, path, v[0], v[1], v[2], v[3], v[4], v[5] != 0)} triangles created.");
    }

    private async Task Heightmap()
    {
        var path = await PickImage("Heightmap");
        if (path is null) return;
        await Numbers("Heightmap", "X size, Y size (0 = by aspect), X step, Y step (0 = pixel), Z min, Z max, invert (0/1):", "100, 0, 0, 0.7, -0.5, 0, 0", 7,
            v => $"Engrave MOP {SurfaceEdit.Heightmap(_ws, path, v[0], v[1], v[2], v[3], v[4], v[5], v[6] != 0).Name} created.");
    }
}
