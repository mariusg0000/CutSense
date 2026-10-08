// WHAT: Panel layout of the main window (ui-workspace.md: Activity rail, Side panel, Inspector, Status
// bar): the rail with the Browser, Libraries and Messages panels, the Inspector below them in the same
// left column, the segmented status bar, and the panel state restored at the next start.
// HOW: One Grid holds rail | left column | view; the left column is a vertical Grid, side panel over
// Inspector, with a splitter between. Panel width, Inspector height and open state live in Options; when
// the window is too narrow to keep the view at least MinView wide, the left column is hidden for the
// layout only (the stored state is unchanged). Sizes are read back before every layout pass and at exit.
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
    private const double MinSide = 300;
    private const double MinInspectorHeight = 150;
    private static readonly string[] Panels = { "Browser", "Libraries", "Messages", "Agent" };

    private readonly ColumnDefinition _sideCol = new(0, GridUnitType.Pixel);
    private readonly ColumnDefinition _sideSplit = new(GridLength.Auto);
    private readonly RowDefinition _sideRow = new(1, GridUnitType.Star) { MinHeight = 100 };
    private readonly RowDefinition _inspRow = new(0, GridUnitType.Pixel);
    private readonly Control[] _panelViews = new Control[Panels.Length];
    private readonly ToggleButton[] _railButtons = new ToggleButton[Panels.Length];
    private readonly ToggleButton _inspectorButton = new();
    private readonly Border _badge = new() { IsVisible = false, CornerRadius = new CornerRadius(8), MinWidth = 16, Height = 16, Padding = new Thickness(4, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
    private readonly TextBlock _badgeText = new() { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid _inspectorHost = new();
    private readonly Grid _sideBox = new();
    private readonly Border _inspectorBox = new Border { BorderThickness = new Thickness(0, 1, 0, 0) }.Use(Border.BackgroundProperty, "Surface").Use(Border.BorderBrushProperty, "Divider");
    private readonly TextBox _treeFilter = new() { PlaceholderText = "Filter" };
    private readonly Control _sideSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 4 }.Use(GridSplitter.BackgroundProperty, "Divider");
    private readonly Control _inspSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Height = 4, HorizontalAlignment = HorizontalAlignment.Stretch }.Use(GridSplitter.BackgroundProperty, "Divider");
    private bool _sideShown, _inspShown;
    private int _unread;
    private double _width = 1280;

    private string ActivePanel => _options.ActivePanel;

    private Control BuildBody()
    {
        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        body.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        body.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        _sideCol.MinWidth = MinSide;
        body.ColumnDefinitions.Add(_sideCol);
        body.ColumnDefinitions.Add(_sideSplit);
        body.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 200 });

        var strip = BuildTabStrip();
        Grid.SetColumnSpan(strip, 3);
        body.Children.Add(strip);
        Place(BuildRail(), 0);

        _panelViews[0] = BuildBrowser();
        _panelViews[1] = BuildSystemTree();
        _panelViews[2] = BuildMessagesPanel();
        _panelViews[3] = BuildAgentPanel();
        foreach (var p in _panelViews) _sideBox.Children.Add(p);
        var left = new Grid();
        left.RowDefinitions.Add(_sideRow);
        left.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        left.RowDefinitions.Add(_inspRow);
        _inspectorBox.MinHeight = 0;
        Grid.SetRow(_inspSplitter, 1);
        Grid.SetRow(_inspectorBox, 2);
        left.Children.Add(_sideBox);
        left.Children.Add(_inspSplitter);
        left.Children.Add(_inspectorBox);
        Place(left, 1);
        Place(_sideSplitter, 2);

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
        Place(viewColumn, 3);

        _inspectorHost.Children.Add(_grid);
        _inspectorHost.Children.Add(_mopInspector);
        _inspectorHost.Children.Add(_systemGrid);
        _inspectorBox.Child = _inspectorHost;

        void Place(Control c, int col)
        {
            Grid.SetColumn(c, col);
            if (col < 3) Grid.SetRow(c, 1);
            else Grid.SetRowSpan(c, 2);
            body.Children.Add(c);
        }

        _treeFilter.TextChanged += (_, _) => _tree.Filter = _treeFilter.Text ?? "";
        Resized += (_, e) =>
        {
            _width = e.ClientSize.Width;
            UpdatePanelLayout();
        };
        UpdatePanels();
        return body;
    }

    private Control BuildRail()
    {
        var rail = new DockPanel { Width = 44 };
        _inspectorButton.IsChecked = _options.InspectorOpen;
        _inspectorButton.Content = Icons.Of("panel.inspector", 22);
        _inspectorButton.Classes.Add("subtle");
        ToolTip.SetTip(_inspectorButton, "Inspector");
        _inspectorButton.Click += (_, _) =>
        {
            _options.InspectorOpen = !_options.InspectorOpen;
            UpdatePanels();
        };
        DockPanel.SetDock(_inspectorButton, Dock.Bottom);
        rail.Children.Add(_inspectorButton);

        var stack = new StackPanel { Spacing = 2, Margin = new Thickness(0, 4) };
        stack.Children.Add(_railTabHost);
        for (var i = 0; i < Panels.Length; i++)
        {
            var name = Panels[i];
            var b = new ToggleButton { Content = Icons.Of("panel." + name.ToLowerInvariant(), 22), HorizontalAlignment = HorizontalAlignment.Center };
            b.Classes.Add("subtle");
            ToolTip.SetTip(b, name);
            b.Click += (_, _) => SetPanel(name);
            _railButtons[i] = b;
            if (name != "Messages") { stack.Children.Add(b); continue; }
            _badge.Child = _badgeText;
            _badge.Use(Border.BackgroundProperty, "Error");
            _badgeText.Use(TextBlock.ForegroundProperty, "Background");
            stack.Children.Add(new Grid { Children = { b, _badge } });
        }
        rail.Children.Add(stack);
        return new Border { Child = rail, BorderThickness = new Thickness(0, 0, 1, 0) }.Use(Border.BackgroundProperty, "SurfaceRaised").Use(Border.BorderBrushProperty, "Divider");
    }

    private Control BuildBrowser()
    {
        _treeFilter.Margin = new Thickness(4);
        var dock = new DockPanel();
        DockPanel.SetDock(_treeFilter, Dock.Top);
        dock.Children.Add(_treeFilter);
        dock.Children.Add(_tree);
        return dock;
    }

    /// <summary>Clicking the active panel's icon collapses the side panel.</summary>
    private void SetPanel(string name)
    {
        _options.ActivePanel = ActivePanel == name ? "" : name;
        if (_options.ActivePanel == "Messages") _unread = 0;
        UpdatePanels();
    }

    private void UpdatePanels()
    {
        for (var i = 0; i < Panels.Length; i++)
        {
            _panelViews[i].IsVisible = ActivePanel == Panels[i];
            _railButtons[i].IsChecked = ActivePanel == Panels[i];
        }
        var libraries = ActivePanel == "Libraries";
        _systemGrid.IsVisible = libraries;
        _grid.IsVisible = !libraries && !_mopShown;
        _mopInspector.IsVisible = !libraries && _mopShown;
        _badge.IsVisible = _unread > 0;
        _badgeText.Text = _unread.ToString();
        _inspectorButton.IsChecked = _options.InspectorOpen;
        UpdatePanelLayout();
    }

    private void UpdatePanelLayout()
    {
        ReadPanelSizes();
        var available = _width - 44 - 8;
        var top = ActivePanel != "";
        var insp = _options.InspectorOpen;
        _options.SidePanelWidth = Math.Max(MinSide, _options.SidePanelWidth);
        _options.InspectorHeight = Math.Max(MinInspectorHeight, _options.InspectorHeight);
        var column = (top || insp) && available - _options.SidePanelWidth >= MinView;
        _sideShown = column && top;
        _inspShown = column && insp;
        _sideCol.Width = new GridLength(column ? _options.SidePanelWidth : 0);
        _sideRow.Height = new GridLength(_sideShown ? 1 : 0, GridUnitType.Star);
        _sideRow.MinHeight = _sideShown ? 100 : 0;
        // Alone in the column the Inspector takes all of it.
        _inspRow.Height = !_inspShown ? new GridLength(0) : _sideShown ? new GridLength(_options.InspectorHeight) : new GridLength(1, GridUnitType.Star);
        _inspRow.MinHeight = _inspShown ? MinInspectorHeight : 0;
        _sideBox.IsVisible = _sideShown;
        _tabStrip.IsVisible = _sideShown;
        _railTabHost.IsVisible = !_sideShown;
        _inspectorBox.IsVisible = _inspShown;
        _sideSplitter.IsVisible = column;
        _inspSplitter.IsVisible = _sideShown && _inspShown;
    }

    private void ReadPanelSizes()
    {
        if (_sideShown || _inspShown) _options.SidePanelWidth = _sideCol.Width.Value;
        if (_sideShown && _inspShown) _options.InspectorHeight = _inspRow.Height.Value;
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

    /// <summary>In Machining the rows of entities and layers are shown read-only.</summary>
    private List<PropertyRow> Locked(object node, List<PropertyRow> rows) =>
        !CadLocked || node is not (Entity or Layer) ? rows : rows.Select(r => new PropertyRow
        {
            Category = r.Category, Name = r.Name, Description = r.Description, Kind = r.Kind, Choices = r.Choices, Advanced = r.Advanced, Get = r.Get,
        }).ToList();

    /// <summary>Shows one node, or the rows common to several nodes of the same type, in the Inspector.</summary>
    private bool _mopShown;

    private void ShowInInspector(IReadOnlyList<object> nodes)
    {
        _mopShown = nodes.Count == 1 && nodes[0] is Mop;
        _mopInspector.Show(_ws, _mopShown ? (Mop)nodes[0] : null, this);
        _grid.IsVisible = !_mopShown && ActivePanel != "Libraries";
        _mopInspector.IsVisible = _mopShown && ActivePanel != "Libraries";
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
        else _grid.Show(null);
    }

    // ------------------------------------------------------------------ status bar

    private readonly ToggleButton _snapGrid = new() { Content = "Grid" };
    private readonly ToggleButton _snapObject = new() { Content = "Snap" };
    private readonly Button _unitsButton = new();
    private readonly TextBlock _zoom = new() { MinWidth = 48, TextAlignment = TextAlignment.Right };
    private readonly Control _busy = Icons.Of("busy", 14);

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
        foreach (var b in new Button[] { _snapGrid, _snapObject, _unitsButton }) b.Classes.Add("subtle");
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
