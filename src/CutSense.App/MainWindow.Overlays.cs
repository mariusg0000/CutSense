// WHAT: Floating overlays of the drawing view (ui-stages.md, Active tool in the HUD): the view controls at the
// top right and the command HUD at the bottom centre, shown only while a drawing command runs (prompt,
// coordinate field, Finish, Cancel).
// HOW: The overlays sit in the same Grid as the view and reuse the command table (CommandButton), so
// their checked/enabled state is refreshed by RefreshBar. Overlay buttons are not focusable, so the
// view keeps the keyboard focus; the HUD field takes it only when the user types a coordinate.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private readonly TextBox _promptBox = new() { PlaceholderText = "x, y or @dx, dy", Width = 150 };
    private Border? _hud;
    private readonly ContentControl _hudIcon = new();
    private readonly TextBlock _hudName = new();
    private Button _hudClose = null!;

    private void AddOverlays(Grid host)
    {
        host.Children.Add(ViewControls());
        host.Children.Add(BuildHud());
        host.Children.Add(_toasts);
    }

    /// <summary>Top right of the view: Fit, View, Free View and Display.</summary>
    private Control ViewControls()
    {
        var fit = CommandButton("view.fit");
        var free = CommandButton("view.freeView");
        var stack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children =
            {
                fit,
                MenuButton(new Sub("View", "view.xy", "view.xz", "view.yz", "-", "view.perspective", "-", "view.reset")),
                free,
                MenuButton(new Sub("Display", "view.grid", "view.axis", "-", "view.toolpaths", "view.rapids", "view.cutwidths", "view.stock", "-", "view.filter")),
            },
        };
        foreach (var b in stack.Children.OfType<Button>()) b.Focusable = false;
        return new Border { Child = stack, Padding = new Thickness(3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 8, 0) }
            .Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, "Divider");
    }

    private Control BuildHud()
    {
        _prompt.Margin = new Thickness(0);
        _prompt.IsHitTestVisible = false;
        _prompt.FontSize = 13;
        _prompt.MaxWidth = 380;
        _prompt.TextWrapping = TextWrapping.Wrap;
        _prompt.VerticalAlignment = VerticalAlignment.Center;
        _prompt.Use(TextBlock.ForegroundProperty, "Text");
        var finish = new Button { Content = "Finish", Focusable = false };
        finish.Click += (_, _) => { _view.ToolKey("Enter"); _view.Focus(); };
        ToolTip.SetTip(finish, "Confirm (Enter)");
        var cancel = new Button { Content = "Cancel", Focusable = false };
        cancel.Click += (_, _) => { _view.Escape(); _view.Focus(); };
        ToolTip.SetTip(cancel, "Cancel (Esc)");
        _hudIcon.VerticalAlignment = VerticalAlignment.Center;
        _hudName.FontWeight = FontWeight.SemiBold;
        _hudName.VerticalAlignment = VerticalAlignment.Center;
        _hudName.Use(TextBlock.ForegroundProperty, "Text");
        _hudClose = new Button { Content = "Close", Focusable = false };
        _hudClose.Click += (_, _) => { _view.ToolKey("C"); _view.Focus(); };
        ToolTip.SetTip(_hudClose, "Close the polyline (C)");
        // Two rows keep the HUD inside narrow views: what the tool asks, then input and buttons.
        var row = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _hudIcon, _hudName, _prompt } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Children = { _promptBox, _hudClose, finish, cancel } },
            },
        };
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
        // Prompts start with the tool name ("Polyline: ..."); the name is styled apart.
        var prompt = _view.Tool?.Prompt ?? "";
        var split = prompt.IndexOf(": ", StringComparison.Ordinal);
        _hudName.Text = split > 0 ? prompt[..split] : "";
        _prompt.Text = split > 0 ? prompt[(split + 2)..] : prompt;
        var id = _view.Tool is { } t ? _cmds.FirstOrDefault(c => c.Value.Title == Translations.T(t.Name)).Key : null;
        _hudIcon.Content = id is not null ? Icons.Of(id, 16) : null;
        _hudClose.IsVisible = _view.Tool is PolylineTool;
        _promptBox.IsVisible = _view.Tool is not PickSourcesTool;
    }
}
