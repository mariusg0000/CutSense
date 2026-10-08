// WHAT: The command table of the main window: every menu, toolbar and shortcut action is one entry
// with a title, an optional key gesture, an enabled test and an optional checked state. Also builds
// the menu bar, toolbar, context menu and handles keyboard input for the drawing view.
// HOW: Menus are built from nested specs of command ids so a command appears once in the table and
// any number of places (menu, toolbar, context menu). Gestures are matched in OnKeyDown, which
// ignores keys while a text box has focus; menu items only display the gesture.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private sealed record Cmd(string Title, KeyGesture? Gesture, Action Run, Func<bool>? Enabled, Func<bool>? Checked);

    /// <summary>Submenu: a title with the ids (or nested submenus, or "-") inside.</summary>
    private sealed record Sub(string Title, params object[] Items);

    private readonly Dictionary<string, Cmd> _cmds = new();
    private readonly List<(ToggleButton Button, string ToolName)> _toolButtons = new();

    private void Def(string id, string title, string? gesture, Action run, Func<bool>? enabled = null, Func<bool>? check = null) =>
        _cmds[Icons.Has(id) ? id : throw new InvalidOperationException($"Command '{id}' has no icon.")] = new Cmd(title, gesture is null ? null : KeyGesture.Parse(gesture), run, enabled, check);

    private void BuildCommands()
    {
        var d = () => _ws.Drawing;
        void Tool(string id, string title, string? key, Func<DrawTool> make) => Def(id, title, key, () => StartDraw(make));

        // File
        Def("file.new", "New", null, () => _ = NewDrawing());
        Def("file.open", "Open...", "Ctrl+O", () => _ = OpenDrawing());
        Def("file.save", "Save", "Ctrl+S", () => _ = SaveDrawing(false));
        Def("file.saveas", "Save As...", "Ctrl+Shift+S", () => _ = SaveDrawing(true));
        Def("file.importDxf", "Import DXF...", null, () => _ = ImportDxf());
        Def("file.exportDxf", "Export DXF...", null, () => _ = ExportDxf());
        Def("file.exportStl", "Export STL...", null, () => _ = ExportStl(), () => SurfaceCommands.Visible(_ws.Drawing).Count > 0);
        Def("surf.mesh", "From Mesh File...", null, () => _ = InsertMesh());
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
        Def("view.filter", "Toolpath View Filter...", "Ctrl+F", () => _ = ToolpathFilterDialog());

        // Edit
        Def("edit.undo", "Undo", "Ctrl+Z", _ws.UndoLast, () => _ws.Undo.CanUndo);
        Def("edit.redo", "Redo", "Ctrl+Y", _ws.RedoLast, () => _ws.Undo.CanRedo);
        Def("edit.delete", "Delete", "Delete", DeleteSelection, () => _ws.Selection.Count > 0 || _tree.SelectedObjects.Any(o => o is Layer or Part or Mop));
        Def("edit.selectAll", "Select All", "Ctrl+A", () => _ws.SelectAll());
        Def("edit.selectAllLayer", "Select All On Layer", "Ctrl+Shift+A", () => _ws.SelectAll(activeLayerOnly: true));
        Def("edit.toggleVisible", "Hide/Show Selected", "Space", ToggleVisibility);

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
        Tool("draw.ellipse", "Ellipse", null, () => new EllipseTool(_ws));
        Def("draw.repeat", "Repeat Commands", null, () => _options.RepeatCommands = !_options.RepeatCommands, null, () => _options.RepeatCommands);

        // Machining
        foreach (var type in Enum.GetValues<MopType>())
        {
            var t = type;
            Def("mop." + t, t switch { MopType.VCarve => "V-Carve", MopType.Profile3D => "3D Profile", _ => t.ToString() }, null, () => AddMop(t));
        }
        DefineSurfaceCommands();
        Def("mach.generate", "Generate Toolpaths", "Ctrl+T", () => { RegenerateNow(); _ws.Log(Severity.Info, "Toolpaths generated.", null, 2); });
        Def("mach.produce", "Produce Gcode", "Ctrl+W", () => _ = ProduceGcode(null, null));
        Def("mach.editGcode", "Edit Gcode", null, () => _ = EditGcode());

        // Tools / Help
        DefineToolsCommands();
        Def("tools.clearMessages", "Clear Messages", null, ClearMessages);
        Def("help.about", "About", null, () => _ = Dialogs.Info(this, "About CamAll", "CamAll\nA CAD/CAM application that turns 2D/3D geometry into CNC gcode."));
    }

    // ------------------------------------------------------------------ menu

    private Menu BuildMenu()
    {
        var menu = new Menu();
        foreach (var top in MenuSpec())
        {
            var item = ToMenuItem(top);
            item.SubmenuOpened += (_, _) => RefreshMenu(item);
            menu.Items.Add(item);
        }
        return menu;
    }

    private IEnumerable<Sub> MenuSpec()
    {
        yield return new Sub("_File", "file.new", "file.open", "file.save", "file.saveas", "-", "file.importDxf", "file.exportDxf", "file.exportStl", "-", new Sub("Recent Files"), "-", "file.exit");
        yield return new Sub("_View", "view.fit", "view.reset", "view.actual", "view.zoomin", "view.zoomout", "-",
            "view.toolpaths", "view.cutwidths", "view.stock", "view.rapids", "view.grid", "view.axis", "-",
            "view.snapGrid", "view.snapObject", "view.perspective", "-", "view.xy", "view.xz", "view.yz", "-", "view.filter");
        yield return new Sub("_Edit", "edit.undo", "edit.redo", "-", "edit.cut", "edit.copy", "edit.paste", "edit.pasteFormat", "edit.delete", "edit.rename", "-",
            "edit.selectAll", "edit.selectAllLayer", "edit.toggleVisible", "-",
            new Sub("Transform", "tx.move", "tx.rotate", "tx.resize", "tx.align", "tx.mirror", "tx.array", "tx.polar", "-",
                "tx.centerExtents", "tx.centerPoints", "-", "tx.matrix", "tx.apply"),
            new Sub("Shape", "sh.explode", "sh.join", "sh.offset", "sh.openOffset", "-", "sh.union", "sh.subtract", "sh.intersect", "-",
                "sh.trim", "sh.trimInside", "sh.trimOutside", "sh.fillet", "-", "sh.ipoints", "sh.break"),
            new Sub("Convert", "cv.region", "cv.polylines"),
            new Sub("Surface", "surf.sliceX", "surf.sliceY", "surf.sliceZ", "surf.silhouette", "-", "surf.invert", "surf.edges", "surf.project"),
            new Sub("Polyline", "pl.reverse", "pl.clean", "pl.breakPoints", "pl.setStart", "pl.arcFit", "pl.removeOverlaps"),
            "-", "info.measure");
        yield return new Sub("_Draw", "draw.polyline", "draw.circle", "draw.points", "draw.rectangle", "draw.text", "draw.arc", "draw.spline", "draw.line", "draw.ellipse", "-",
            new Sub("Surface", "surf.mesh", "surf.bitmap", "-", "surf.extrude", "surf.extrudeSolid", "surf.fill"), new Sub("Point List", "pt.divide", "pt.step", "pt.fill", "pt.offsetFill", "pt.centers", "pt.extents"), "-", "draw.repeat");
        yield return new Sub("_Machining", "mop.Profile", "mop.Pocket", "mop.Drill", "mop.Engrave", "mop.VCarve", "mop.Profile3D", "-", "mach.generate", "mach.produce", "mach.editGcode", "-",
            new Sub("Holding Tabs", "tab.auto", "tab.add", "tab.remove", "tab.clear"));
        yield return new Sub("_Tools", "tools.save", "tools.saveOnExit", "tools.browse", "tools.options", "tools.heightmap", "-", "tools.clearMessages", "info.extremas", "info.measure", "tools.reloadPosts");
        yield return new Sub("_Help", "help.about");
    }

    private readonly Dictionary<MenuItem, string> _menuIds = new();

    private MenuItem ToMenuItem(Sub sub)
    {
        var item = new MenuItem { Header = sub.Title };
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

    private void Run(string id)
    {
        var cmd = _cmds[id];
        if (cmd.Enabled is { } enabled && !enabled()) return;
        try { cmd.Run(); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException or FormatException)
        {
            _ws.Log(Severity.Error, e.Message);
        }
        _view.MarkDirty();
        UpdateStatus();
    }

    /// <summary>Updates enabled/checked state of the items under `parent` and fills the recent files list.</summary>
    private void RefreshMenu(MenuItem parent)
    {
        foreach (var item in parent.Items.OfType<MenuItem>())
        {
            if (item.Header as string == "Recent Files") FillRecent(item);
            if (_menuIds.TryGetValue(item, out var id))
            {
                var cmd = _cmds[id];
                item.IsEnabled = cmd.Enabled?.Invoke() ?? true;
                if (cmd.Checked is not null) item.IsChecked = cmd.Checked();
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
        foreach (var entry in new object[]
                 {
                     "edit.undo", "edit.redo", "-", "edit.delete", "edit.selectAll", "edit.selectAllLayer", "-",
                     new Sub("Draw", "draw.polyline", "draw.circle", "draw.points", "draw.rectangle", "draw.text", "draw.arc", "draw.spline", "draw.line", "draw.ellipse"),
                     new Sub("Machining", "mop.Profile", "mop.Pocket", "mop.Drill", "mop.Engrave", "mop.VCarve", "mop.Profile3D", "-", "mach.generate", "mach.produce"),
                     new Sub("Holding Tabs", "tab.auto", "tab.add", "tab.remove", "tab.clear"),
                     new Sub("View", "view.fit", "view.reset", "view.xy", "view.xz", "view.yz"),
                 })
        {
            switch (entry)
            {
                case "-": menu.Items.Add(new Separator()); break;
                case string id: menu.Items.Add(CommandItem(id)); break;
                case Sub sub: menu.Items.Add(ToMenuItem(sub)); break;
            }
        }
        menu.Opening += (_, _) =>
        {
            foreach (var item in menu.Items.OfType<MenuItem>().Where(i => _menuIds.ContainsKey(i)))
                item.IsEnabled = _cmds[_menuIds[item]].Enabled?.Invoke() ?? true;
        };
        menu.Open(_view);
    }

    // ------------------------------------------------------------------ toolbar

    private Control BuildToolbar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Margin = new Thickness(4) };

        void Btn(string id, string label)
        {
            var b = new Button { Content = label, Padding = new Thickness(6, 2) };
            ToolTip.SetTip(b, _cmds[id].Title + (_cmds[id].Gesture is { } g ? $" ({g})" : ""));
            b.Click += (_, _) => Run(id);
            bar.Children.Add(b);
        }

        void ToolBtn(string id, string label)
        {
            var b = new ToggleButton { Content = label, Padding = new Thickness(6, 2) };
            ToolTip.SetTip(b, _cmds[id].Title + (_cmds[id].Gesture is { } g ? $" ({g})" : ""));
            b.Click += (_, _) =>
            {
                Run(id);
                UpdateStatus();
            };
            bar.Children.Add(b);
            _toolButtons.Add((b, _cmds[id].Title));
        }

        void Sep() => bar.Children.Add(new Border { Width = 1, Margin = new Thickness(4, 2) }.Use(Border.BackgroundProperty, "Divider"));

        Btn("file.new", "New");
        Btn("file.open", "Open");
        Btn("file.save", "Save");
        Sep();
        var units = new ComboBox { ItemsSource = new[] { "mm", "inch" }, SelectedIndex = 0, MinWidth = 70 };
        ToolTip.SetTip(units, "Drawing units");
        units.SelectionChanged += (_, _) =>
        {
            var want = units.SelectedIndex == 1 ? Units.Inch : Units.Mm;
            if (_ws.Drawing.Units != want) _ = SwitchUnits(want);
        };
        _ws.Changed += () => units.SelectedIndex = _ws.Drawing.Units == Units.Inch ? 1 : 0;
        bar.Children.Add(units);
        Sep();
        Btn("edit.undo", "Undo");
        Btn("edit.redo", "Redo");
        Sep();
        Btn("view.fit", "Fit");
        Btn("view.grid", "Grid");
        Btn("view.axis", "Axis");
        Sep();
        ToolBtn("draw.polyline", "Polyline");
        ToolBtn("draw.circle", "Circle");
        ToolBtn("draw.points", "Points");
        ToolBtn("draw.rectangle", "Rectangle");
        ToolBtn("draw.text", "Text");
        ToolBtn("draw.arc", "Arc");
        ToolBtn("draw.spline", "Spline");
        ToolBtn("draw.line", "Line");
        Sep();
        Btn("mop.Profile", "Profile");
        Btn("mop.Pocket", "Pocket");
        Btn("mop.Engrave", "Engrave");
        Btn("mop.Drill", "Drill");
        Btn("mop.VCarve", "V-Carve");
        Btn("mop.Profile3D", "3D Profile");
        return new ScrollViewer { Content = bar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    // ------------------------------------------------------------------ actions

    private void Toggle(Func<bool> get, Action<bool> set)
    {
        set(!get());
        _view.MarkDirty();
        _ws.Touch();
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
        if (e is not TextEntity t) return;
        var text = await Dialogs.Ask(this, "Text", "Text:", t.Text, multiline: true);
        if (text is not null && text != t.Text) _ws.Set("Text", () => t.Text, v => t.Text = v, text);
    }

    private void DeleteSelection()
    {
        var nodes = _tree.SelectedObjects.ToList();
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
        _ws.ToggleEnabled(nodes);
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
        _generatedRevision = _ws.Revision;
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
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;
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
