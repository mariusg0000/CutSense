// WHAT: The edit commands of the main window (cad-editing.md): clipboard, transforms, copies, shape
// operations, polyline edits, measuring and moving the selection with the keyboard.
// HOW: Commands that need clicks start an edit tool in the view (never repeated); commands that need
// numbers ask with small dialogs and then call EditCommands, which makes one undo step per command.
// Input errors are shown in the status bar; geometry errors surface as messages.
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private List<Entity> Sel() => _ws.Selection.ToList();

    private bool HasSel() => _ws.Selection.Count > 0;

    private void DefineEditCommands()
    {
        void Needs(string id, string title, string? key, Action run) => Def(id, title, key, run, HasSel);

        Needs("edit.copy", "Copy", "Ctrl+C", () => _ = CopyToClipboard(cut: false));
        Needs("edit.cut", "Cut", "Ctrl+X", () => _ = CopyToClipboard(cut: true));
        Def("edit.paste", "Paste", "Ctrl+V", () => _ = PasteFromClipboard());

        Needs("tx.move", "Move", "Ctrl+M", () => StartEdit(() => new MoveTool(_ws, Sel())));
        Needs("tx.rotate", "Rotate", "Ctrl+R", () => StartEdit(() => new RotateTool(_ws, Sel()) { SnapAngles = _options.SnapToGrid }));
        Needs("tx.resize", "Resize...", "Ctrl+E", () => _ = EditDialogs.Resize(this, _ws));
        Needs("tx.align", "Align...", "Ctrl+L", () => _ = EditDialogs.Align(this, _ws));
        Needs("tx.mirror", "Mirror", null, () =>
        {
            var targets = Sel();
            StartEdit(() => new PickPointsTool(_ws, "Mirror", new[] { "click the first point of the mirror line", "click the second point" },
                p => EditCommands.Mirror(_ws, targets, p[0], p[1]), constrain: true));
        });
        Needs("tx.array", "Array Copy...", null, () => _ = ArrayCopy());
        Needs("tx.polar", "Polar Array Copy...", null, () =>
        {
            var targets = Sel();
            StartEdit(() => new PickPointsTool(_ws, "Polar array", new[] { "click the centre" }, p => _ = PolarArray(targets, p[0])));
        });
        Needs("tx.centerExtents", "Center (Extents)", null, () => EditCommands.Center(_ws, Sel(), ofPoints: false));
        Needs("tx.centerPoints", "Center (Of Points)", null, () => EditCommands.Center(_ws, Sel(), ofPoints: true));
        Needs("tx.matrix", "Transform Matrix...", null, () => _ = EditMatrix());
        Needs("tx.apply", "Apply Transformations", null, () => EditCommands.ApplyTransformations(_ws, Sel()));

        Needs("sh.explode", "Explode", null, () => EditCommands.Explode(_ws, Sel()));
        Needs("sh.join", "Join...", "Ctrl+J", () => _ = WithNumber("Join", "Join tolerance:", _ws.Tolerance, v => EditCommands.Join(_ws, Sel(), v)));
        Needs("sh.offset", "Offset...", null, () => _ = WithNumber("Offset", "Distance (positive outside, negative inside):", 1, v => EditCommands.Offset(_ws, Sel(), v)));
        Needs("sh.openOffset", "Open Offset...", null, () => _ = WithNumber("Open offset", "Distance:", 1, v => EditCommands.OpenOffset(_ws, Sel(), v)));
        Needs("sh.union", "Union", "Ctrl+U", () => EditCommands.Union(_ws, Sel()));
        Needs("sh.subtract", "Subtract", null, () => EditCommands.Subtract(_ws, Sel()));
        Needs("sh.intersect", "Intersection", null, () => EditCommands.Intersect(_ws, Sel()));
        Needs("sh.trim", "Trim (Click)", null, () =>
        {
            var cutters = Sel();
            StartEdit(() => new TrimTool(_ws, cutters));
        });
        Needs("sh.trimInside", "Trim Inside (Last Selected Cuts)", null, () => TrimByLast(deleteInside: true));
        Needs("sh.trimOutside", "Trim Outside (Last Selected Cuts)", null, () => TrimByLast(deleteInside: false));
        Needs("sh.fillet", "Fillet...", null, () => _ = WithNumber("Fillet", "Radius:", 1, v =>
        {
            if (!EditCommands.Fillet(_ws, Sel(), v)) Notice("No corner between straight segments fits that radius.");
        }));
        Needs("sh.ipoints", "Intersection Points", null, () => EditCommands.IntersectionPoints(_ws, Sel()));
        Needs("sh.break", "Break At Intersections", "Ctrl+B", () => EditCommands.BreakAtIntersections(_ws, Sel()));
        Needs("cv.region", "Convert To Region", "Ctrl+I", () => EditCommands.ToRegion(_ws, Sel()));
        Needs("cv.polylines", "Convert To Polylines", "Ctrl+P", () => EditCommands.ToPolylines(_ws, Sel()));

        Needs("pl.reverse", "Reverse", null, () => EditCommands.Reverse(_ws, Sel()));
        Needs("pl.clean", "Clean", null, () => EditCommands.Clean(_ws, Sel()));
        Needs("pl.breakPoints", "Break At Points", null, () => EditCommands.BreakAtPoints(_ws, Sel()));
        Needs("pl.setStart", "Set Start Point", null, () =>
        {
            var targets = Sel();
            StartEdit(() => new PickPointsTool(_ws, "Set start point", new[] { "click the new start point" }, p => EditCommands.SetStartPoint(_ws, targets, p[0])));
        });
        Needs("pl.arcFit", "Arc Fit...", null, () => _ = WithNumber("Arc fit", "Arc fit tolerance:", _options.ArcFitTolerance, v => EditCommands.ArcFit(_ws, Sel(), v)));
        Needs("pl.removeOverlaps", "Remove Overlaps", null, () => EditCommands.RemoveOverlaps(_ws, Sel()));

        Def("info.measure", "Measure", "M", () => StartEdit(() => new PickPointsTool(_ws, "Measure", new[] { "click the first point", "click the second point" },
            p => EditCommands.Measure(_ws, p[0], p[1]))));
        Def("info.extremas", "Extremas", null, () =>
        {
            var set = HasSel() ? Sel() : _ws.Drawing.AllEntities.ToList();
            Notice(EditCommands.Extremas(_ws, set));
        });
    }

    private void StartEdit(Func<DrawTool> make)
    {
        if (!_view.Camera.IsTopView)
        {
            Notice("This command needs the XY (top) view.");
            return;
        }
        _notice.Text = "";
        _view.StartTool(make, repeat: false);
        _view.Focus();
    }

    private async Task<double?> AskNumber(string title, string prompt, double initial)
    {
        var text = await Dialogs.Ask(this, title, prompt, RowText.Number(initial));
        if (text is null) return null;
        try { return RowText.ParseNumber(text); }
        catch (FormatException)
        {
            Notice($"Not a number: {text}");
            return null;
        }
    }

    private async Task WithNumber(string title, string prompt, double initial, Action<double> run)
    {
        if (await AskNumber(title, prompt, initial) is { } v) run(v);
        _view.Focus();
    }

    private void TrimByLast(bool deleteInside)
    {
        var list = Sel();
        if (list.Count < 2)
        {
            Notice("Select the objects to trim, then the cutting shape last.");
            return;
        }
        EditCommands.Trim(_ws, list.Take(list.Count - 1).ToList(), new[] { list[^1] }, deleteInside);
    }

    private async Task ArrayCopy()
    {
        var targets = Sel();
        if (await AskNumber("Array copy", "Number of copies (not counting the original):", 3) is not { } count) return;
        var text = await Dialogs.Ask(this, "Array copy", "Offset per copy as X,Y[,Z[,scale]]:", "10,0");
        if (text is null) return;
        try
        {
            var parts = text.Split(',').Select(RowText.ParseNumber).ToArray();
            if (parts.Length is < 2 or > 4) throw new FormatException();
            var offset = new Point3(parts[0], parts[1], parts.Length > 2 ? parts[2] : 0);
            EditCommands.ArrayCopy(_ws, targets, (int)count, offset, parts.Length > 3 ? parts[3] : 1);
        }
        catch (FormatException) { Notice($"Not understood: {text}"); }
    }

    private async Task PolarArray(List<Entity> targets, Point3 center)
    {
        if (await AskNumber("Polar array copy", "Number of copies (not counting the original):", 11) is not { } count) return;
        var text = await Dialogs.Ask(this, "Polar array copy", "Angle per copy about X,Y,Z in degrees (Z optional):", "0,0,30");
        if (text is null) return;
        try
        {
            var parts = text.Split(',').Select(RowText.ParseNumber).ToArray();
            if (parts.Length is < 2 or > 3) throw new FormatException();
            EditCommands.PolarArray(_ws, targets, center, (int)count, new Point3(parts[0], parts[1], parts.Length > 2 ? parts[2] : 0));
        }
        catch (FormatException) { Notice($"Not understood: {text}"); }
    }

    private async Task EditMatrix()
    {
        var targets = Sel();
        var start = targets.Count == 1 ? targets[0].Transform : Matrix4.Identity;
        if (await EditDialogs.MatrixEditor(this, start) is not { } m) return;
        var old = targets.Select(e => e.Transform).ToList();
        _ws.Do("Transform", () => targets.ForEach(e => e.Transform = m), () =>
        {
            for (var i = 0; i < targets.Count; i++) targets[i].Transform = old[i];
        });
    }

    private async Task CopyToClipboard(bool cut)
    {
        var text = EditCommands.CopyText(Sel());
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
        if (cut) DeleteSelection();
    }

    private async Task PasteFromClipboard()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        var text = await clipboard.TryGetTextAsync();
        if (string.IsNullOrEmpty(text) || !EditCommands.Paste(_ws, text)) Notice("The clipboard holds no CamAll objects.");
    }

    /// <summary>Shift+arrow moves the selection by the minor grid unit, Shift+Ctrl+arrow by the major one.</summary>
    private bool MoveSelectionByKey(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Shift) || !HasSel()) return false;
        var (dx, dy) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, 1), Key.Down => (0, -1), _ => (0, 0) };
        if (dx == 0 && dy == 0) return false;
        var grid = _options.GridFor(_ws.Drawing.Units);
        var step = e.KeyModifiers.HasFlag(KeyModifiers.Control) ? grid.Major : grid.Minor;
        EditCommands.Move(_ws, Sel(), dx * step, dy * step);
        return true;
    }
}
