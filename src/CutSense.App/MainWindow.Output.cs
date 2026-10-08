// WHAT: Output workspace gcode panel under the view: status line (none / up to date / out of date),
// Produce button and the last produced gcode as read-only text.
// HOW: The text and the drawing revision it was produced at are session state only (not in the drawing
// file). The panel compares that revision with _ws.Revision on every change and on entering Output.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace CutSense.App;

public partial class MainWindow
{
    private string? _gcodeText;
    private int _gcodeRevision;
    private readonly TextBlock _gcodeStatus = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _gcodeBox = new() { IsReadOnly = true, AcceptsReturn = true, FontFamily = new Avalonia.Media.FontFamily("monospace"), Height = 220 };
    private Control? _outputPanel;

    private Control BuildOutputPanel()
    {
        var produce = new Button { Content = "Produce Gcode", Focusable = false };
        produce.Click += (_, _) => _ = ProduceGcode(null, null);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { produce, _gcodeStatus } };
        var stack = new StackPanel { Spacing = 4, Margin = new Thickness(6), Children = { head, _gcodeBox } };
        _outputPanel = new Border { Child = stack, BorderThickness = new Thickness(0, 1, 0, 0), IsVisible = false }.Use(Border.BorderBrushProperty, "Divider");
        RefreshOutput();
        return _outputPanel;
    }

    private bool GcodeOutOfDate => _gcodeText is not null && _gcodeRevision != _ws.ContentRevision;

    private void RefreshOutput()
    {
        if (_outputPanel is null) return;
        _outputPanel.IsVisible = Workspaces[_workspace].Id == "ws.output";
        _gcodeStatus.Text = _gcodeText is null ? "No gcode produced yet" : GcodeOutOfDate ? "Out of date: the drawing changed since Produce" : "Up to date";
        _gcodeBox.Text = _gcodeText ?? "";
    }
}
