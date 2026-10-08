// WHAT: The window shell (ui-workspace.md, Main window layout / Workspaces / Command search): header
// row (application menu, undo/redo/save, document name, search field, units, theme switch), the
// workspace tabs Design / Machining / Output with their grouped command buttons, and the Ctrl+K
// command search overlay.
// HOW: Workspace groups only reference command ids of the command table, so a command stays defined
// once. Groups that do not fit the window width collapse into an overflow button (OverflowBar).
// Button state (enabled, checked) is refreshed by RefreshBar from UpdateStatus. The header is a row
// inside the window, not a custom-drawn title bar: native window decorations are kept.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

/// <summary>Lays children out left to right; children that do not fit move off-screen and are listed in Hidden.</summary>
public sealed class OverflowBar : Panel
{
    private readonly Control _more;
    private int _visible;

    public OverflowBar(Control more)
    {
        _more = more;
        ClipToBounds = true;
        Children.Add(more);
    }

    /// <summary>Groups that currently do not fit.</summary>
    public IReadOnlyList<Control> Hidden => Children.Where(c => c != _more).Skip(_visible).ToList();

    protected override Size MeasureOverride(Size available)
    {
        var groups = Children.Where(c => c != _more).ToList();
        foreach (var g in groups) g.Measure(new Size(double.PositiveInfinity, available.Height));
        _more.Measure(new Size(double.PositiveInfinity, available.Height));
        var room = available.Width;
        var used = 0.0;
        _visible = 0;
        foreach (var g in groups)
        {
            var reserve = _visible + 1 < groups.Count ? _more.DesiredSize.Width : 0;
            if (used + g.DesiredSize.Width + reserve > room) break;
            used += g.DesiredSize.Width;
            _visible++;
        }
        _more.IsVisible = _visible < groups.Count;
        var height = groups.Count == 0 ? 0 : groups.Max(g => g.DesiredSize.Height);
        return new Size(Math.Min(room, double.IsInfinity(room) ? used : room), height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var x = 0.0;
        var i = 0;
        foreach (var g in Children.Where(c => c != _more))
        {
            var shown = i++ < _visible;
            g.Arrange(new Rect(shown ? x : -10000, 0, g.DesiredSize.Width, final.Height));
            if (shown) x += g.DesiredSize.Width;
        }
        _more.Arrange(new Rect(x + 4, 0, _more.DesiredSize.Width, final.Height));
        return final;
    }
}

public partial class MainWindow
{
    private sealed record Group(string Caption, params object[] Items);

    private static readonly (string Id, string Title, Group[] Groups)[] Workspaces =
    {
        ("ws.design", "Design", new[]
        {
            new Group("Import", "file.importDxf", "file.importGerber", "surf.mesh", "surf.bitmap"),
            new Group("Create", "draw.polyline", "draw.rectangle", "draw.circle", "draw.arc", "draw.ellipse", "draw.spline", "draw.line", "draw.points", "draw.text", "draw.bitmap",
                new Sub("More", "draw.repeat", "pt.divide", "pt.step", "pt.fill", "pt.offsetFill", "pt.centers", "pt.extents")),
            new Group("Modify", "sh.join", "sh.explode", "sh.offset", "sh.fillet", "sh.trim", "sh.break",
                new Sub("Shape", "sh.openOffset", "sh.trimInside", "sh.trimOutside", "sh.ipoints"),
                new Sub("Polyline", "pl.reverse", "pl.clean", "pl.breakPoints", "pl.setStart", "pl.arcFit", "pl.removeOverlaps")),
            new Group("Transform", "tx.move", "tx.rotate", "tx.resize", "tx.mirror", "tx.align", "tx.array", "tx.polar",
                new Sub("More", "tx.centerExtents", "tx.centerPoints", "tx.matrix", "tx.apply")),
            new Group("Combine", "sh.union", "sh.subtract", "sh.intersect"),
            new Group("Convert", "cv.region", "cv.polylines"),
            new Group("Surface", "surf.extrude", "surf.extrudeSolid", "surf.fill", "surf.silhouette", "surf.project",
                new Sub("Slice", "surf.sliceX", "surf.sliceY", "surf.sliceZ"),
                new Sub("More", "surf.invert", "surf.edges", "tools.heightmap")),
            new Group("Inspect", "info.measure", "info.extremas"),
            new Group("Script", "script.insert", "script.run", "script.runFile"),
        }),
        ("ws.machining", "Machining", new[]
        {
            new Group("Operations", "mop.Profile", "mop.Pocket", "mop.Drill", "mop.Engrave", "mop.VCarve", "mop.Profile3D", "mop.Lathe", "mop.NcFile"),
            new Group("Holding tabs", "tab.auto", "tab.add", "tab.remove", "tab.clear"),
            new Group("Toolpaths", "mach.generate", "view.toolpaths", "view.cutwidths", "view.rapids", "view.stock", "view.filter"),
        }),
        ("ws.output", "Output", new[]
        {
            new Group("Gcode", "mach.produce", "mach.editGcode"),
            new Group("Export", "file.exportDxf", "file.exportStl", "file.print"),
        }),
    };

    private readonly List<(Button Button, string Id)> _barButtons = new();
    private readonly List<ToggleButton> _tabs = new();
    private readonly Border _barHost = new();
    private readonly Control[] _bars = new Control[Workspaces.Length];
    private readonly TextBlock _docName = new() { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _theme = new() { ItemsSource = Enum.GetNames<Theme>(), MinWidth = 84 };
    private readonly List<string> _recent = new();
    private int _workspace;

    private void DefineShellCommands()
    {
        for (var i = 0; i < Workspaces.Length; i++)
        {
            var index = i;
            Def(Workspaces[i].Id, Workspaces[i].Title + " workspace", "Ctrl+D" + (i + 1), () => SetWorkspace(index), null, () => _workspace == index);
        }
        Def("search.open", "Command Search", "Ctrl+K", ToggleSearch);
    }

    // ------------------------------------------------------------------ header and workspace bar

    private Control BuildShellTop()
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,320,Auto,Auto"), Margin = new Thickness(6, 4), Height = 36 };
        void Put(Control c, int col)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(c, col);
            header.Children.Add(c);
        }

        var appMenu = IconButton("app.menu", "Application menu");
        var flyout = new MenuFlyout();
        BuildAppMenu(flyout);
        appMenu.Flyout = flyout;
        Put(appMenu, 0);

        var quick = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(4, 0) };
        foreach (var id in new[] { "edit.undo", "edit.redo", "file.save" }) quick.Children.Add(CommandButton(id));
        Put(quick, 1);

        Put(_docName, 2);
        _docName.Margin = new Thickness(8, 0);

        var search = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
        var searchRow = new DockPanel();
        var hint = new TextBlock { Text = GestureText(_cmds["search.open"].Gesture), Margin = new Thickness(8, 0, 0, 0) }.Use(TextBlock.ForegroundProperty, "TextMuted");
        DockPanel.SetDock(hint, Dock.Right);
        searchRow.Children.Add(hint);
        searchRow.Children.Add(Icons.Of("search.open", 16));
        searchRow.Children.Add(new TextBlock { Text = "Search commands", Margin = new Thickness(8, 0, 0, 0) }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        search.Content = searchRow;
        search.Click += (_, _) => ToggleSearch();
        Put(search, 4);

        _theme.SelectedIndex = (int)_options.Theme;
        _theme.Margin = new Thickness(6, 0, 0, 0);
        ToolTip.SetTip(_theme, "Theme");
        _theme.SelectionChanged += (_, _) =>
        {
            if (_theme.SelectedIndex < 0 || (Theme)_theme.SelectedIndex == _options.Theme) return;
            _options.Theme = (Theme)_theme.SelectedIndex;
            ApplyOptions();
        };
        Put(_theme, 6);

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(8, 0) };
        for (var i = 0; i < Workspaces.Length; i++)
        {
            var index = i;
            var tab = new ToggleButton { Content = Workspaces[i].Title, FontWeight = FontWeight.SemiBold, MinWidth = 92, HorizontalContentAlignment = HorizontalAlignment.Center };
            tab.Classes.Add("subtle");
            ToolTip.SetTip(tab, Workspaces[i].Title + " (" + GestureText(_cmds[Workspaces[i].Id].Gesture) + ")");
            tab.Click += (_, _) => SetWorkspace(index);
            _tabs.Add(tab);
            tabs.Children.Add(tab);
            _bars[i] = BuildWorkspaceBar(i == Workspaces.Length - 1 && _pluginIds.Count > 0
                ? Workspaces[i].Groups.Append(new Group("Plugins", _pluginIds.Cast<object>().ToArray())).ToArray()
                : Workspaces[i].Groups);
        }
        _barHost.BorderThickness = new Thickness(0, 1, 0, 1);
        _barHost.Use(Border.BorderBrushProperty, "Divider").Use(Border.BackgroundProperty, "SurfaceRaised");
        _barHost.IsVisible = _options.ShowWorkspaceBar;
        SetWorkspace(_workspace);

        var top = new StackPanel();
        top.Children.Add(header);
        top.Children.Add(tabs);
        top.Children.Add(_barHost);
        return top;
    }

    private Control BuildWorkspaceBar(Group[] groups)
    {
        var more = new Button { Content = Icons.Of("app.overflow", 20), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        more.Classes.Add("subtle");
        ToolTip.SetTip(more, "More commands");
        var bar = new OverflowBar(more) { Margin = new Thickness(4, 2) };
        foreach (var g in groups) bar.Children.Insert(bar.Children.Count - 1, GroupControl(g));
        more.Click += (_, _) =>
        {
            var menu = new ContextMenu();
            foreach (var g in bar.Hidden.Select(c => (Group)c.Tag!))
            {
                if (menu.Items.Count > 0) menu.Items.Add(new Separator());
                menu.Items.Add(new MenuItem { Header = g.Caption, IsEnabled = false });
                foreach (var entry in g.Items) menu.Items.Add(entry is string id ? CommandItem(id) : ToMenuItem((Sub)entry));
            }
            RefreshMenu(menu.Items);
            menu.Open(more);
        };
        return bar;
    }

    private Control GroupControl(Group g)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var entry in g.Items) row.Children.Add(entry is string id ? CommandButton(id, labelled: true) : DropButton((Sub)entry));
        var stack = new StackPanel { Margin = new Thickness(4, 0) };
        stack.Children.Add(row);
        stack.Children.Add(new TextBlock { Text = g.Caption, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        return new Border { Child = stack, Tag = g, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 2) }.Use(Border.BorderBrushProperty, "Divider");
    }

    private string Tip(string id) => _cmds[id].Title + (_cmds[id].Gesture is { } g ? $" ({GestureText(g)})" : "");

    /// <summary>A workspace bar button (icon above a short label) or, unlabelled, a header icon button; a checked state makes it a toggle.</summary>
    private Button CommandButton(string id, bool labelled = false)
    {
        var cmd = _cmds[id];
        Button b = cmd.Checked is not null || id.StartsWith("draw.") ? new ToggleButton() : new Button();
        if (labelled) b.Content = Labelled(Icons.Of(id, 20), ShortLabel(cmd.Title));
        else b.Content = Icons.Of(id, 18);
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, Tip(id));
        b.Click += (_, _) => Run(id);
        _barButtons.Add((b, id));
        return b;
    }

    /// <summary>Gesture for display: Avalonia names the digit keys D1..D9.</summary>
    private static string? GestureText(KeyGesture? g) => g is null ? null : System.Text.RegularExpressions.Regex.Replace(g.ToString(), @"\+D(\d)$", "+$1");

    private static string ShortLabel(string title) =>
        title.Replace("...", "").Replace("Show ", "").Replace("Toolpath View ", "").Replace(" Toolpaths", "").Replace("From ", "").Replace(" File", "");

    private Button IconButton(string iconId, string tip)
    {
        var b = new Button { Content = Icons.Of(iconId, 18) };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, tip);
        return b;
    }

    private static Control Labelled(Control icon, string label)
    {
        var text = new TextBlock { Text = label, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 76, HorizontalAlignment = HorizontalAlignment.Center };
        return new StackPanel { MinWidth = 44, Spacing = 2, Children = { new ContentControl { Content = icon, HorizontalAlignment = HorizontalAlignment.Center }, text } };
    }

    private Button DropButton(Sub sub)
    {
        var b = new Button { Content = Labelled(Icons.Of("app.more", 20), Translations.T(sub.Title)) };
        b.Classes.Add("subtle");
        var flyout = new MenuFlyout();
        var holder = ToMenuItem(sub);
        var items = holder.Items.Cast<Control>().ToList();
        holder.Items.Clear();
        foreach (var item in items) flyout.Items.Add(item);
        flyout.Opening += (_, _) => RefreshMenu(flyout.Items);
        b.Flyout = flyout;
        return b;
    }

    private void BuildAppMenu(MenuFlyout flyout)
    {
        foreach (var entry in AppMenuSpec())
        {
            Control item = entry switch
            {
                "-" => new Separator(),
                string id => CommandItem(id),
                _ => ToMenuItem((Sub)entry),
            };
            flyout.Items.Add(item);
        }
        flyout.Opening += (_, _) => RefreshMenu(flyout.Items);
    }

    private void SetWorkspace(int index)
    {
        _workspace = index;
        _barHost.Child = _bars[index];
        RebuildToolbox();
        for (var i = 0; i < _tabs.Count; i++) _tabs[i].IsChecked = i == index;
        _view.Focus();
    }

    /// <summary>Refreshes enabled and checked state of every bar button.</summary>
    private void RefreshBar()
    {
        foreach (var (button, id) in _barButtons)
        {
            var cmd = _cmds[id];
            button.IsEnabled = cmd.Enabled?.Invoke() ?? true;
            if (button is not ToggleButton toggle) continue;
            toggle.IsChecked = cmd.Checked is not null ? cmd.Checked() : (_view.Tool is { } t && Translations.T(t.Name) == cmd.Title);
        }
        if (_theme.SelectedIndex != (int)_options.Theme) _theme.SelectedIndex = (int)_options.Theme;
    }

    // ------------------------------------------------------------------ command search

    private readonly Grid _searchLayer = new() { IsVisible = false, Background = Brushes.Transparent };
    private readonly TextBox _searchBox = new() { PlaceholderText = "Type a command" };
    private readonly ListBox _searchList = new() { MaxHeight = 340 };
    private List<CommandEntry> _searchAll = new();
    private List<CommandEntry> _searchShown = new();

    private Control BuildSearchLayer()
    {
        var card = new Border
        {
            Width = 520, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 72, 0, 0),
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(8),
            Child = new StackPanel { Spacing = 6, Children = { _searchBox, _searchList } },
        }.Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, "Border");
        _searchLayer.Children.Add(card);
        _searchLayer.PointerPressed += (_, e) => { if (e.Source == _searchLayer) CloseSearch(); };
        _searchBox.TextChanged += (_, _) => UpdateSearchResults();
        _searchBox.KeyDown += OnSearchKey;
        return _searchLayer;
    }

    private void ToggleSearch()
    {
        if (_searchLayer.IsVisible) { CloseSearch(); return; }
        _searchAll = _cmds.Select(kv => new CommandEntry(kv.Key, kv.Value.Title, PathOf(kv.Key), GestureText(kv.Value.Gesture), kv.Value.Enabled?.Invoke() ?? true)).ToList();
        _searchBox.Text = "";
        UpdateSearchResults();
        _searchLayer.IsVisible = true;
        _searchBox.Focus();
    }

    private void CloseSearch()
    {
        _searchLayer.IsVisible = false;
        _view.Focus();
    }

    /// <summary>"Design > Create" for commands on a workspace bar, otherwise the application area.</summary>
    private static string PathOf(string id)
    {
        foreach (var (_, title, groups) in Workspaces)
            foreach (var g in groups)
                if (g.Items.Any(e => e is string s ? s == id : ((Sub)e).Items.Contains(id))) return $"{title} > {g.Caption}";
        return id.Split('.')[0] switch { "file" => "File", "edit" => "Edit", "view" => "View", "tools" => "Tools", "plugin" => "Output > Plugins", "help" => "Help", _ => "Application" };
    }

    /// <summary>The workspace id whose bar holds the command (plugins: the last workspace), null for neutral commands.</summary>
    private static string? WorkspaceOf(string id)
    {
        foreach (var (wid, _, groups) in Workspaces)
            foreach (var g in groups)
                if (g.Items.Any(e => e is string s ? s == id : ((Sub)e).Items.Contains(id))) return wid;
        return id.StartsWith("plugin.") ? Workspaces[^1].Id : null;
    }

    private void UpdateSearchResults()
    {
        _searchShown = CommandSearch.Find(_searchAll, _searchBox.Text ?? "", _recent);
        _searchList.Items.Clear();
        foreach (var entry in _searchShown)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var icon = Icons.Of(entry.Id, 16);
            icon.Margin = new Thickness(0, 0, 8, 0);
            var text = new StackPanel { Children = { new TextBlock { Text = entry.Title }, new TextBlock { Text = entry.Path, FontSize = 11 }.Use(TextBlock.ForegroundProperty, "TextMuted") } };
            Grid.SetColumn(text, 1);
            var key = new TextBlock { Text = entry.Shortcut, VerticalAlignment = VerticalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetColumn(key, 2);
            row.Children.Add(icon);
            row.Children.Add(text);
            row.Children.Add(key);
            var item = new ListBoxItem { Content = row, Tag = entry, IsEnabled = entry.Enabled };
            item.PointerReleased += (_, _) => RunSearchResult(entry);
            _searchList.Items.Add(item);
        }
        _searchList.SelectedIndex = _searchShown.FindIndex(c => c.Enabled);
    }

    private void OnSearchKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: CloseSearch(); break;
            case Key.Down or Key.Up: MoveSearchSelection(e.Key == Key.Down ? 1 : -1); break;
            case Key.Enter:
                if (_searchList.SelectedIndex >= 0) RunSearchResult(_searchShown[_searchList.SelectedIndex]);
                break;
            default: return;
        }
        e.Handled = true;
    }

    private void MoveSearchSelection(int step)
    {
        for (var i = _searchList.SelectedIndex + step; i >= 0 && i < _searchShown.Count; i += step)
        {
            if (!_searchShown[i].Enabled) continue;
            _searchList.SelectedIndex = i;
            _searchList.ScrollIntoView(i);
            return;
        }
    }

    private void RunSearchResult(CommandEntry entry)
    {
        if (!entry.Enabled) return;
        CloseSearch();
        Run(entry.Id);
    }

    private void RememberRecent(string id)
    {
        if (id.StartsWith("ws.") || id == "search.open") return;
        _recent.Remove(id);
        _recent.Insert(0, id);
        if (_recent.Count > CommandSearch.RecentCount) _recent.RemoveAt(_recent.Count - 1);
    }
}
