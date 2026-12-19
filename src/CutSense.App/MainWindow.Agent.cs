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
using CutSense.Core.Model;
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
        _agent.Register(ReadTools.Read("screenshot", "PNG rendered offscreen with its own camera; the user's view is never changed. " +
            "Parameters: ids (entity IDs as integers, entity:N references or entity:A..B ranges), frame (\"view\" to keep the user's framing at the requested size, \"all\" to fit the whole drawing, or \"ids\" to fit the ids entities; default \"ids\" when ids is given, else \"view\"), " +
            "highlight (draw the ids entities highlighted; default true when ids is given), annotate (draw coordinate ticks, origin, scale bar and, with labels, entity number labels; default true), labels (entity number labels when annotate is true; default true), size ([width,height] in pixels, default [1024,768], each side 64..2048). " +
            "Returns width, height, image_png (base64 PNG) and view {min_x, min_y, max_x, max_y, px_per_unit, units} with the visible model rectangle for a top orthographic view; otherwise view is null and projection is \"perspective\" or \"orthographic\". When annotate is true, also returns labeled (number of entity labels drawn; 0 when labels is false) and labels_omitted (true when labels were limited to the requested ids entities).",
            ReadTools.Schema(
                ReadTools.P("ids", "array", "Entity IDs (integers), entity:N references or entity:A..B ranges to frame and optionally highlight.",
                    items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") }),
                ReadTools.P("frame", "string", "Framing: \"view\" (the user's framing), \"all\" (whole drawing) or \"ids\" (the ids entities); default \"ids\" when ids is given, else \"view\".", ScreenshotFrames),
                ReadTools.P("highlight", "boolean", "Highlight the ids entities; default true when ids is given, otherwise nothing is highlighted."),
                ReadTools.P("annotate", "boolean", "Draw coordinate ticks, origin, scale bar and, with labels, entity number labels; default true."),
                ReadTools.P("labels", "boolean", "Draw entity number labels when annotate is true; default true. false keeps ticks, origin and scale bar."),
                ReadTools.P("size", "array", "Image size [width,height] in pixels; default [1024,768], each side 64..2048.", items: ReadTools.ItemSchema("integer"), def: new JsonArray(1024, 768))), Screenshot, "Take screenshot"));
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

    private static readonly string[] ScreenshotFrames = { "view", "all", "ids" };

    private JsonObject Screenshot(Workspace ws, JsonObject args)
    {
        var hasIds = args["ids"] is not null;
        var entities = hasIds ? CadTools.Entities(ws, args, "ids") : new List<Entity>();
        var frame = args["frame"]?.GetValue<string>() ?? (hasIds ? "ids" : "view");
        if (!ScreenshotFrames.Contains(frame)) throw new ArgumentException("frame must be view, all or ids.");
        if (frame == "ids" && !hasIds) throw new ArgumentException("frame \"ids\" requires ids.");
        var highlight = args["highlight"]?.GetValue<bool>() ?? hasIds;
        var annotate = args["annotate"]?.GetValue<bool>() ?? true;
        var labels = args["labels"]?.GetValue<bool>() ?? true;
        var (width, height) = ScreenshotSize(args);
        var entitiesBox = entities.Aggregate(Box3.Empty, (b, e) => b.Union(e.Extents()));
        if (frame == "ids" && entitiesBox.IsEmpty) throw new ArgumentException("No entity with those ids.");

        using var view = new ViewportControl(ws, _options);
        var camera = _view.Camera;
        view.Camera.Rotation = camera.Rotation;
        view.Camera.Scale = camera.Scale;
        view.Camera.Target = camera.Target;
        view.Camera.Perspective = camera.Perspective;
        view.Camera.FocalLength = camera.FocalLength;
        view.Camera.Width = camera.Width;
        view.Camera.Height = camera.Height;
        view.ShowAxis = _view.ShowAxis;
        view.Filter = _view.Filter;
        view.FreeView = _view.FreeView;
        foreach (var mop in _view.SelectedMops) view.SelectedMops.Add(mop);
        if (highlight && entities.Count > 0) view.Highlight = entities;
        view.Measure(new Size(width, height));
        view.Arrange(new Rect(0, 0, width, height));
        switch (frame)
        {
            case "view": view.Camera.Resize(width, height); break;
            case "all": view.ZoomFit(); break;
            case "ids": view.ZoomTo(entitiesBox); break;
        }
        if (annotate)
            view.Annotation = ViewAnnotation.Layout(view.Camera, _options.GridFor(ws.Drawing.Units).Major, ws.Drawing.Units, ws.Drawing.VisibleEntities, entities, labels);

        var size = new PixelSize(width, height);
        using var bitmap = new RenderTargetBitmap(size);
        bitmap.Render(view);
        using var stream = new MemoryStream();
        bitmap.Save(stream);
        var result = new JsonObject
        {
            ["width"] = size.Width,
            ["height"] = size.Height,
            ["image_png"] = Convert.ToBase64String(stream.ToArray()),
        };
        if (annotate)
        {
            result["labeled"] = view.Annotation!.LabeledCount;
            result["labels_omitted"] = view.Annotation.LabelsOmitted;
        }
        if (view.Camera.VisibleRect() is { } rect)
        {
            result["view"] = new JsonObject
            {
                ["min_x"] = rect.MinX,
                ["min_y"] = rect.MinY,
                ["max_x"] = rect.MaxX,
                ["max_y"] = rect.MaxY,
                ["px_per_unit"] = view.Camera.Scale,
                ["units"] = ws.Drawing.Units == Units.Inch ? "inch" : "mm",
            };
        }
        else
        {
            result["view"] = null;
            result["projection"] = view.Camera.Perspective ? "perspective" : "orthographic";
        }
        return result;
    }

    private static (int Width, int Height) ScreenshotSize(JsonObject args)
    {
        if (args["size"] is null) return (1024, 768);
        var size = args["size"] as JsonArray;
        var width = size is { Count: 2 } ? size[0]?.GetValue<int>() ?? 0 : 0;
        var height = size is { Count: 2 } ? size[1]?.GetValue<int>() ?? 0 : 0;
        if (size is not { Count: 2 } || width is < 64 or > 2048 || height is < 64 or > 2048)
            throw new ArgumentException("size must be [width,height] with each side between 64 and 2048.");
        return (width, height);
    }
}
