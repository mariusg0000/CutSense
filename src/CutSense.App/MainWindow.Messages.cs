// WHAT: The Messages tab of the bottom panel (ui-stages.md, Project and Properties panels; ui-workspace.md, Messages and notifications): timestamped messages with a
// severity icon, a severity filter, Copy and Clear, plus the notifications at the lower right of the
// view for errors and warnings.
// HOW: The workspace keeps the message list; this file mirrors it into a ListBox through the filter.
// A notification closes after 6 s unless it is an error; clicking it opens the panel at its message.
// Unread errors and warnings (not shown while the panel is open) feed the status-bar badge.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private const int MaxToasts = 4;
    private readonly ListBox _messages = new();
    private readonly ToggleButton[] _severityFilter = new ToggleButton[3];
    private readonly StackPanel _toasts = new() { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 12, 12), MaxWidth = 340 };

    private Control BuildMessagesPanel()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(4) };
        foreach (var s in Enum.GetValues<Severity>())
        {
            var b = new ToggleButton { Content = Icons.Of("sev." + s.ToString().ToLowerInvariant(), 16), IsChecked = true };
            b.Classes.Add("subtle");
            ToolTip.SetTip(b, "Show " + s.ToString().ToLowerInvariant() + " messages");
            b.IsCheckedChanged += (_, _) => RebuildMessages();
            _severityFilter[(int)s] = b;
            bar.Children.Add(b);
        }
        var copy = IconButton("edit.copy", "Copy the shown messages", CopyMessages);
        var clear = IconButton("tools.clearMessages", "Clear messages", ClearMessages);
        var tools = new DockPanel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { copy, clear } }, bar } };
        DockPanel.SetDock(tools.Children[0], Dock.Right);
        DockPanel.SetDock(tools, Dock.Top);
        _messages.SelectionChanged += (_, _) =>
        {
            if (_messages.SelectedItem is ListBoxItem { Tag: Message { Mop: { } mop } }) _tree.Select(mop, clear: true);
        };
        return new DockPanel { Children = { tools, _messages } };
    }

    private static Button IconButton(string icon, string tip, Action click)
    {
        var b = new Button { Content = Icons.Of(icon, 16), Focusable = false };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    private bool Shown(Message m) => _severityFilter[(int)m.Severity].IsChecked == true;

    private void RebuildMessages()
    {
        _messages.Items.Clear();
        foreach (var m in _ws.Messages.Where(Shown)) _messages.Items.Add(MessageItem(m));
        if (_messages.Items.Count > 0) _messages.ScrollIntoView(_messages.Items.Count - 1);
    }

    private static string SeverityToken(Severity s) => s switch { Severity.Error => "Error", Severity.Warning => "Warning", _ => "Info" };

    private static ListBoxItem MessageItem(Message m)
    {
        var icon = Icons.Of("sev." + m.Severity.ToString().ToLowerInvariant(), 14);
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 2, 0, 0);
        icon.Use(TemplatedControl.ForegroundProperty, SeverityToken(m.Severity));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = $"{m.Time:HH:mm:ss}", FontSize = 12, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        row.Children.Add(new TextBlock { Text = m.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 900 });
        return new ListBoxItem { Content = row, Tag = m, Padding = new Thickness(6, 2) };
    }

    private void AddMessage(Message m)
    {
        if (Shown(m))
        {
            _messages.Items.Add(MessageItem(m));
            _messages.ScrollIntoView(_messages.Items.Count - 1);
        }
        if (m.Severity == Severity.Info) return;
        if (!BottomShown("Messages"))
        {
            _unread++;
            UpdatePanels();
        }
        ShowToast(m);
    }

    private void ClearMessages()
    {
        _ws.ClearMessages();
        _messages.Items.Clear();
        _toasts.Children.Clear();
        _unread = 0;
        UpdatePanels();
    }

    private void CopyMessages()
    {
        var text = string.Join("\n", _ws.Messages.Where(Shown).Select(m => $"{m.Time:HH:mm:ss} {m.Severity,-7} {m.Text}"));
        _ = TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text);
    }

    private void ShowToast(Message m)
    {
        var close = new Button { Content = Icons.Of("toast.close", 12), Padding = new Thickness(2), MinWidth = 20, MinHeight = 20, VerticalAlignment = VerticalAlignment.Top, Focusable = false };
        close.Classes.Add("subtle");
        var icon = Icons.Of("sev." + m.Severity.ToString().ToLowerInvariant(), 16);
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 2, 0, 0);
        icon.Use(TemplatedControl.ForegroundProperty, SeverityToken(m.Severity));
        var text = new TextBlock { Text = m.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 250, MaxHeight = 60, TextTrimming = TextTrimming.CharacterEllipsis };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { icon, text, close } };
        var toast = new Border
        {
            Child = row, Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
        }.Use(Border.BackgroundProperty, "Overlay").Use(Border.BorderBrushProperty, SeverityToken(m.Severity));
        ToolTip.SetTip(toast, "Open in Messages");
        DispatcherTimer? timer = null;
        void Dismiss()
        {
            timer?.Stop();
            _toasts.Children.Remove(toast);
        }
        close.Click += (_, e) => Dismiss();
        toast.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual v && v.FindAncestorOfType<Button>() is not null) return;
            Dismiss();
            OpenMessage(m);
        };
        if (m.Severity != Severity.Error)
        {
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            timer.Tick += (_, _) => Dismiss();
            timer.Start();
        }
        _toasts.Children.Add(toast);
        while (_toasts.Children.Count > MaxToasts) _toasts.Children.RemoveAt(0);
    }

    /// <summary>Opens the Messages panel and selects `m` (resetting the filter if it hides the message).</summary>
    private void OpenMessage(Message m)
    {
        _options.MessagesOpen = true;
        _bottomTab = "Messages";
        _unread = 0;
        if (!Shown(m)) _severityFilter[(int)m.Severity].IsChecked = true;
        UpdatePanels();
        _messages.SelectedItem = _messages.Items.OfType<ListBoxItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, m));
        if (_messages.SelectedItem is { } item) _messages.ScrollIntoView(item);
    }
}
