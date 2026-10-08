// WHAT: Floating overlays of the drawing view (ui-workspace.md, Main window layout 5): the
// configurable toolbox on the left edge (Options.Toolboxes, plus an "All tools" dropdown), the view controls at the top right, and the command HUD at the bottom
// centre, shown only while a drawing command runs (prompt, coordinate field, Finish, Cancel).
// HOW: The overlays sit in the same Grid as the view and reuse the command table (CommandButton), so
// their checked/enabled state is refreshed by RefreshBar. The toolbox wraps into further columns when the
// view is too short. Overlay buttons are not focusable, so the
// view keeps the keyboard focus; the HUD field takes it only when the user types a coordinate.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CamAll.App;

public partial class MainWindow
{
    private static readonly string[] ViewTools =
    {
        "view.fit", "view.xy", "view.xz", "view.yz", "view.perspective", "view.grid", "view.axis", "view.toolpaths", "view.stock",
    };

    private readonly TextBox _promptBox = new() { PlaceholderText = "x, y or @dx, dy", Width = 150 };
    private Border? _hud;

    private void AddOverlays(Grid host)
    {
        host.Children.Add(BuildToolbox());
        host.Children.Add(Floating(ViewTools, Orientation.Horizontal, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, 8, 8, 0)));
        host.Children.Add(BuildHud());
        host.Children.Add(_toasts);
    }

    private readonly WrapPanel _toolbox = new() { Orientation = Orientation.Vertical, ItemSpacing = 2, LineSpacing = 2 };
    private readonly List<Button> _toolboxButtons = new();

    private Control BuildToolbox()
    {
        FillToolbox();
        return new Border { Child = _toolbox, Padding = new Thickness(3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 8, 0, 8) }
            .Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, "Divider");
    }

    /// <summary>The toolbox list of the current workspace.</summary>
    private List<string> ToolboxIds => _options.Toolboxes[Workspaces[_workspace].Id];

    /// <summary>Rebuilds the toolbox buttons from the current workspace list; ids no longer in the command table (plugins) are skipped.</summary>
    private void RebuildToolbox()
    {
        _barButtons.RemoveAll(b => _toolboxButtons.Contains(b.Button));
        FillToolbox();
        RefreshBar();
    }

    private void FillToolbox()
    {
        _toolbox.Children.Clear();
        _toolboxButtons.Clear();
        foreach (var id in ToolboxIds.Where(_cmds.ContainsKey))
        {
            var b = CommandButton(id);
            b.Focusable = false;
            AttachToolboxMenu(b, id);
            _toolboxButtons.Add(b);
            _toolbox.Children.Add(b);
        }
        _toolbox.Children.Add(AddToolButton());
        _toolbox.Children.Add(AllToolsButton());
    }

    private Button AllToolsButton()
    {
        var b = new Button { Content = Icons.Of("app.more", 18), Focusable = false };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, "All tools");
        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) => FillAllTools(flyout);
        b.Flyout = flyout;
        return b;
    }

    /// <summary>All tools content: the current workspace's groups (plus Plugins on the last), then the application menus.</summary>
    private void FillAllTools(MenuFlyout flyout)
    {
        flyout.Items.Clear();
        var groups = Workspaces[_workspace].Groups;
        var subs = groups.Select(g => (object)new Sub(g.Caption, g.Items));
        if (_workspace == Workspaces.Length - 1 && _pluginIds.Count > 0) subs = subs.Append(new Sub("Plugins", _pluginIds.Cast<object>().ToArray()));
        foreach (var s in subs) flyout.Items.Add(ToMenuItem((Sub)s));
        flyout.Items.Add(new Separator());
        foreach (var sub in AppMenuSpec().OfType<Sub>().Where(s => s.Title != "Recent Files")) flyout.Items.Add(ToMenuItem(sub));
        RefreshMenu(flyout.Items);
    }

    private Control Floating(string[] ids, Orientation orientation, HorizontalAlignment h, VerticalAlignment v, Thickness margin)
    {
        var stack = new StackPanel { Orientation = orientation, Spacing = 2 };
        foreach (var id in ids)
        {
            var b = CommandButton(id);
            b.Focusable = false;
            stack.Children.Add(b);
        }
        return new Border { Child = stack, Padding = new Thickness(3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), HorizontalAlignment = h, VerticalAlignment = v, Margin = margin }
            .Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, "Divider");
    }

    private Control BuildHud()
    {
        _prompt.Margin = new Thickness(0);
        _prompt.IsHitTestVisible = false;
        _prompt.FontSize = 13;
        _prompt.MaxWidth = 300;
        _prompt.TextTrimming = TextTrimming.CharacterEllipsis;
        _prompt.VerticalAlignment = VerticalAlignment.Center;
        _prompt.Use(TextBlock.ForegroundProperty, "Text");
        var finish = new Button { Content = "Finish", Focusable = false };
        finish.Click += (_, _) => { _view.ToolKey("Enter"); _view.Focus(); };
        ToolTip.SetTip(finish, "Confirm (Enter)");
        var cancel = new Button { Content = "Cancel", Focusable = false };
        cancel.Click += (_, _) => { _view.Escape(); _view.Focus(); };
        ToolTip.SetTip(cancel, "Cancel (Esc)");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _prompt, _promptBox, finish, cancel } };
        _hud = new Border { Child = row, Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12), IsVisible = false }
            .Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, "Divider");
        _promptBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if (!_view.ToolType(_promptBox.Text ?? "")) Notice("Not understood: " + _promptBox.Text);
                _promptBox.Text = "";
                e.Handled = true;
                _view.Focus();
            }
            else if (e.Key == Key.Escape) { _promptBox.Text = ""; _view.Focus(); e.Handled = true; }
        };
        return _hud;
    }

    private void RefreshHud()
    {
        if (_hud is null) return;
        _hud.IsVisible = _view.Tool is not null;
        _prompt.Text = _view.Tool?.Prompt ?? "";
    }
}
