// WHAT: The Agent panel (platform-agent-mcp.md, "Agent panel"): server state (Not listening, Listening,
// Connected, Working), the call being executed, the history of agent calls with the values a change
// overwrote, and a Stop button that cancels the running call like a user edit.
// HOW: Mirrors AgentSession (Current, History, StateChanged); Connected means a client sent a request
// in the last minute, so a timer refreshes the state while the session is quiet.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using CutSense.Core.Agent;

namespace CutSense.App;

public partial class MainWindow
{
    private readonly TextBlock _agentState = new() { FontWeight = Avalonia.Media.FontWeight.SemiBold };
    private readonly TextBlock _agentAction = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button _agentStop = new() { Content = "Stop", IsEnabled = false };
    private readonly ListBox _agentHistory = new();
    private AgentCall? _agentLast;

    private Control BuildAgentPanel()
    {
        _agentStop.Click += (_, _) => _agent?.Stop();
        var head = new StackPanel { Spacing = 4, Margin = new Thickness(6), Children = { _agentState, _agentAction, _agentStop } };
        DockPanel.SetDock(head, Dock.Top);
        RefreshAgentPanel();
        return new DockPanel { Children = { head, _agentHistory } };
    }

    /// <summary>Called once the server is started; the panel is built earlier, with the layout.</summary>
    private void WatchAgent()
    {
        _agent!.StateChanged += RefreshAgentPanel;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => RefreshAgentPanel();
        timer.Start();
        RefreshAgentPanel();
    }

    private void RefreshAgentPanel()
    {
        var state = _agent is null || _agentServer is null ? "Not listening"
            : _agent.Current is not null ? "Working"
            : _agentServer.Connected ? "Connected" : "Listening";
        _agentLamp.Use(Avalonia.Controls.Shapes.Shape.FillProperty, state switch { "Working" => "Warning", "Connected" => "Accent", "Listening" => "Info", _ => "TextMuted" });
        _agentState.Text = state + (_agentServer is null ? "" : $" (127.0.0.1:{_agentServer.Port})");
        _agentAction.Text = _agent?.Current ?? "";
        _agentStop.IsEnabled = _agent?.Current is not null;
        if (_agent is null || _agent.History.LastOrDefault() == _agentLast) return;
        _agentLast = _agent.History.LastOrDefault();
        _agentHistory.Items.Clear();
        foreach (var c in _agent.History.Reverse()) _agentHistory.Items.Add(HistoryItem(c));
    }

    private static ListBoxItem HistoryItem(AgentCall c)
    {
        var text = $"{c.Time:HH:mm:ss}  {c.Tool}  {c.Kind}\n{c.Arguments}";
        if (c.Previous is not null) text += "\nprevious: " + c.Previous;
        var block = new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 12, MaxLines = 8, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
        return new ListBoxItem { Content = block, Padding = new Thickness(6, 2) };
    }
}
