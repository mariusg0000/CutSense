// WHAT: The stage bar under the header (ui-stages.md, Stage bar and customizable toolbox): per stage the fixed
// Select button, the stage menus, the pinned toolbox with its "+" picker, and the primary actions on the right.
// HOW: Stage definitions only reference command ids, so the bar, Ctrl+K search paths (PathOf) and the CAD lock
// (WorkspaceOf) read one table. One bar is built per stage; the toolbox part is rebuilt from
// Options.Toolboxes[stage id] after every edit (ToolboxLayout), and written by the save-on-exit path. Buttons that do not
// fit the width move into the "»" menu of the OverflowBar.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    /// <summary>A stage: Left and Right hold command ids (buttons) and Sub menus.</summary>
    private sealed record Stage(string Id, string Title, bool Select, object[] Left, object[] Right);

    private static readonly Stage[] Stages =
    {
        new("ws.design", "Design", true, new object[]
        {
            new Sub("Draw", "draw.polyline", "draw.rectangle", "draw.circle", "draw.arc", "draw.ellipse", "draw.spline", "draw.line", "draw.points", "draw.text", "draw.bitmap", "-",
                new Sub("Point patterns", "pt.divide", "pt.step", "pt.fill", "pt.offsetFill", "pt.centers", "pt.extents"),
                new Sub("Script", "script.insert", "script.run", "script.runFile")),
            new Sub("Modify", "sh.join", "sh.explode", "sh.offset", "sh.fillet", "sh.trim", "sh.break", "-",
                new Sub("Shape", "sh.openOffset", "sh.trimInside", "sh.trimOutside", "sh.ipoints"),
                new Sub("Polyline", "pl.reverse", "pl.clean", "pl.breakPoints", "pl.setStart", "pl.arcFit", "pl.removeOverlaps"),
                new Sub("Convert", "cv.region", "cv.polylines")),
            new Sub("Transform", "tx.move", "tx.rotate", "tx.resize", "tx.mirror", "tx.align", "tx.array", "tx.polar", "-", "tx.centerExtents", "tx.centerPoints", "tx.matrix", "tx.apply"),
            new Sub("Combine", "sh.union", "sh.subtract", "sh.intersect", "-", "edit.group", "edit.ungroup"),
            new Sub("Surface", "surf.extrude", "surf.extrudeSolid", "surf.fill", "surf.silhouette", "surf.project",
                new Sub("Slice", "surf.sliceX", "surf.sliceY", "surf.sliceZ"), "surf.invert", "surf.edges", "-", "surf.mesh", "surf.bitmap", "tools.heightmap"),
            new Sub("Inspect", "info.measure", "info.extremas"),
        }, new object[] { new Sub("Import", "file.importDxf", "file.importGerber", "surf.mesh", "surf.bitmap") }),
        new("ws.machining", "Machining", true, new object[]
        {
            "mach.setup",
            new Sub("Operation", "mop.Profile", "mop.Pocket", "mop.Drill", "mop.Engrave", "mop.VCarve", "mop.Profile3D", "mop.Lathe", "mop.NcFile", "-", "mach.generate"),
            new Sub("Holding Tabs", "tab.auto", "tab.add", "tab.remove", "tab.clear"),
        }, new object[] { "ws.output" }),
        new("ws.output", "Preview & Export", false, new object[] { "out.toolpaths", "sim.open", "out.gcode" }, new object[] { "out.update", "mach.editGcode", "mach.produce" }),
    };

    private readonly Border _barHost = new();
    private readonly Control[] _bars = new Control[Stages.Length];
    private readonly OverflowBar[] _toolboxBars = new OverflowBar[Stages.Length];
    private readonly List<(Button Button, Sub Sub)> _menuButtons = new();
    private readonly List<Button> _toolboxButtons = new();

    private Control BuildStageBar()
    {
        for (var i = 0; i < Stages.Length; i++) _bars[i] = BuildBar(i);
        _barHost.BorderThickness = new Thickness(0, 1, 0, 1);
        _barHost.Use(Border.BorderBrushProperty, "Divider").Use(Border.BackgroundProperty, "SurfaceRaised");
        SetWorkspace(_workspace);
        return _barHost;
    }

    private Control BuildBar(int index)
    {
        var stage = Stages[index];
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        if (stage.Select)
        {
            var select = CommandButton("tool.select");
            select.Focusable = false;
            left.Children.Add(select);
        }
        foreach (var entry in stage.Left) left.Children.Add(BarItem(entry));
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        foreach (var entry in stage.Right) right.Children.Add(BarItem(entry));
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);

        var more = new Button { Content = Icons.Of("app.overflow", 18), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        more.Classes.Add("subtle");
        ToolTip.SetTip(more, "More tools");
        var toolbox = new OverflowBar(more) { Margin = new Thickness(4, 0) };
        more.Click += (_, _) =>
        {
            var menu = new ContextMenu();
            foreach (var id in toolbox.Hidden.Select(c => (string)c.Tag!)) menu.Items.Add(CommandItem(id));
            RefreshMenu(menu.Items);
            menu.Open(more);
        };
        _toolboxBars[index] = toolbox;
        var middle = new DockPanel { Margin = new Thickness(6, 0, 0, 0) };
        var add = AddToolButton();
        DockPanel.SetDock(add, Dock.Left);
        middle.Children.Add(add);
        middle.Children.Add(toolbox);

        var bar = new DockPanel { Height = 40, Margin = new Thickness(6, 0) };
        bar.Children.Add(left);
        bar.Children.Add(right);
        bar.Children.Add(middle);
        return bar;
    }

    private Control BarItem(object entry)
    {
        if (entry is Sub sub) return MenuButton(sub);
        var id = (string)entry;
        var b = CommandButton(id, labelled: true);
        b.Focusable = false;
        if (id == "ws.output") b.Content = new TextBlock { Text = "Preview & Export →", VerticalAlignment = VerticalAlignment.Center };
        if (id == "mach.produce")
        {
            b.Classes.Remove("subtle");
            b.Classes.Add("primary");
        }
        return b;
    }

    private Button MenuButton(Sub sub)
    {
        var chevron = Icons.Of("app.more", 14);
        var b = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { new TextBlock { Text = Translations.T(sub.Title), VerticalAlignment = VerticalAlignment.Center }, chevron } }, Focusable = false };
        b.Classes.Add("subtle");
        var flyout = new MenuFlyout();
        var holder = ToMenuItem(sub);
        var items = holder.Items.Cast<Control>().ToList();
        holder.Items.Clear();
        foreach (var item in items) flyout.Items.Add(item);
        flyout.Opening += (_, _) => RefreshMenu(flyout.Items);
        b.Flyout = flyout;
        _menuButtons.Add((b, sub));
        return b;
    }

    // ------------------------------------------------------------------ toolbox

    /// <summary>The toolbox list of the current stage.</summary>
    private List<string> ToolboxIds => _options.Toolboxes[Stages[_workspace].Id];

    /// <summary>Rebuilds the pinned buttons of the current stage; ids no longer in the command table (plugins) are skipped.</summary>
    private void RebuildToolbox()
    {
        var toolbox = _toolboxBars[_workspace];
        _barButtons.RemoveAll(b => _toolboxButtons.Contains(b.Button));
        _toolboxButtons.Clear();
        foreach (var old in toolbox.Children.Where(c => c.Tag is string).ToList()) toolbox.Children.Remove(old);
        foreach (var id in ToolboxIds.Where(_cmds.ContainsKey))
        {
            var b = CommandButton(id);
            b.Focusable = false;
            b.Tag = id;
            AttachToolboxMenu(b, id);
            _toolboxButtons.Add(b);
            toolbox.Children.Insert(toolbox.Children.Count - 1, b);
        }
        RefreshBar();
    }

    private void AttachToolboxMenu(Button button, string id)
    {
        var menu = new ContextMenu();
        menu.Items.Add(EditItem("Remove", () => ToolboxLayout.Remove(ToolboxIds, id)));
        menu.Items.Add(EditItem("Move left", () => ToolboxLayout.Move(ToolboxIds, id, -1)));
        menu.Items.Add(EditItem("Move right", () => ToolboxLayout.Move(ToolboxIds, id, 1)));
        menu.Items.Add(new Separator());
        menu.Items.Add(EditItem("Reset toolbar", () => ToolboxLayout.Reset(ToolboxIds, Stages[_workspace].Id)));
        button.ContextMenu = menu;
    }

    private MenuItem EditItem(string header, Action edit)
    {
        var item = new MenuItem { Header = Translations.T(header) };
        item.Click += (_, _) => { edit(); RebuildToolbox(); };
        return item;
    }

    private Button AddToolButton()
    {
        var b = new Button { Content = Icons.Of("app.add", 18), Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, "Add a tool to the toolbar");
        var box = new TextBox { PlaceholderText = "Search commands", Width = 260 };
        var list = new ListBox { MaxHeight = 280, Width = 260 };
        var all = new List<CommandEntry>();
        var shown = new List<CommandEntry>();
        void Update()
        {
            var query = box.Text ?? "";
            shown = query.Trim().Length == 0 ? all : CommandSearch.Find(all, query, Array.Empty<string>()).Take(30).ToList();
            list.ItemsSource = shown.Select(c => $"{c.Title}   ({c.Path})").ToList();
        }
        void Choose()
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            ToolboxLayout.Add(ToolboxIds, shown[list.SelectedIndex].Id);
            RebuildToolbox();
        }
        box.TextChanged += (_, _) => Update();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Down) list.SelectedIndex = Math.Min(shown.Count - 1, list.SelectedIndex + 1);
            else if (e.Key == Key.Up) list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1);
            else if (e.Key == Key.Enter) { if (list.SelectedIndex < 0) list.SelectedIndex = 0; Choose(); }
            else return;
            e.Handled = true;
        };
        list.DoubleTapped += (_, _) => Choose();
        var flyout = new Flyout { Content = new StackPanel { Spacing = 4, Children = { box, list } } };
        flyout.Opening += (_, _) =>
        {
            var stage = Stages[_workspace].Id;
            all = _cmds.Where(kv => kv.Key != "tool.select" && (WorkspaceOf(kv.Key) is not { } w || w == stage)).Select(kv => new CommandEntry(kv.Key, kv.Value.Title, PathOf(kv.Key), null, true)).ToList();
            box.Text = "";
            Update();
        };
        flyout.Opened += (_, _) => box.Focus();
        b.Flyout = flyout;
        return b;
    }
}
