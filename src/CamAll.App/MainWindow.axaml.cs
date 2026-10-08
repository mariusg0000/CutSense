// WHAT: The main window (ui-workspace.md): menu bar, toolbar, tree + property grid on the left, the
// drawing view with the message window below, and the status bar with prompt line and coordinates.
// HOW: The layout is built in code; behaviour is split over partial files (commands and menus, file
// operations). All document logic is in Core (Workspace, PropertyRows, DrawTool); this file wires
// events between the Workspace, the tree, the grid and the viewport and keeps the title, status
// bar and message list current. Toolpaths are regenerated after document changes when the
// Auto Regenerate Toolpaths option is on, debounced so a burst of edits regenerates once.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow : Window
{
    private readonly AppState _state;
    private readonly Workspace _ws;
    private readonly Options _options;
    private readonly ViewportControl _view;
    private readonly DrawingTree _tree;
    private readonly PropertyGrid _grid = new();
    private readonly PropertyGrid _systemGrid = new();
    private readonly ListBox _messages = new();
    private readonly TextBlock _mode = new() { Text = "Ready", Margin = new Thickness(8, 0) };
    private readonly TextBlock _notice = new TextBlock { Margin = new Thickness(8, 0) }.Use(TextBlock.ForegroundProperty, "Warning");
    private readonly TextBlock _coords = new() { Margin = new Thickness(8, 0), Text = "" };
    private readonly TextBlock _prompt = new() { Margin = new Thickness(8, 4), IsHitTestVisible = false, FontSize = 14 };
    private readonly TextBox _promptBox = new() { PlaceholderText = "Type coordinates: x, y or @dx, dy", MinWidth = 220 };
    private readonly DispatcherTimer _regenerate = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _regenerating;
    private int _generatedRevision = -1;

    public MainWindow() : this(Startup.Create()) { }

    public Task OpenFileAtStart(string path) => OpenPath(path, confirmed: true);

    public MainWindow(AppState state)
    {
        _state = state;
        _ws = state.Workspace;
        _options = state.Options;
        _view = new ViewportControl(_ws, _options);
        _tree = new DrawingTree(_ws);
        BuildTreeMenu();
        Width = 1280;
        Height = 820;
        BuildCommands();
        Content = BuildLayout();
        this.Use(BackgroundProperty, "Background").Use(ForegroundProperty, "Text");

        _tree.NodeSelected += ShowNode;
        _tree.MopDropped += (mop, part, index) => TreeCommands.MoveMop(_ws, mop, part, index);
        _grid.Error += s => Notice(s);
        _systemGrid.Error += s => Notice(s);
        _ws.Changed += OnChanged;
        _ws.MessageAdded += AddMessage;
        _view.CursorMoved += p => _coords.Text = p is { } q ? $"X {RowText.Number(Math.Round(q.X, 4))}   Y {RowText.Number(Math.Round(q.Y, 4))}" : "";
        _view.ToolChanged += UpdateStatus;
        _view.EntityDoubleClicked += EditEntity;
        _view.ContextMenuRequested += ShowContextMenu;
        _regenerate.Tick += (_, _) =>
        {
            _regenerate.Stop();
            if (_ws.Revision != _generatedRevision) RegenerateNow();
        };
        _promptBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                var ok = _view.ToolType(_promptBox.Text ?? "");
                if (!ok) Notice("Not understood: " + _promptBox.Text);
                _promptBox.Text = "";
                e.Handled = true;
                _view.Focus();
            }
            else if (e.Key == Key.Escape) { _promptBox.Text = ""; _view.Focus(); e.Handled = true; }
            await Task.CompletedTask;
        };
        KeyDown += OnKeyDown;
        TextInput += OnTextInput;
        Opened += (_, _) =>
        {
            _view.ZoomFit();
            _view.Focus();
            foreach (var m in _ws.Messages) AddMessage(m);
        };
        Closing += OnClosing;
        UpdateTitle();
        UpdateStatus();
    }

    private Control BuildLayout()
    {
        var root = new DockPanel();
        var menu = BuildMenu();
        DockPanel.SetDock(menu, Dock.Top);
        root.Children.Add(menu);
        var toolbar = BuildToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);

        var status = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 3),
            Child = new DockPanel { LastChildFill = false },
        }.Use(Border.BorderBrushProperty, "Divider");
        var statusPanel = (DockPanel)status.Child;
        DockPanel.SetDock(_coords, Dock.Right);
        DockPanel.SetDock(_promptBox, Dock.Right);
        statusPanel.Children.Add(_mode);
        statusPanel.Children.Add(_notice);
        statusPanel.Children.Add(_coords);
        statusPanel.Children.Add(_promptBox);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);

        // Left column: tree tabs above the property grid.
        var treeTabs = new TabControl
        {
            Items =
            {
                new TabItem { Header = "Drawing", Content = _tree, FontSize = 13 },
                new TabItem { Header = "System", Content = BuildSystemTree(), FontSize = 13 },
            },
        };
        var left = new Grid { RowDefinitions = new RowDefinitions("*,4,*") };
        left.Children.Add(treeTabs);
        var splitL = new GridSplitter { ResizeDirection = GridResizeDirection.Rows }.Use(GridSplitter.BackgroundProperty, "Divider");
        Grid.SetRow(splitL, 1);
        left.Children.Add(splitL);
        var gridHost = new Grid();
        gridHost.Children.Add(_grid);
        gridHost.Children.Add(_systemGrid);
        _systemGrid.IsVisible = false;
        Grid.SetRow(gridHost, 2);
        left.Children.Add(gridHost);
        treeTabs.SelectionChanged += (_, _) =>
        {
            var system = treeTabs.SelectedIndex == 1;
            _systemGrid.IsVisible = system;
            _grid.IsVisible = !system;
        };

        // Centre: view above the message window.
        var viewHost = new Grid();
        viewHost.Children.Add(_view);
        viewHost.Children.Add(_prompt);
        _messages.SelectionChanged += (_, _) =>
        {
            if (_messages.SelectedItem is ListBoxItem { Tag: Message { Mop: { } mop } }) _tree.Select(mop, clear: true);
        };
        var centre = new Grid { RowDefinitions = new RowDefinitions("*,4,120") };
        centre.Children.Add(viewHost);
        var splitC = new GridSplitter { ResizeDirection = GridResizeDirection.Rows }.Use(GridSplitter.BackgroundProperty, "Divider");
        Grid.SetRow(splitC, 1);
        centre.Children.Add(splitC);
        Grid.SetRow(_messages, 2);
        centre.Children.Add(_messages);

        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("300,4,*") };
        main.Children.Add(left);
        var splitM = new GridSplitter { ResizeDirection = GridResizeDirection.Columns }.Use(GridSplitter.BackgroundProperty, "Divider");
        Grid.SetColumn(splitM, 1);
        main.Children.Add(splitM);
        Grid.SetColumn(centre, 2);
        main.Children.Add(centre);
        root.Children.Add(main);
        return root;
    }

    // ------------------------------------------------------------------ events

    private void ShowNode(object? node)
    {
        _selectedNode = node;
        _view.SelectedMops.Clear();
        foreach (var m in _tree.SelectedObjects.OfType<Mop>()) _view.SelectedMops.Add(m);
        if (_ws.Drawing.ToolpathVisibility == ToolpathVisibility.SelectedOnly) _view.MarkDirty();
        _grid.Show(node is null ? null : () => PropertyRows.For(_ws, node));
    }

    private object? _selectedNode;

    private void OnChanged()
    {
        UpdateTitle();
        _grid.Refresh();
        _systemGrid.Refresh();
        UpdateStatus();
        if (_regenerating) return;
        if (_ws.Toolpaths.Count > 0 && _ws.Revision != _generatedRevision)
        {
            if (_options.AutoRegenerateToolpaths)
            {
                _regenerate.Stop();
                _regenerate.Start();
            }
            else _stale = true;
        }
        UpdateStatus();
    }

    private bool _stale;

    private void RegenerateNow()
    {
        _regenerating = true;
        try { _ws.GenerateToolpaths(); }
        finally { _regenerating = false; }
        _generatedRevision = _ws.Revision;
        _stale = false;
        UpdateStatus();
    }

    private void UpdateTitle() => Title = $"CamAll - {_ws.Title}";

    private void UpdateStatus()
    {
        _mode.Text = _view.Tool is { } t ? t.Name : "Ready";
        _prompt.Text = _view.Tool?.Prompt ?? "";
        var text = Palette.View(_options, "ViewText");
        _prompt.Foreground = new SolidColorBrush(Color.FromRgb(text.R, text.G, text.B));
        if (_stale) _notice.Text = "Toolpaths out of date (Ctrl+T)";
        else if (_notice.Text == "Toolpaths out of date (Ctrl+T)") _notice.Text = "";
        _promptBox.IsEnabled = _view.Tool is not null;
        foreach (var (button, factoryName) in _toolButtons) button.IsChecked = _view.Tool?.Name == factoryName;
    }

    /// <summary>Shows a short message in the status bar.</summary>
    private void Notice(string text) => _notice.Text = text;

    private void AddMessage(Message m)
    {
        _messages.Items.Add(new ListBoxItem
        {
            Content = $"{m.Time:HH:mm:ss}  {m.Severity,-7} {m.Text}",
            Tag = m,
            FontFamily = new FontFamily("monospace"),
            Padding = new Thickness(4, 1),
        }.Use(ListBoxItem.ForegroundProperty, m.Severity switch { Severity.Error => "Error", Severity.Warning => "Warning", _ => "TextMuted" }));
        _messages.ScrollIntoView(_messages.Items.Count - 1);
    }

    private void ClearMessages()
    {
        _ws.ClearMessages();
        _messages.Items.Clear();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || !_ws.Dirty) { SaveSettingsOnExit(); return; }
        e.Cancel = true;
        _ = ConfirmDiscardThenClose();
    }

    private bool _closeConfirmed;

    private async Task ConfirmDiscardThenClose()
    {
        if (!await ConfirmDiscard()) return;
        _closeConfirmed = true;
        Close();
    }

    private void SaveSettingsOnExit()
    {
        if (_options.SaveSettingsOnExit)
            try { Startup.Save(_state); } catch (IOException) { }
    }
}
