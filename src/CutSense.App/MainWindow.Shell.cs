// WHAT: The window shell (ui-stages.md): header row (application menu, undo/redo/save, document name, the
// segmented stage control Design / Machining / Preview & Export, Project and Properties toggles, search
// field, settings menu), the application menu, and the Ctrl+K command search overlay.
// HOW: Stage menus only reference command ids of the command table, so a command stays defined once
// (MainWindow.StageBar.cs). Button state (enabled, checked) is refreshed by RefreshBar from UpdateStatus.
// The header is a row inside the window, not a custom-drawn title bar: native window decorations are kept.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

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
    private readonly List<(Button Button, string Id)> _barButtons = new();
    private readonly List<ToggleButton> _stageButtons = new();
    private readonly TextBlock _docName = new() { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly List<string> _recent = new();
    private int _workspace;

    private void DefineShellCommands()
    {
        for (var i = 0; i < Stages.Length; i++)
        {
            var index = i;
            Def(Stages[i].Id, Stages[i].Title + " workspace", "Ctrl+D" + (i + 1), () => SetWorkspace(index), null, () => _workspace == index);
        }
        Def("search.open", "Command Search", "Ctrl+K", ToggleSearch);
        Def("panel.project", "Project Panel", null, () => TogglePanel(() => _options.ProjectPanelOpen = !_options.ProjectPanelOpen), null, () => _options.ProjectPanelOpen);
        Def("panel.properties", "Properties Panel", null, () => TogglePanel(() => _options.PropertiesPanelOpen = !_options.PropertiesPanelOpen), null, () => _options.PropertiesPanelOpen);
        Def("panel.messages", "Messages Panel", null, () => ToggleBottom("Messages"), null, () => BottomShown("Messages"));
        Def("tools.libraries", "Libraries...", null, () => OpenLibraries());
    }

    // ------------------------------------------------------------------ header

    private Control BuildShellTop()
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto,*,Auto,240,Auto"), Margin = new Thickness(6, 4), Height = 36 };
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

        var stages = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < Stages.Length; i++) stages.Children.Add(StageButton(i));
        Put(new Border { Child = stages, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), ClipToBounds = true }.Use(Border.BorderBrushProperty, "Divider"), 4);

        var panels = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 0, 8, 0), HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var id in new[] { "panel.project", "panel.properties" }) panels.Children.Add(CommandButton(id));
        Put(panels, 6);

        var search = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
        var searchRow = new DockPanel();
        var hint = new TextBlock { Text = GestureText(_cmds["search.open"].Gesture), Margin = new Thickness(8, 0, 0, 0) }.Use(TextBlock.ForegroundProperty, "TextMuted");
        DockPanel.SetDock(hint, Dock.Right);
        searchRow.Children.Add(hint);
        searchRow.Children.Add(Icons.Of("search.open", 16));
        searchRow.Children.Add(new TextBlock { Text = "Search commands", Margin = new Thickness(8, 0, 0, 0) }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        search.Content = searchRow;
        search.Click += (_, _) => ToggleSearch();
        Put(search, 7);

        var settings = IconButton("tools.options", "Settings");
        settings.Margin = new Thickness(6, 0, 0, 0);
        settings.Flyout = BuildSettingsMenu();
        Put(settings, 8);
        return header;
    }

    private ToggleButton StageButton(int index)
    {
        var stage = Stages[index];
        var label = new TextBlock { Text = stage.Title, VerticalAlignment = VerticalAlignment.Center };
        var b = new ToggleButton { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Icons.Of(stage.Id, 18), label } }, Focusable = false, CornerRadius = new CornerRadius(0), Padding = new Thickness(12, 4) };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, $"{stage.Title} ({GestureText(_cmds[stage.Id].Gesture)})");
        b.Click += (_, _) => { SetWorkspace(index); b.IsChecked = true; };
        _stageButtons.Add(b);
        return b;
    }

    private MenuFlyout BuildSettingsMenu()
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(CommandItem("tools.options"));
        flyout.Items.Add(CommandItem("tools.libraries"));
        var theme = new MenuItem { Header = Translations.T("Theme") };
        foreach (var t in Enum.GetValues<Theme>())
        {
            var item = new MenuItem { Header = t.ToString(), ToggleType = MenuItemToggleType.Radio, Tag = t };
            item.Click += (_, _) =>
            {
                _options.Theme = t;
                ApplyOptions();
            };
            theme.Items.Add(item);
        }
        flyout.Items.Add(theme);
        flyout.Items.Add(new Separator());
        flyout.Items.Add(CommandItem("tools.shortcuts"));
        flyout.Opening += (_, _) =>
        {
            RefreshMenu(flyout.Items);
            foreach (var item in theme.Items.OfType<MenuItem>()) item.IsChecked = (Theme)item.Tag! == _options.Theme;
        };
        return flyout;
    }

    private string Tip(string id) => _cmds[id].Title + (_cmds[id].Gesture is { } g ? $" ({GestureText(g)})" : "");

    /// <summary>A header or stage-bar button: icon only, or icon with a short label; a checked state makes it a toggle.</summary>
    private Button CommandButton(string id, bool labelled = false)
    {
        var cmd = _cmds[id];
        Button b = cmd.Checked is not null || id.StartsWith("draw.") ? new ToggleButton() : new Button();
        if (labelled) b.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Icons.Of(id, 18), new TextBlock { Text = ShortLabel(cmd.Title), VerticalAlignment = VerticalAlignment.Center } } };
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
        LeaveSimulator();
        _workspace = index;
        _view.Locked = CadLocked;
        if (CadLocked && _view.Tool is not null) _view.EndTool();
        _ws.Undo.Scope = Stages[index].Id;
        if (Stages[index].Id != "ws.design" && _ws.Drawing.Machining.AllMops.Any() && _ws.ContentRevision != _generatedRevision) RegenerateNow();
        RefreshOutput();
        if (Stages[index].Id == "ws.output" && GcodeOutOfDate) _ws.Log(Severity.Info, "Produced gcode is out of date.", null, 2);
        ShowInInspector(_tree.SelectedObjects.ToList());
        _tree.FocusSection(Stages[index].Id != "ws.design");
        _barHost.Child = _bars[index];
        RebuildToolbox();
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
            toggle.IsChecked = cmd.Checked is not null ? cmd.Checked() : IsRunning(id);
        }
        for (var i = 0; i < _stageButtons.Count; i++) _stageButtons[i].IsChecked = i == _workspace;
        foreach (var (button, sub) in _menuButtons) button.Classes.Set("active", Ids(sub).Any(IsRunning));
    }

    /// <summary>True while the tool of the command runs (a tool is named by its command title).</summary>
    private bool IsRunning(string id) => _view.Tool is { } t && Translations.T(t.Name) == _cmds[id].Title;

    private static IEnumerable<string> Ids(Sub sub) => sub.Items.SelectMany(e => e switch { string s when s != "-" => new[] { s }, Sub nested => Ids(nested), _ => Array.Empty<string>() });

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

    /// <summary>"Design > Draw" for commands in a stage menu, otherwise the application area.</summary>
    private static string PathOf(string id)
    {
        foreach (var stage in Stages)
            foreach (var entry in stage.Left.Concat(stage.Right))
                if (entry is Sub sub && Holds(sub, id)) return $"{stage.Title} > {sub.Title}";
        return id.Split('.')[0] switch { "file" => "File", "edit" => "Edit", "view" => "View", "tools" => "Tools", "plugin" => "Plugins", "help" => "Help", _ => "Application" };
    }

    /// <summary>The stage id whose bar holds the command (plugins: Design), null for neutral commands.</summary>
    private static string? WorkspaceOf(string id)
    {
        foreach (var stage in Stages)
            if (stage.Left.Concat(stage.Right).Any(e => e is string s ? s == id : Holds((Sub)e, id))) return stage.Id;
        return id.StartsWith("plugin.") ? "ws.design" : null;
    }

    private static bool Holds(Sub sub, string id) => sub.Items.Any(e => e is string s ? s == id : e is Sub nested && Holds(nested, id));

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
