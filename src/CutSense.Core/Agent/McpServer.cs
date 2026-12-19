// WHAT: Minimal MCP server over HTTP on the loopback interface (platform-agent-mcp.md, "Server and
// transport"): JSON-RPC 2.0 requests are POSTed to the root path, answered with a JSON body; the
// methods are initialize, ping, tools/list and tools/call. Requests whose Host or Origin header is not
// local are refused with 403, so web pages cannot reach it.
// HOW: HttpListener bound to 127.0.0.1 and localhost only; no sessions, no streaming, no batching
// (none are needed for tools). Each tool result is the JSON text of the object the AgentSession returns;
// `isError` is true only for the `error` and `blocked` kinds (`ok`, `user_changes`, `document_changed`,
// `busy`, `interrupted` and `not_saved` are not errors).
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace CutSense.Core.Agent;

public sealed class McpServer : IDisposable
{
    private static readonly string[] Versions = { "2025-06-18", "2025-03-26", "2024-11-05" };

    // WHAT: Instructions returned by `initialize`, telling the client how to work on the open document.
    private const string Instructions =
        "CutSense MCP server: you edit the CAD/CAM document open in the CutSense GUI while a human watches and may edit at any time.\n" +
        "Workflow: get_document (overview) -> look: render_svg or screenshot, list_entities, get_object -> learn names and formats: describe -> change: create_entities, set_properties, edit_entities, organize, delete, create_mop -> check: the result's bbox and affected objects, measure, validate -> generate_toolpaths -> post.\n" +
        "References: entity:N, group:N, layer:N, part:N, mop:N, machining, document, tool_library:Name, tool:Library/Index, preset_library:Name, preset:Library/Name. IDs are stable. Entity reference lists in results write runs of 3 or more consecutive IDs as entity:A..B; inputs taking entity IDs accept the same form.\n" +
        "Units: drawing units (get_document.units); points are [x, y] or [x, y, z] (z defaults to 0); Polyline and Region points may add a bulge: [x, y, z, bulge]; angles in degrees.\n" +
        "Many generated entities: write them as a JSON array to a UTF-8 file and call create_entities with path instead of entities.\n" +
        "screenshot returns the PNG as an MCP image block; if your client cannot show images, use render_svg.\n" +
        "Result kinds: ok; user_changes (the user edited the document, your tool did NOT run: read the diff, then retry if still wanted); document_changed (another document is active, tool did not run: call get_document); busy (a dialog or interactive tool is open: retry later); interrupted (the user edited during the call, no change applied: read the diff); not_saved (post cancelled by the user); blocked (not allowed: gcode text, scripts, NC File); error (fix the arguments).\n" +
        "Each document change is one undo step named \"Agent: <tool>\"; undo_agent_step undoes only your last step. Library edits (manage_library) are not undoable.\n" +
        "You never read or write gcode: post writes the file chosen by the application and returns statistics only.";
    private readonly AgentSession _session;
    private readonly HttpListener _listener = new();

    public McpServer(AgentSession session, int port)
    {
        _session = session;
        Port = port;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Prefixes.Add($"http://localhost:{port}/");
    }

    public int Port { get; }

    /// <summary>True while a client has sent a request in the last minute (the panel's Connected state).</summary>
    public bool Connected => Environment.TickCount64 - Interlocked.Read(ref _lastRequest) < 60_000;
    private long _lastRequest = -60_000;
    public bool Listening => _listener.IsListening;

    /// <summary>Starts accepting requests; throws HttpListenerException when the port is taken.</summary>
    public void Start()
    {
        _listener.Start();
        _ = Task.Run(AcceptLoop);
    }

    public void Dispose()
    {
        if (_listener.IsListening) _listener.Stop();
        _listener.Close();
    }

    private async Task AcceptLoop()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = Task.Run(() => Handle(ctx));
        }
    }

    private async Task Handle(HttpListenerContext ctx)
    {
        var res = ctx.Response;
        try
        {
            if (!IsLocal(ctx.Request.Headers["Host"], hostOnly: true) || !IsLocal(ctx.Request.Headers["Origin"], hostOnly: false))
            {
                res.StatusCode = 403;
                return;
            }
            if (ctx.Request.HttpMethod != "POST")
            {
                res.StatusCode = 405;
                return;
            }
            Interlocked.Exchange(ref _lastRequest, Environment.TickCount64);
            string body;
            using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = await reader.ReadToEndAsync();
            JsonObject? request;
            try { request = JsonNode.Parse(body) as JsonObject; }
            catch (System.Text.Json.JsonException) { request = null; }
            if (request is null)
            {
                await Write(res, Error(null, -32700, "Parse error"));
                return;
            }
            var reply = await Dispatch(request);
            if (reply is null) res.StatusCode = 202;
            else await Write(res, reply);
        }
        catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException) { }
        finally
        {
            try { res.Close(); } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { }
        }
    }

    /// <summary>True when the header is absent or names a loopback host; Origin carries a scheme, Host does not.</summary>
    private static bool IsLocal(string? value, bool hostOnly)
    {
        if (string.IsNullOrEmpty(value)) return hostOnly ? false : true;
        var text = hostOnly ? "http://" + value : value;
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            && uri.Host is "127.0.0.1" or "localhost" or "[::1]";
    }

    private async Task<JsonObject?> Dispatch(JsonObject request)
    {
        var id = request["id"]?.DeepClone();
        var method = request["method"]?.GetValue<string>();
        if (id is null) return null; // notification
        var args = request["params"] as JsonObject;
        switch (method)
        {
            case "initialize":
                var asked = args?["protocolVersion"]?.GetValue<string>();
                return Reply(id, new JsonObject
                {
                    ["protocolVersion"] = asked is not null && Versions.Contains(asked) ? asked : Versions[0],
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = "cutsense", ["version"] = "1" },
                    ["instructions"] = Instructions,
                });
            case "ping":
                return Reply(id, new JsonObject());
            case "tools/list":
                return Reply(id, new JsonObject { ["tools"] = _session.ListTools() });
            case "tools/call":
                var name = args?["name"]?.GetValue<string>();
                if (name is null) return Error(id, -32602, "Missing tool name");
                var result = (JsonObject)await _session.CallAsync(name, args!["arguments"] as JsonObject ?? new JsonObject());
                // A result field `image_png` (base64) travels as an MCP image block, not inside the text.
                var content = new JsonArray();
                var image = result["image_png"]?.GetValue<string>();
                result.Remove("image_png");
                content.Add(new JsonObject { ["type"] = "text", ["text"] = result.ToJsonString() });
                if (image is not null) content.Add(new JsonObject { ["type"] = "image", ["data"] = image, ["mimeType"] = "image/png" });
                return Reply(id, new JsonObject { ["content"] = content, ["isError"] = result["kind"]?.GetValue<string>() is "error" or "blocked" });
            default:
                return Error(id, -32601, "Method not found");
        }
    }

    private static JsonObject Reply(JsonNode id, JsonObject result) => new() { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };

    private static JsonObject Error(JsonNode? id, int code, string message) =>
        new() { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };

    private static async Task Write(HttpListenerResponse res, JsonObject reply)
    {
        var bytes = Encoding.UTF8.GetBytes(reply.ToJsonString());
        res.ContentType = "application/json";
        res.ContentLength64 = bytes.Length;
        await res.OutputStream.WriteAsync(bytes);
    }
}
