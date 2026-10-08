// WHAT: The tab strip above the left panel (ui-workspace.md, Tab strip and Active Tool): one tab per workspace plus the
// Active Tool button; with the side panel hidden the same buttons appear as icons at the top of the rail.
// HOW: Strip and rail buttons are two views of the same state (_workspace, _lastCommand); SetWorkspace, Run and RefreshBar
// call UpdateTabs. The Active Tool menu is the "All tools" content of the current workspace.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Session;
using Avalonia.Controls.Primitives;

namespace CutSense.App;

public partial class MainWindow
{
    private readonly string?[] _lastCommand = new string?[Workspaces.Length];
    private readonly List<ToggleButton> _stripTabs = new(), _railTabs = new();
    private readonly List<ToggleButton> _stripSim = new(), _railSim = new();
    private readonly List<Button> _activeTools = new();
    private readonly List<TextBlock> _activeToolTexts = new();
    private readonly List<ContentControl> _activeToolIcons = new();
    private readonly StackPanel _railTabHost = new() { Spacing = 2, Margin = new Thickness(0, 4, 0, 6) };
    private readonly Control _tabStrip = new Border { BorderThickness = new Thickness(0, 0, 1, 1) }.Use(Border.BackgroundProperty, "SurfaceRaised").Use(Border.BorderBrushProperty, "Divider");

    private Control BuildTabStrip()
    {
        var grid = new UniformGrid { Rows = 1 };
        for (var i = 0; i < Workspaces.Length; i++) grid.Children.Add(TabButton(i, false));
        grid.Children.Add(SimButton(false));
        grid.Children.Add(ActiveToolButton(false));
        ((Border)_tabStrip).Child = grid;

        for (var i = 0; i < Workspaces.Length; i++) _railTabHost.Children.Add(TabButton(i, true));
        _railTabHost.Children.Add(SimButton(true));
        _railTabHost.Children.Add(ActiveToolButton(true));
        _railTabHost.Children.Add(new Border { Height = 1, Margin = new Thickness(6, 2) }.Use(Border.BackgroundProperty, "Divider"));
        UpdateTabs();
        return _tabStrip;
    }

    private ToggleButton TabButton(int index, bool rail)
    {
        var ws = Workspaces[index];
        var b = new ToggleButton { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
        b.Classes.Add("subtle");
        if (rail) b.Content = Icons.Of(ws.Id, 22);
        else b.Content = Stacked(Icons.Of(ws.Id, 20), ws.Title);
        ToolTip.SetTip(b, ws.Title + " (" + GestureText(_cmds[ws.Id].Gesture) + ")");
        b.Click += (_, _) => SetWorkspace(index);
        (rail ? _railTabs : _stripTabs).Add(b);
        return b;
    }

    private ToggleButton SimButton(bool rail)
    {
        var b = new ToggleButton { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
        b.Classes.Add("subtle");
        b.Content = rail ? Icons.Of("ws.sim", 22) : Stacked(Icons.Of("ws.sim", 20), "Sim");
        ToolTip.SetTip(b, "Simulate (Ctrl+D4)");
        b.Click += (_, _) => { if (_simMode) LeaveSimulator(); else Run("sim.open"); UpdateTabs(); };
        (rail ? _railSim : _stripSim).Add(b);
        return b;
    }

    private Button ActiveToolButton(bool rail)
    {
        var b = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
        b.Classes.Add("subtle");
        var icon = new ContentControl { HorizontalAlignment = HorizontalAlignment.Center, Height = 20 };
        var text = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center };
        if (rail) b.Content = icon;
        else b.Content = new StackPanel { Spacing = 1, Children = { new TextBlock { Text = "Active Tool", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted"), icon, text } };
        var flyout = new MenuFlyout();
        b.AddHandler(InputElement.PointerPressedEvent, (_, _) => FillAllTools(flyout), Avalonia.Interactivity.RoutingStrategies.Tunnel); // filled before the flyout opens: items added in Opening are not measured
        b.Flyout = flyout;
        _activeTools.Add(b);
        _activeToolIcons.Add(icon);
        _activeToolTexts.Add(text);
        return b;
    }

    private static Control Stacked(Control icon, string label) => new StackPanel
    {
        Spacing = 2,
        Children =
        {
            new ContentControl { Content = icon, HorizontalAlignment = HorizontalAlignment.Center },
            new TextBlock { Text = label, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center },
        },
    };

    /// <summary>Checks the current tab and shows the last command of the current tab in the Active Tool buttons.</summary>
    private void UpdateTabs()
    {
        if (_stripTabs.Count == 0) return; // the header is built before the body
        for (var i = 0; i < Workspaces.Length; i++)
        {
            _stripTabs[i].IsChecked = i == _workspace && !_simMode;
            _railTabs[i].IsChecked = i == _workspace && !_simMode;
        }
        foreach (var b in _stripSim.Concat(_railSim)) b.IsChecked = _simMode;
        var id = _lastCommand[_workspace];
        var cmd = id is null ? null : _cmds[id];
        var tip = "Active Tool: " + (cmd?.Title ?? "None");
        for (var i = 0; i < _activeTools.Count; i++)
        {
            _activeToolIcons[i].Content = id is null ? null : Icons.Of(id, 20);
            _activeToolTexts[i].Text = cmd is null ? "None" : ShortLabel(cmd.Title);
            ToolTip.SetTip(_activeTools[i], tip);
            _activeTools[i].Classes.Set("active", cmd is not null && _view.Tool is { } t && Translations.T(t.Name) == cmd.Title);
        }
    }

    /// <summary>Remembers the command as the tab's Active Tool; workspace switches and search are not tools.</summary>
    private void RememberLastCommand(string id)
    {
        if (id.StartsWith("ws.") || id == "search.open") return;
        _lastCommand[_workspace] = id;
        UpdateTabs();
    }
}
