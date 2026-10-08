// WHAT: The main window (ui-stages.md): header, stage bar, Project and Properties panels, the drawing
// view, the bottom Messages | Agent panel, and the segmented status bar.
// HOW: The layout is built in code; behaviour is split over partial files (shell, panels, commands and menus, file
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
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow : Window
{
    private readonly AppState _state;
    private readonly Workspace _ws;
    private readonly Options _options;
    private readonly ViewportControl _view;
    private readonly DrawingTree _tree;
    private readonly PropertyGrid _grid = new(compact: true);
    private readonly MopInspector _mopInspector = new();
    private readonly PropertyGrid _systemGrid = new();
    private readonly TextBlock _mode = new() { Text = "Ready", Margin = new Thickness(8, 0) };
    private readonly TextBlock _notice = new TextBlock { Margin = new Thickness(8, 0) }.Use(TextBlock.ForegroundProperty, "Warning");
    private readonly TextBlock _coords = new() { Margin = new Thickness(8, 0), Text = "" };
    private readonly TextBlock _prompt = new();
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
        _workspace = Math.Clamp(_options.ActiveWorkspace, 0, Stages.Length - 1);
        _view = new ViewportControl(_ws, _options);
        _tree = new DrawingTree(_ws);
        BuildTreeMenu();
        RestoreWindowBounds();
        BuildCommands();
        Content = BuildLayout();
        this.Use(BackgroundProperty, "Background").Use(ForegroundProperty, "Text");

        _tree.NodeSelected += ShowNode;
        _tree.MopDropped += (mop, part, index) => TreeCommands.MoveMop(_ws, mop, part, index);
        _ws.Changed += OnChanged;
        _ws.MessageAdded += AddMessage;
        _view.CursorMoved += p => { RefreshStatusSegments(); _coords.Text = p is { } q ? $"X {RowText.Number(Math.Round(q.X, 4))}   Y {RowText.Number(Math.Round(q.Y, 4))}" : ""; };
        _view.ToolChanged += UpdateStatus;
        _view.EntityDoubleClicked += EditEntity;
        _view.ContextMenuRequested += ShowContextMenu;
        _regenerate.Tick += (_, _) =>
        {
            _regenerate.Stop();
            if (_ws.ContentRevision != _generatedRevision) RegenerateNow();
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
        Closed += (_, _) =>
        {
            if (_libraries is not null) { _libraries.ForceClose = true; _libraries.Close(); }
            _agentServer?.Dispose();
        };
        UpdateTitle();
        UpdateStatus();
        StartAgentServer();
    }

    private Control BuildLayout()
    {
        var root = new DockPanel();
        var top = BuildShellTop();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        var stageBar = BuildStageBar();
        DockPanel.SetDock(stageBar, Dock.Top);
        root.Children.Add(stageBar);
        var status = BuildStatusBar();
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);
        root.Children.Add(BuildBody());
        return new Grid { Children = { root, BuildSearchLayer() } };
    }

    // ------------------------------------------------------------------ events

    private void ShowNode(object? node)
    {
        _selectedNode = node;
        _view.SelectedMops.Clear();
        foreach (var m in _tree.SelectedObjects.OfType<Mop>()) _view.SelectedMops.Add(m);
        if (_ws.Drawing.ToolpathVisibility == ToolpathVisibility.SelectedOnly) _view.MarkDirty();
        ShowInInspector(_tree.SelectedObjects.ToList());
    }

    private object? _selectedNode;

    private void OnChanged()
    {
        UpdateTitle();
        _grid.Refresh();
        _mopInspector.Refresh();
        UpdateHighlight(_tree.SelectedObjects.ToList());
        _systemGrid.Refresh();
        UpdateStatus();
        if (_regenerating) return;
        // Design edits stay fast: toolpaths regenerate on entering Machining or Output (SetWorkspace).
        if (Stages[_workspace].Id == "ws.machining" && _ws.Toolpaths.Count > 0 && _ws.ContentRevision != _generatedRevision)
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
        _generatedRevision = _ws.ContentRevision;
        _stale = false;
        UpdateStatus();
    }

    private void UpdateTitle()
    {
        Title = $"CutSense - {_ws.Title}";
        _docName.Text = _ws.Title;
    }

    private void UpdateStatus()
    {
        _mode.Text = _view.Tool is { } t ? t.Name : "Ready";
        RefreshHud();
        RefreshStatusSegments();
        var outdated = InOutput && _preview is not null && !PreviewCurrent ? "Preview out of date" : _stale ? "Toolpaths out of date (Ctrl+T)" : "";
        if (outdated != "") _notice.Text = outdated;
        else if (_notice.Text is "Toolpaths out of date (Ctrl+T)" or "Preview out of date") _notice.Text = "";
        RefreshBar();
    }

    /// <summary>Shows a short message in the status bar.</summary>
    private void Notice(string text) => _notice.Text = text;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || !_ws.Dirty) { SaveSettingsOnExit(); return; }
        e.Cancel = true;
        _ = ConfirmDiscardThenClose();
    }

    private void RestoreWindowBounds()
    {
        Width = Math.Max(1024, _options.WindowWidth);
        Height = Math.Max(700, _options.WindowHeight);
        if (_options.WindowX is double x && _options.WindowY is double y)
        {
            // Only a position that lands on a screen is used, so a removed monitor cannot hide the window.
            Opened += (_, _) =>
            {
                var p = new PixelPoint((int)x, (int)y);
                if (Screens.All.Any(sc => sc.WorkingArea.Contains(p))) Position = p;
            };
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        if (_options.WindowMaximized) WindowState = WindowState.Maximized;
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
        StorePanelState();
        if (_options.SaveSettingsOnExit)
            try { Startup.Save(_state); } catch (IOException) { }
    }
}
