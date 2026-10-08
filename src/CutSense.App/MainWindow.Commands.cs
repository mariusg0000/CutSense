// WHAT: The command table of the main window: every menu, workspace button, search result and
// shortcut action is one entry with a title, an optional key gesture, an enabled test and an optional
// checked state. Also builds the application menu, context menu and handles keyboard input.
// HOW: Menus are built from nested specs of command ids so a command appears once in the table and
// any number of places (application menu, workspace bar, search, context menu). Gestures are unique
// (Def throws on a duplicate) and matched in OnKeyDown, which ignores keys while a text box has
// focus except the workspace and search shortcuts; menu items only display the gesture.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private sealed record Cmd(string Title, KeyGesture? Gesture, Action Run, Func<bool>? Enabled, Func<bool>? Checked);

    /// <summary>Submenu: a title with the ids (or nested submenus, or "-") inside.</summary>
    private sealed record Sub(string Title, params object[] Items);

    private readonly Dictionary<string, Cmd> _cmds = new();

    private void Def(string id, string title, string? gesture, Action run, Func<bool>? enabled = null, Func<bool>? check = null)
    {
        var parsed = ParseGesture(id, gesture);
        if (_shortcuts.TryGetValue(id, out var wanted))
        {
            try
            {
                var user = wanted == "" ? null : KeyGesture.Parse(wanted);
                if (user is not null && _cmds.FirstOrDefault(kv => kv.Key != id && user.Equals(kv.Value.Gesture)) is { Key: { } taken })
                    _ws.Log(Severity.Warning, $"{ShortcutFile.FileName}: {wanted} of '{id}' is already used by '{taken}'; default kept.");
                else parsed = user;
            }
            catch (Exception e) when (e is ArgumentException or FormatException)
            {
                _ws.Log(Severity.Warning, $"{ShortcutFile.FileName}: '{wanted}' of '{id}' is not a key gesture; default kept.");
            }
        }
        _cmds[Icons.Has(id) ? id : throw new InvalidOperationException($"Command '{id}' has no icon.")] = new Cmd(Translations.T(title), parsed, run, () => !Blocked(id) && (enabled?.Invoke() ?? true), check);
    }

    private Dictionary<string, string> _shortcuts = new();

    private KeyGesture? ParseGesture(string id, string? gesture)
    {
        var parsed = gesture is null ? null : KeyGesture.Parse(gesture);
        if (parsed is not null && _cmds.FirstOrDefault(kv => kv.Key != id && parsed.Equals(kv.Value.Gesture)) is { Key: { } other })
            throw new InvalidOperationException($"Shortcut {gesture} of '{id}' is already used by '{other}'.");
        return parsed;
    }

    private void SaveShortcuts()
    {
        if (_ws.System is null) return;
        var path = ShortcutFile.Save(_ws.System.Root, _cmds.Select(kv => KeyValuePair.Create(kv.Key, kv.Value.Gesture?.ToString() ?? "")));
        _ws.Log(Severity.Info, $"Shortcuts written to {path}. Edit it and restart to apply.");
    }

    private void BuildCommands()
    {
        if (_ws.System is not null)
        {
            _shortcuts = ShortcutFile.Load(_ws.System.Root, out var problem);
            if (problem is not null) _ws.Log(Severity.Warning, problem);
        }
        var d = () => _ws.Drawing;
        void Tool(string id, string title, string? key, Func<DrawTool> make) => Def(id, title, key, () => StartDraw(make));

        // File
        Def("file.new", "New", "Ctrl+N", () => _ = NewDrawing());
        Def("file.open", "Open...", "Ctrl+O", () => _ = OpenDrawing());
        Def("file.save", "Save", "Ctrl+S", () => _ = SaveDrawing(false));
        Def("file.saveas", "Save As...", "Ctrl+Shift+S", () => _ = SaveDrawing(true));
        Def("file.importDxf", "Import DXF...", null, () => _ = ImportDxf());
        Def("file.importGerber", "Import Gerber...", null, () => _ = ImportGerber());
        Def("file.exportDxf", "Export DXF...", null, () => _ = ExportDxf());
        Def("file.exportStl", "Export STL...", null, () => _ = ExportStl(), () => SurfaceCommands.Visible(_ws.Drawing).Count > 0);
        Def("surf.mesh", "From Mesh File...", null, () => _ = InsertMesh());
        Def("file.print", "Print...", "Ctrl+Shift+P", PrintDrawing);
        Def("file.exit", "Exit", "Ctrl+Q", Close);

        // View
        Def("view.fit", "Zoom To Fit", null, _view.ZoomFit);
        Def("view.reset", "Reset", "Home", _view.ResetView);
        Def("view.actual", "Zoom Actual Size", null, _view.ActualSize);
        Def("view.zoomin", "Zoom In", "PageDown", () => _view.Zoom(1.25));
        Def("view.zoomout", "Zoom Out", "PageUp", () => _view.Zoom(0.8));
        Def("view.toolpaths", "Show Toolpaths", null, () => Toggle(() => d().ShowToolpaths, v => d().ShowToolpaths = v), null, () => d().ShowToolpaths);
        Def("view.cutwidths", "Show Cut Widths", null, () => Toggle(() => d().ShowCutWidths, v => d().ShowCutWidths = v), null, () => d().ShowCutWidths);
        Def("view.stock", "Show Stock", null, () => Toggle(() => d().ShowStock, v => d().ShowStock = v), null, () => d().ShowStock);
        Def("view.rapids", "Show Rapids", null, () => Toggle(() => d().ShowRapids, v => d().ShowRapids = v), null, () => d().ShowRapids);
        Def("view.grid", "Show Grid", null, () => { _options.ShowGrid = !_options.ShowGrid; _view.MarkDirty(); }, null, () => _options.ShowGrid);
        Def("view.axis", "Show Axis", null, () => { _view.ShowAxis = !_view.ShowAxis; _view.MarkDirty(); }, null, () => _view.ShowAxis);
        Def("view.snapGrid", "Snap to Grid", "Ctrl+G", () => _options.SnapToGrid = !_options.SnapToGrid, null, () => _options.SnapToGrid);
        Def("view.snapObject", "Snap to Object", null, () => _options.SnapToPoints = !_options.SnapToPoints, null, () => _options.SnapToPoints);
        Def("view.xy", "XY Plane", null, () => _view.SetPlane(ViewPlane.XY));
        Def("view.xz", "XZ Plane", null, () => _view.SetPlane(ViewPlane.XZ));
        Def("view.yz", "YZ Plane", null, () => _view.SetPlane(ViewPlane.YZ));
        Def("view.perspective", "Perspective", null, () =>
        {
            _options.ViewProjectionMode = _options.ViewProjectionMode == ProjectionMode.Perspective ? ProjectionMode.Orthographic : ProjectionMode.Perspective;
            _view.ApplyProjection();
        }, null, () => _options.ViewProjectionMode == ProjectionMode.Perspective);
        Def("view.freeView", "Free View", "F", () => { _view.FreeView = !_view.FreeView; _view.Cursor = new Cursor(_view.FreeView ? StandardCursorType.SizeAll : StandardCursorType.Arrow); }, null, () => _view.FreeView);
        Def("view.filter", "Toolpath View Filter...", "Ctrl+F", () => _ = ToolpathFilterDialog());

        // Edit
        Def("edit.undo", "Undo", "Ctrl+Z", _ws.UndoLast, () => _ws.Undo.CanUndo);
        Def("edit.redo", "Redo", "Ctrl+Y", _ws.RedoLast, () => _ws.Undo.CanRedo);
        Def("edit.delete", "Delete", "Delete", DeleteSelection, () => _ws.Selection.Count > 0 || _tree.SelectedObjects.Any(o => o is Layer or Part or Mop));
        Def("edit.selectAll", "Select All", "Ctrl+A", () => _ws.SelectAll());
        Def("edit.selectAllLayer", "Select All On Layer", "Ctrl+Shift+A", () => _ws.SelectAll(activeLayerOnly: true));
        Def("edit.toggleVisible", "Hide/Show Selected", "Space", ToggleVisibility);
        Def("mach.toggleEnabled", "Include/Exclude in Machining", null, ToggleMachining);

        DefineShellCommands();
        DefineEditCommands();
        DefineTreeCommands();

        // Draw
        Tool("draw.polyline", "Polyline", "P", () => new PolylineTool(_ws));
        Tool("draw.circle", "Circle", "C", () => new CircleTool(_ws));
        Tool("draw.points", "Points", "D", () => new PointListTool(_ws));
        Tool("draw.rectangle", "Rectangle", "R", () => new RectangleTool(_ws));
        Tool("draw.text", "Text", "T", () => new TextTool(_ws, RequestText));
        Tool("draw.arc", "Arc", "A", () => new ArcTool(_ws));
        Tool("draw.spline", "Spline", null, () => new SplineTool(_ws));
        Tool("draw.line", "Line", null, () => new LineTool(_ws));
        Def("draw.bitmap", "Bitmap...", null, () => _ = InsertBitmap());
        Tool("draw.ellipse", "Ellipse", null, () => new EllipseTool(_ws));
        Def("tool.select", "Select", null, () => _view.EndTool(), null, () => _view.Tool is null);

        // Machining
        foreach (var type in Enum.GetValues<MopType>())
        {
            var t = type;
            Def("mop." + t, t switch { MopType.VCarve => "V-Carve", MopType.Profile3D => "3D Profile", MopType.NcFile => "NC File...", MopType.Lathe => "Lathe (experimental)", _ => t.ToString() }, null,
                t == MopType.NcFile ? () => _ = AddNcFile() : () => AddMop(t));
        }
        DefineSurfaceCommands();
        DefineScriptCommands();
        DefinePluginCommands();
        Def("mach.generate", "Generate Toolpaths", "Ctrl+T", () => { RegenerateNow(); _ws.Log(Severity.Info, "Toolpaths generated.", null, 2); });
        Def("mach.setup", "Setup", null, () => _tree.Select(_ws.Drawing.Machining, clear: true));
        Def("mach.produce", "Export G-code...", "Ctrl+W", () => _ = ExportPreview(), () => !InOutput || PreviewCurrent);
        DefinePreviewCommands();
        DefineSimulatorCommands();
        Def("mach.editGcode", "Open G-code in Editor", null, () => _ = EditGcode());

        // Tools / Help
        DefineToolsCommands();
        Def("tools.shortcuts", "Save Shortcuts File", null, SaveShortcuts);
        Def("tools.clearMessages", "Clear Messages", null, ClearMessages);
        Def("help.about", "About", null, () => _ = Dialogs.Info(this, "About CutSense", "CutSense\nA CAD/CAM application that turns 2D/3D geometry into CNC gcode."));
    }

    // ------------------------------------------------------------------ menu

    /// <summary>Application menu (ui-stages.md 6.8): file, edit, view, tools and help; the commands of a stage are on its stage bar and in the search.</summary>
    private IEnumerable<object> AppMenuSpec()
    {
        foreach (var id in new[] { "file.new", "file.open", "file.save", "file.saveas" }) yield return id;
        yield return new Sub("Recent Files");
        yield return "-";
        yield return new Sub("Import", "file.importDxf", "file.importGerber", "surf.mesh", "surf.bitmap");
        yield return new Sub("Export", "file.exportDxf", "file.exportStl");
        yield return "file.print";
        yield return "-";
        yield return new Sub("Edit", "edit.undo", "edit.redo", "-", "edit.cut", "edit.copy", "edit.paste", "edit.pasteFormat", "edit.delete", "edit.rename", "-",
            "edit.selectAll", "edit.selectAllLayer", "edit.toggleVisible", "mach.toggleEnabled", "-", "edit.group", "edit.ungroup");
        yield return new Sub("View", "view.fit", "view.reset", "view.actual", "view.zoomin", "view.zoomout", "-",
            "view.toolpaths", "view.cutwidths", "view.stock", "view.rapids", "view.grid", "view.axis", "-",
            "view.snapGrid", "view.snapObject", "view.perspective", "view.freeView", "-", "view.xy", "view.xz", "view.yz", "-", "view.filter", "-",
            "panel.project", "panel.properties", "panel.messages");
        yield return new Sub("Tools", "tools.options", "tools.libraries", "tools.heightmap", "-", "tools.reloadPosts", "tools.browse", "tools.save", "tools.saveOnExit", "tools.clearMessages");
        if (_pluginIds.Count > 0) yield return new Sub("Plugins", _pluginIds.Cast<object>().ToArray());
        yield return new Sub("Help", "help.about");
        yield return "-";
        yield return "file.exit";
    }

    private readonly Dictionary<MenuItem, string> _menuIds = new();

    private MenuItem ToMenuItem(Sub sub)
    {
        var item = new MenuItem { Header = Translations.T(sub.Title) };
        item.SubmenuOpened += (_, _) => RefreshMenu(item.Items);
        foreach (var entry in sub.Items)
        {
            switch (entry)
            {
                case "-": item.Items.Add(new Separator()); break;
                case string id: item.Items.Add(CommandItem(id)); break;
                case Sub nested: item.Items.Add(ToMenuItem(nested)); break;
            }
        }
        return item;
    }

    private MenuItem CommandItem(string id)
    {
        var cmd = _cmds[id];
        var item = new MenuItem { Header = cmd.Title, InputGesture = cmd.Gesture, Icon = Icons.Of(id) };
        if (cmd.Checked is not null) item.ToggleType = MenuItemToggleType.CheckBox;
        item.Click += (_, _) => Run(id);
        _menuIds[item] = id;
        return item;
    }

    /// <summary>Machining and Preview & Export lock the CAD geometry and undo only their own steps.</summary>
    private bool CadLocked => Stages[_workspace].Id is "ws.machining" or "ws.output";

    private static readonly string[] CadEditIds = { "edit.cut", "edit.paste", "edit.pasteFormat", "edit.group", "edit.ungroup" };

    private bool Blocked(string id)
    {
        if (!CadLocked) return false;
        if (id == "edit.undo") return _ws.Undo.NextUndoScope != Stages[_workspace].Id;
        if (id == "edit.redo") return _ws.Undo.NextRedoScope != Stages[_workspace].Id;
        return WorkspaceOf(id) == "ws.design" || CadEditIds.Contains(id);
    }

    private void Run(string id)
    {
        var cmd = _cmds[id];
        if (Blocked(id)) { Notice("Geometry locked · edit it in Design"); return; }
        if (cmd.Enabled is { } enabled && !enabled()) return;
        RememberRecent(id);
        try { cmd.Run(); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException or FormatException)
        {
            _ws.Log(Severity.Error, e.Message);
        }
        _view.MarkDirty();
        UpdateStatus();
    }

    /// <summary>Updates enabled/checked state of menu items and fills the recent files list.</summary>
    /// <summary>Refreshes enabled/checked state of command items, recursively; a submenu whose commands are all disabled is disabled too.</summary>
    private void RefreshMenu(IEnumerable<object?> items)
    {
        foreach (var item in items.OfType<MenuItem>())
        {
            if (item.Header as string == "Recent Files") FillRecent(item);
            if (_menuIds.TryGetValue(item, out var id))
            {
                var cmd = _cmds[id];
                item.IsEnabled = cmd.Enabled?.Invoke() ?? true;
                if (cmd.Checked is not null) item.IsChecked = cmd.Checked();
            }
            else if (item.Items.Count > 0 && item.Header as string != "Recent Files")
            {
                RefreshMenu(item.Items);
                item.IsEnabled = item.Items.OfType<MenuItem>().Any(i => i.IsEnabled);
            }
        }
    }

    private void FillRecent(MenuItem parent)
    {
        parent.Items.Clear();
        foreach (var path in _options.RecentFiles)
        {
            var p = path;
            var item = new MenuItem { Header = p };
            item.Click += (_, _) => _ = OpenPath(p);
            parent.Items.Add(item);
        }
        parent.IsEnabled = parent.Items.Count > 0;
    }

    private void ShowContextMenu(Point at)
    {
        var menu = new ContextMenu();
        foreach (var entry in ContextEntries())
        {
            switch (entry)
            {
                case "-": menu.Items.Add(new Separator()); break;
                case string id: menu.Items.Add(CommandItem(id)); break;
                case Sub sub: menu.Items.Add(ToMenuItem(sub)); break;
            }
        }
        menu.Opening += (_, _) => RefreshMenu(menu.Items);
        menu.Open(_view);
    }

    /// <summary>The view's context menu of the current stage; its submenus are those of the stage bar.</summary>
    private IEnumerable<object> ContextEntries()
    {
        var view = new Sub("View", "view.fit", "view.reset", "view.xy", "view.xz", "view.yz", "view.perspective");
        var stage = Stages[_workspace];
        Sub Of(string title) => stage.Left.OfType<Sub>().First(x => x.Title == title);
        switch (stage.Id)
        {
            case "ws.design":
                return new object[] { "edit.undo", "edit.redo", "-", "edit.delete", "edit.selectAll", "edit.selectAllLayer", "-", Of("Draw"), Of("Modify"), Of("Transform"), Of("Combine"), "-", view };
            case "ws.machining":
                return new object[] { "edit.undo", "edit.redo", "-", Of("Operation"), Of("Holding Tabs"), "mach.generate", "-", "edit.selectAll", "-", view };
            default:
                return new object[] { "out.toolpaths", "sim.open", "out.gcode", "-", "out.update", "mach.produce", "-", view };
        }
    }

    // ------------------------------------------------------------------ actions

    private void Toggle(Func<bool> get, Action<bool> set)
    {
        set(!get());
        _view.MarkDirty();
        _ws.TouchView();
    }

    private void StartDraw(Func<DrawTool> make)
    {
        if (!_view.Camera.IsTopView)
        {
            Notice("Drawing needs the XY (top) view.");
            return;
        }
        _notice.Text = "";
        _view.StartTool(make);
        _view.Focus();
    }

    private void RequestText(Point3 at) => _ = AskText(at);

    private async Task AskText(Point3 at)
    {
        var text = await Dialogs.Ask(this, "Text", "Text:", "", multiline: true);
        if (text is not null && _view.Tool is TextTool tool) tool.Place(at, text);
        _view.Focus();
    }

    private async void EditEntity(Entity e)
    {
        if (CadLocked || e is not TextEntity t) return;
        var text = await Dialogs.Ask(this, "Text", "Text:", t.Text, multiline: true);
        if (text is not null && text != t.Text) _ws.Set("Text", () => t.Text, v => t.Text = v, text);
    }

    private void DeleteSelection()
    {
        var nodes = _tree.SelectedObjects.ToList();
        if (CadLocked)
        {
            nodes = nodes.Where(o => o is Mop or Part).ToList();
            if (nodes.Count > 0) _ws.DeleteNodes(nodes);
            else Notice("Geometry locked · edit it in Design");
            return;
        }
        if (nodes.Any(o => o is Mop or Part or Layer) && _ws.Selection.Count == 0)
        {
            _ws.DeleteNodes(nodes);
            return;
        }
        _ws.DeleteEntities(_ws.Selection.ToList());
        _ws.Select(Array.Empty<Entity>());
    }

    private void ToggleVisibility()
    {
        var nodes = _tree.SelectedObjects.ToList();
        if (nodes.Count == 0) return;
        _ws.ToggleVisible(nodes);
    }

    private void ToggleMachining()
    {
        var nodes = _tree.SelectedObjects.ToList();
        if (nodes.Count > 0) _ws.ToggleEnabled(nodes);
    }

    private void AddMop(MopType type)
    {
        var sources = _ws.Selection.ToList();
        if (sources.Count == 0)
        {
            Notice("Select drawing objects first.");
            return;
        }
        var mop = _ws.AddMop(type, sources);
        _regenerating = true;
        try { _ws.GenerateToolpaths(mop); }
        finally { _regenerating = false; }
        _generatedRevision = _ws.ContentRevision;
        _tree.Select(mop, clear: true);
    }

    private async Task ToolpathFilterDialog()
    {
        var count = _ws.Drawing.Machining.Parts.SelectMany(p => p.Mops).Count(m => _ws.Toolpaths.ContainsKey(m));
        var text = await Dialogs.Ask(this, "Toolpath View Filter",
            $"Show toolpaths up to this index in execution order (1 to {count}); blank shows all:", _view.Filter is { } f && f.MaxIndex != int.MaxValue ? f.MaxIndex.ToString() : "");
        if (text is null) return;
        _view.Filter = int.TryParse(text, out var n) && n > 0 ? new ToolpathFilter { MaxIndex = n } : null;
        _view.MarkDirty();
    }

    // ------------------------------------------------------------------ keyboard

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox)
        {
            // Only the stage and search shortcuts work while typing.
            var global = _cmds.FirstOrDefault(kv => (kv.Key.StartsWith("ws.") || kv.Key == "search.open") && kv.Value.Gesture is { } g && g.Matches(e));
            if (global.Key is null) return;
            Run(global.Key);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            _view.Escape();
            e.Handled = true;
            return;
        }
        if (_view.Tool is not null)
        {
            _view.Tool.Shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (e.Key == Key.Enter) { _view.ToolKey("Enter"); e.Handled = true; return; }
            if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.None && _view.Tool is PolylineTool) { _view.ToolKey("C"); e.Handled = true; return; }
            if (e.Key is Key.X or Key.Y or Key.Z && e.KeyModifiers == KeyModifiers.None && _view.Tool is RotateTool) { _view.ToolType(e.Key.ToString()); e.Handled = true; return; }
        }
        // Plain letter and Space shortcuts belong to the drawing view only.
        foreach (var (id, cmd) in _cmds)
        {
            if (cmd.Gesture is not { } g || !g.Matches(e)) continue;
            var plain = g.KeyModifiers == KeyModifiers.None && (g.Key is >= Key.A and <= Key.Z or Key.Space);
            if (plain && !_view.IsFocused) continue;
            Run(id);
            e.Handled = true;
            return;
        }
        if (_view.IsFocused && _view.Tool is null && MoveSelectionByKey(e))
        {
            e.Handled = true;
            return;
        }
        if (_view.IsFocused)
        {
            var step = 40;
            switch (e.Key)
            {
                case Key.Left: _view.PanBy(step, 0); e.Handled = true; break;
                case Key.Right: _view.PanBy(-step, 0); e.Handled = true; break;
                case Key.Up: _view.PanBy(0, step); e.Handled = true; break;
                case Key.Down: _view.PanBy(0, -step); e.Handled = true; break;
                case Key.Add or Key.OemPlus: _view.Zoom(1.25); e.Handled = true; break;
                case Key.Subtract or Key.OemMinus: _view.Zoom(0.8); e.Handled = true; break;
            }
        }
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_view.Tool is null || string.IsNullOrEmpty(e.Text)) return;
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;
        if (e.Text.Length == 1 && "0123456789-+@.,".Contains(e.Text[0]))
        {
            _promptBox.Focus();
            _promptBox.Text = e.Text;
            _promptBox.CaretIndex = _promptBox.Text.Length;
            e.Handled = true;
        }
    }

    /// <summary>Pushes changed options to the Workspace and the view.</summary>
    private void ApplyOptions()
    {
        Startup.Apply(_ws, _options);
        ThemeService.Apply(Application.Current!, _options);
        _view.ApplyProjection();
        _view.MarkDirty();
        UpdateStatus();
    }
}
