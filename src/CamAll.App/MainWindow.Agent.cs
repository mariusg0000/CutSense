// WHAT: Starts and stops the agent MCP server with the main window (platform-agent-mcp.md, "Server
// and transport"): off unless the Agent Server Enabled option is set, listening on 127.0.0.1 at the
// configured port. Tool calls run on the UI thread; a call is refused as busy while a dialog or an
// interactive drawing tool is active.
// HOW: The server is started once when the window is built (the option is applied at the next start);
// a taken port is reported in the message log and the application continues without the server.
using System.Net;
using Avalonia.Threading;
using CamAll.Core.Agent;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private AgentSession? _agent;
    private McpServer? _agentServer;

    private void StartAgentServer()
    {
        if (!_options.AgentServerEnabled) return;
        _agent = new AgentSession(_ws, work => Dispatcher.UIThread.InvokeAsync(work), () => OwnedWindows.Count > 0 || _view.Tool is not null);
        var server = new McpServer(_agent, _options.AgentServerPort);
        try
        {
            server.Start();
            _agentServer = server;
            _ws.Log(Severity.Info, $"Agent server listening on 127.0.0.1:{server.Port}.");
        }
        catch (HttpListenerException e)
        {
            server.Dispose();
            _ws.Log(Severity.Warning, $"Agent server not started on port {_options.AgentServerPort}: {e.Message}");
        }
    }
}
