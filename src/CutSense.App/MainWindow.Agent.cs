// WHAT: Starts the agent MCP server with the main window (platform-agent-mcp.md, "Server
// and transport"): always on while the window runs, listening on 127.0.0.1 at the configured port.
// Tool calls run on the UI thread; a call is refused as busy while a dialog or an interactive
// drawing tool is active.
// HOW: The server is started once when the window is built; a taken port is reported in the
// message log and the application continues without the server.
using System.Net;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private AgentSession? _agent;
    private McpServer? _agentServer;

    private void StartAgentServer()
    {
        _agent = new AgentSession(_ws, work => Dispatcher.UIThread.InvokeAsync(work), () => OwnedWindows.Count > 0 || _view.Tool is not null);
        ReadTools.Register(_agent);
        CadTools.Register(_agent, entities => _view.ZoomTo(entities.Aggregate(Box3.Empty, (b, e) => b.Union(e.Extents()))));
        CamTools.Register(_agent, ChooseSavePath);
        DescribeTool.Register(_agent);
        CheckTools.Register(_agent);
        SvgTool.Register(_agent);
        _agent.Register(ReadTools.Read("screenshot", "PNG of the live view (a display setting, not the document). Returns width, height and the base64 image_png.",
            ReadTools.Schema(
                ReadTools.P("ids", "array", "Entity IDs to frame (the view zooms to them); omit to use zoom or the current view.", items: ReadTools.ItemSchema("integer")),
                ReadTools.P("zoom", "string", "\"fit\" to frame the whole drawing, or a numeric zoom factor as a string (e.g. \"2\"); ignored when ids is given.")), Screenshot, "Take screenshot"));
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
        WatchAgent();
    }

    /// <summary>The Save dialog for an unsaved document that the agent wants to post; null when cancelled.</summary>
    private async Task<string?> ChooseSavePath()
    {
        var name = (_ws.Drawing.Name == "" ? "Untitled" : _ws.Drawing.Name) + ".cts";
        var path = await Dialogs.SaveFile(this, "Save", name, _options.LastFolder, NativeFilter);
        if (path is not null && !path.EndsWith(".cts", StringComparison.OrdinalIgnoreCase)) path += ".cts";
        return path;
    }

    private JsonObject Screenshot(Workspace ws, JsonObject args)
    {
        if (args["ids"] is JsonArray ids)
        {
            var want = ids.Select(i => i!.GetValue<int>()).ToHashSet();
            var box = ws.Drawing.AllEntities.Where(e => want.Contains(e.Id)).Aggregate(Box3.Empty, (b, e) => b.Union(e.Extents()));
            if (box.IsEmpty) throw new ArgumentException("No entity with those ids.");
            _view.ZoomTo(box);
        }
        else if (args["zoom"]?.ToString() is { } zoom)
        {
            if (zoom == "fit") _view.ZoomFit();
            else _view.Zoom(double.Parse(zoom, System.Globalization.CultureInfo.InvariantCulture));
        }
        var size = new PixelSize(Math.Max((int)_view.Bounds.Width, 1), Math.Max((int)_view.Bounds.Height, 1));
        using var bitmap = new RenderTargetBitmap(size);
        bitmap.Render(_view);
        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return new JsonObject { ["width"] = size.Width, ["height"] = size.Height, ["image_png"] = Convert.ToBase64String(stream.ToArray()) };
    }
}
