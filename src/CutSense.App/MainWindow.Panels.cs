// WHAT: Panel layout of the main window (ui-stages.md, Project and Properties panels): Project (layers, Machining,
// Parts, MOPs) on the left, the view in the middle, Properties on the right, the collapsible Messages | Agent panel
// below, the segmented status bar, and the panel state restored at the next start.
// HOW: One Grid holds Project | view | Properties; a second row holds the bottom panel. Widths, height and open states
// live in Options; when the window is too narrow to keep the view at least MinView wide, Project collapses first,
// then Properties, for the layout only (the stored state is unchanged). Sizes are read back before every layout pass and at exit.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private const double MinView = 480;
    private const double MinProject = 200;
    private const double MinProperties = 280;
    private const double MinBottom = 100;

    private readonly ColumnDefinition _projCol = new(0, GridUnitType.Pixel);
    private readonly ColumnDefinition _propCol = new(0, GridUnitType.Pixel);
    private readonly RowDefinition _bottomRow = new(0, GridUnitType.Pixel);
    private readonly Control _projBox = new Border { BorderThickness = new Thickness(0, 0, 1, 0) }.Use(Border.BackgroundProperty, "Surface").Use(Border.BorderBrushProperty, "Divider");
    private readonly Control _propBox = new Border { BorderThickness = new Thickness(1, 0, 0, 0) }.Use(Border.BackgroundProperty, "Surface").Use(Border.BorderBrushProperty, "Divider");
    private readonly Control _bottomBox = new Border { BorderThickness = new Thickness(0, 1, 0, 0) }.Use(Border.BackgroundProperty, "Surface").Use(Border.BorderBrushProperty, "Divider");
    private readonly Grid _inspectorHost = new();
    private readonly TextBox _treeFilter = new() { PlaceholderText = "Filter", Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly GridSplitter _projSplitter = new() { ResizeDirection = GridResizeDirection.Columns, Width = 4 };
    private readonly GridSplitter _propSplitter = new() { ResizeDirection = GridResizeDirection.Columns, Width = 4 };
    private readonly GridSplitter _bottomSplitter = new() { ResizeDirection = GridResizeDirection.Rows, Height = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ToggleButton[] _bottomTabs = new ToggleButton[2];
    private Control? _messagesView, _agentView;
    private bool _projShown, _propShown, _bottomShown;
    private string _bottomTab = "Messages";
    private int _unread;
    private double _width = 1280;

    private Control BuildBody()
    {
        var columns = new Grid();
        columns.ColumnDefinitions.Add(_projCol);
        columns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        columns.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 200 });
        columns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        columns.ColumnDefinitions.Add(_propCol);
        foreach (var splitter in new[] { _projSplitter, _propSplitter }) splitter.Use(GridSplitter.BackgroundProperty, "Divider");
        _bottomSplitter.Use(GridSplitter.BackgroundProperty, "Divider");

        ((Border)_projBox).Child = Titled("Project", "panel.project", _tree, _treeFilter, "Hide Project panel", () => Run("panel.project"));
        _inspectorHost.Children.Add(_grid);
        _inspectorHost.Children.Add(_mopInspector);
        _mopInspector.EditGeometry = mop => StartEdit(() => new PickSourcesTool(_ws, mop));
        _mopInspector.ManageTools = OpenLibraries;
        ((Border)_propBox).Child = Titled("Properties", "panel.properties", _inspectorHost, null, "Hide Properties panel", () => Run("panel.properties"));

        var viewHost = new Grid();
        viewHost.Children.Add(_view);
        AddOverlays(viewHost);
        var viewColumn = new DockPanel();
        var output = BuildOutputPanel();
        DockPanel.SetDock(output, Dock.Bottom);
        viewColumn.Children.Add(output);
        // One fill child: the DockPanel gives the last child the remaining space, so the CAD view and the Sim panel share a Grid.
        var stack = new Grid();
        stack.Children.Add(viewHost);
        stack.Children.Add(BuildSimPanel());
        viewColumn.Children.Add(stack);
        _viewColumnView = viewHost;

        void Place(Control c, int col)
        {
            Grid.SetColumn(c, col);
            columns.Children.Add(c);
        }
        Place(_projBox, 0);
        Place(_projSplitter, 1);
        Place(viewColumn, 2);
        Place(_propSplitter, 3);
        Place(_propBox, 4);

        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        body.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        body.RowDefinitions.Add(_bottomRow);
        Grid.SetRow(_bottomSplitter, 1);
        Grid.SetRow(_bottomBox, 2);
        body.Children.Add(columns);
        body.Children.Add(_bottomSplitter);
        ((Border)_bottomBox).Child = BuildBottomPanel();
        body.Children.Add(_bottomBox);

        _treeFilter.TextChanged += (_, _) => _tree.Filter = _treeFilter.Text ?? "";
        Resized += (_, e) =>
        {
            _width = e.ClientSize.Width;
            UpdatePanelLayout();
        };
        UpdatePanels();
        return body;
    }

    /// <summary>A panel: title row (icon, title, optional filter box, hide button) above the content.</summary>
    private static Control Titled(string title, string icon, Control content, Control? extra, string hideTip, Action hide)
    {
        var row = new DockPanel { Margin = new Thickness(6, 4) };
        var close = IconButton("toast.close", hideTip, hide);
        DockPanel.SetDock(close, Dock.Right);
        row.Children.Add(close);
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Icons.Of(icon, 16), new TextBlock { Text = Translations.T(title), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } } };
        DockPanel.SetDock(label, Dock.Left);
        row.Children.Add(label);
        if (extra is not null) row.Children.Add(extra);
        DockPanel.SetDock(row, Dock.Top);
        return new DockPanel { Children = { row, content } };
    }

    private Control BuildBottomPanel()
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(6, 2) };
        var names = new[] { "Messages", "Agent" };
        for (var i = 0; i < names.Length; i++)
        {
            var name = names[i];
            var b = new ToggleButton { Content = Translations.T(name), Focusable = false };
            b.Classes.Add("subtle");
            b.Click += (_, _) => { _bottomTab = name; if (name == "Messages") _unread = 0; UpdatePanels(); };
            _bottomTabs[i] = b;
            tabs.Children.Add(b);
        }
        var close = IconButton("toast.close", "Hide panel", () => Run("panel.messages"));
        DockPanel.SetDock(close, Dock.Right);
        var head = new DockPanel { Children = { close, tabs } };
        DockPanel.SetDock(head, Dock.Top);
        _messagesView = BuildMessagesPanel();
        _agentView = BuildAgentPanel();
        return new DockPanel { Children = { head, new Grid { Children = { _messagesView, _agentView } } } };
    }

    private bool BottomShown(string tab) => _options.MessagesOpen && _bottomTab == tab;

    /// <summary>Opens the bottom panel at `tab`, or closes it when that tab is already showing.</summary>
    private void ToggleBottom(string tab)
    {
        if (BottomShown(tab)) _options.MessagesOpen = false;
        else
        {
            _options.MessagesOpen = true;
            _bottomTab = tab;
            if (tab == "Messages") _unread = 0;
        }
        UpdatePanels();
    }

    private void TogglePanel(Action toggle)
    {
        toggle();
        UpdatePanels();
    }

    private void UpdatePanels()
    {
        if (_messagesView is null) return;
        _bottomTabs[0].IsChecked = _bottomTab == "Messages";
        _bottomTabs[1].IsChecked = _bottomTab == "Agent";
        _bottomTabs[1].IsVisible = _options.AgentServerEnabled;
        if (!_options.AgentServerEnabled) _bottomTab = "Messages";
        _messagesView.IsVisible = _bottomTab == "Messages";
        _agentView!.IsVisible = _bottomTab == "Agent";
        _issues.IsVisible = _unread > 0;
        _issuesText.Text = _unread.ToString();
        _agentDot.IsVisible = _options.AgentServerEnabled;
        UpdatePanelLayout();
    }

    private void UpdatePanelLayout()
    {
        ReadPanelSizes();
        _options.ProjectPanelWidth = Math.Max(MinProject, _options.ProjectPanelWidth);
        _options.PropertiesPanelWidth = Math.Max(MinProperties, _options.PropertiesPanelWidth);
        _options.MessagesHeight = Math.Max(MinBottom, _options.MessagesHeight);
        var proj = _options.ProjectPanelOpen;
        var prop = _options.PropertiesPanelOpen;
        double Free() => _width - (proj ? _options.ProjectPanelWidth + 4 : 0) - (prop ? _options.PropertiesPanelWidth + 4 : 0);
        if (Free() < MinView) proj = false;
        if (Free() < MinView) prop = false;
        _projShown = proj;
        _propShown = prop;
        _bottomShown = _options.MessagesOpen;
        _projCol.MinWidth = proj ? MinProject : 0;
        _propCol.MinWidth = prop ? MinProperties : 0;
        _projCol.Width = new GridLength(proj ? _options.ProjectPanelWidth : 0);
        _propCol.Width = new GridLength(prop ? _options.PropertiesPanelWidth : 0);
        _bottomRow.MinHeight = _bottomShown ? MinBottom : 0;
        _bottomRow.Height = new GridLength(_bottomShown ? _options.MessagesHeight : 0);
        _projBox.IsVisible = proj;
        _projSplitter.IsVisible = proj;
        _propBox.IsVisible = prop;
        _propSplitter.IsVisible = prop;
        _bottomBox.IsVisible = _bottomShown;
        _bottomSplitter.IsVisible = _bottomShown;
    }

    private void ReadPanelSizes()
    {
        if (_projShown) _options.ProjectPanelWidth = _projCol.Width.Value;
        if (_propShown) _options.PropertiesPanelWidth = _propCol.Width.Value;
        if (_bottomShown) _options.MessagesHeight = _bottomRow.Height.Value;
    }

    /// <summary>Reads the panel sizes, the window bounds and the workspace back into Options before they are saved.</summary>
    private void StorePanelState()
    {
        ReadPanelSizes();
        _options.ActiveWorkspace = _workspace;
        _options.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState != WindowState.Normal) return; // keep the last normal bounds
        _options.WindowX = Position.X;
        _options.WindowY = Position.Y;
        _options.WindowWidth = Width;
        _options.WindowHeight = Height;
    }

    // ------------------------------------------------------------------ inspector content

    private static (string Type, string Name, string Icon) Describe(object node) => node switch
    {
        CutSense.Core.Model.Drawing d => ("Drawing", d.Name, "node.drawing"),
        Layer l => ("Layer", l.Name, "node.layer"),
        Machining => ("Machining", "", "node.machining"),
        Part p => ("Part", p.Name, "node.part"),
        Mop m => (PropertyRows.Spaced(m.Type.ToString()) + " MOP", m.Name, "node.mop"),
        Entity e => (PropertyRows.Spaced(e.GetType().Name.Replace("Entity", "")), "#" + e.Id, "node.entity"),
        _ => (node.GetType().Name, "", "node.entity"),
    };

    /// <summary>In a locked stage the rows of entities and layers are shown read-only.</summary>
    private List<PropertyRow> Locked(object node, List<PropertyRow> rows) =>
        !CadLocked || node is not (Entity or Layer) ? rows : rows.Select(r => new PropertyRow
        {
            Category = r.Category, Name = r.Name, Description = r.Description, Kind = r.Kind, Choices = r.Choices, Advanced = r.Advanced, Get = r.Get,
        }).ToList();

    /// <summary>Shows one node, or the rows common to several nodes of the same type, in Properties.</summary>
    private bool _mopShown;

    /// <summary>Draws the source geometry of the MOP shown in Properties highlighted in the view.</summary>
    private void UpdateHighlight(IReadOnlyList<object> nodes)
    {
        var ids = nodes is [Mop mop] ? mop.SourceIds(_ws.Drawing).ToHashSet() : new HashSet<int>();
        _view.Highlight = ids.Count == 0 ? Array.Empty<Entity>() : _ws.Drawing.Layers.SelectMany(l => l.Entities).Where(e => ids.Contains(e.Id)).ToList();
        _view.MarkDirty();
    }

    private void ShowInInspector(IReadOnlyList<object> nodes)
    {
        _mopShown = nodes.Count == 1 && nodes[0] is Mop;
        UpdateHighlight(nodes);
        _mopInspector.Show(_ws, _mopShown ? (Mop)nodes[0] : null, this);
        _grid.IsVisible = !_mopShown;
        _mopInspector.IsVisible = _mopShown;
        if (_mopShown) _grid.Show(null);
        else if (nodes.Count == 1)
        {
            var (type, name, icon) = Describe(nodes[0]);
            _grid.Show(() => Locked(nodes[0], PropertyRows.For(_ws, nodes[0])), type, name, icon);
        }
        else if (nodes.Count > 1 && nodes.All(n => n.GetType() == nodes[0].GetType()))
        {
            var (type, _, icon) = Describe(nodes[0]);
            _grid.Show(() => PropertyRows.Common(nodes.Select(n => Locked(n, PropertyRows.For(_ws, n))).ToList()), $"{type} x{nodes.Count}", "", icon);
        }
        else if (nodes.Count == 0)
        {
            // Nothing selected: the Drawing (Design) or the Machining node (other stages) stays editable.
            object root = Stages[_workspace].Id == "ws.design" ? _ws.Drawing : _ws.Drawing.Machining;
            var (type, _, icon) = Describe(root);
            _grid.Show(() => PropertyRows.For(_ws, root), type, "nothing selected", icon);
        }
        else _grid.Show(null);
    }

    // ------------------------------------------------------------------ status bar

    private readonly ToggleButton _snapGrid = new() { Content = "Grid snap" };
    private readonly ToggleButton _snapObject = new() { Content = "Object snap" };
    private readonly Button _unitsButton = new();
    private readonly TextBlock _zoom = new() { MinWidth = 48, TextAlignment = TextAlignment.Right };
    private readonly Control _busy = Icons.Of("busy", 14);
    private readonly Button _issues = new() { IsVisible = false };
    private readonly TextBlock _issuesText = new();
    private readonly Button _agentDot = new() { IsVisible = false };
    private readonly Avalonia.Controls.Shapes.Ellipse _agentLamp = new() { Width = 10, Height = 10 };

    private Control BuildStatusBar()
    {
        var bar = new DockPanel { LastChildFill = false, Height = 28 };
        Control Segment(Control c, Dock dock)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            var cell = new Border { Child = c, Padding = new Thickness(6, 0), BorderThickness = new Thickness(dock == Dock.Right ? 1 : 0, 0, dock == Dock.Left ? 1 : 0, 0) }.Use(Border.BorderBrushProperty, "Divider");
            DockPanel.SetDock(cell, dock);
            bar.Children.Add(cell);
            return cell;
        }

        _mode.Margin = new Thickness(0);
        _notice.Margin = new Thickness(0);
        Segment(_mode, Dock.Left);
        Segment(_notice, Dock.Left);
        _busy.IsVisible = false;
        Segment(_busy, Dock.Left);

        _agentLamp.Use(Avalonia.Controls.Shapes.Shape.FillProperty, "TextMuted");
        _agentDot.Content = _agentLamp;
        _agentDot.Click += (_, _) => ToggleBottom("Agent");
        ToolTip.SetTip(_agentDot, "Agent");
        Segment(_agentDot, Dock.Right);
        _issues.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Icons.Of("sev.warning", 14), _issuesText } };
        _issues.Click += (_, _) => ToggleBottom("Messages");
        ToolTip.SetTip(_issues, "New errors and warnings");
        Segment(_issues, Dock.Right);
        Segment(_zoom, Dock.Right);
        _coords.Margin = new Thickness(0);
        _coords.MinWidth = 190;
        Segment(_coords, Dock.Right);
        _unitsButton.Click += (_, _) => _ = SwitchUnits(_ws.Drawing.Units == Units.Inch ? Units.Mm : Units.Inch);
        ToolTip.SetTip(_unitsButton, "Drawing units (click to switch)");
        Segment(_unitsButton, Dock.Right);
        _snapObject.Click += (_, _) => Run("view.snapObject");
        ToolTip.SetTip(_snapObject, "Snap to object");
        Segment(_snapObject, Dock.Right);
        _snapGrid.Click += (_, _) => Run("view.snapGrid");
        ToolTip.SetTip(_snapGrid, "Snap to grid (Ctrl+G)");
        Segment(_snapGrid, Dock.Right);
        foreach (var b in new Button[] { _snapGrid, _snapObject, _unitsButton, _issues, _agentDot }) b.Classes.Add("subtle");
        return new Border { Child = bar, BorderThickness = new Thickness(0, 1, 0, 0) }.Use(Border.BackgroundProperty, "SurfaceRaised").Use(Border.BorderBrushProperty, "Divider");
    }

    private void RefreshStatusSegments()
    {
        _snapGrid.IsChecked = _options.SnapToGrid;
        _snapObject.IsChecked = _options.SnapToPoints;
        _unitsButton.Content = _ws.Drawing.Units == Units.Inch ? "inch" : "mm";
        _busy.IsVisible = _regenerate.IsEnabled;
        var pixelsPerUnit = _ws.Drawing.Units == Units.Inch ? 96.0 : 96.0 / 25.4;
        _zoom.Text = $"{_view.Camera.Scale / pixelsPerUnit * 100:0}%";
    }
}
