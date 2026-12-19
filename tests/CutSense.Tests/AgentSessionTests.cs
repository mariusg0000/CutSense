// WHAT: Tests of the agent call pipeline and the MCP transport (platform-agent-mcp.md, "Server and
// transport", "Live execution and user priority", "Change detection and diff", "Gcode exclusion").
// HOW: A fake tool changes the first circle; user edits are simulated by changing the Workspace
// directly. The HTTP tests use a real server on a free loopback port and an HttpClient as the client.
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CutSense.Core.Agent;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class AgentSessionTests
{
    private static (Workspace Ws, AgentSession Session, CircleEntity Circle) Setup(Func<bool>? busy = null)
    {
        var ws = new Workspace();
        var circle = new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 10 };
        ws.Drawing.AddEntity(circle);
        var session = new AgentSession(ws, work => work(), busy);
        session.Register(AgentTool.Sync("set_diameter", "Sets the diameter.", new JsonObject(), (ctx, args) =>
        {
            var d = double.Parse(args["value"]!.ToJsonString(), CultureInfo.InvariantCulture);
            ctx.Workspace.Set("Diameter", () => circle.Diameter, v => circle.Diameter = v, d);
            ctx.Workspace.Set("Center", () => circle.Center, v => circle.Center = v, new Point3(d, d, 0));
            return new JsonObject();
        }));
        return (ws, session, circle);
    }

    private static async Task<JsonObject> Call(AgentSession s, string tool, JsonObject? args = null) =>
        (JsonObject)await s.CallAsync(tool, args ?? new JsonObject { ["value"] = 20 });

    [Fact]
    public async Task Call_IsOneUndoStep()
    {
        var (ws, s, circle) = Setup();
        var r = await Call(s, "set_diameter");
        Assert.True((string?)r["kind"] == "ok", r.ToJsonString());
        Assert.Equal(20, circle.Diameter);
        Assert.Equal("Agent: set_diameter", ws.Undo.NextUndoName);
        ws.UndoLast();
        Assert.Equal(10, circle.Diameter);
        Assert.Equal(new Point3(5, 5, 0), circle.Center);
        Assert.False(ws.Undo.CanUndo);
    }

    [Fact]
    public async Task History_ListsCallsWithKindAndPreviousValues()
    {
        var (_, s, _) = Setup();
        var changes = 0;
        s.StateChanged += () => changes++;
        s.Register(AgentTool.Sync("lib", "Library edit.", new JsonObject(), (_, _) => new JsonObject { ["previous"] = new JsonObject { ["name"] = "old" } }));
        await Call(s, "set_diameter", new JsonObject { ["value"] = 12 });
        await Call(s, "lib", new JsonObject());
        await Call(s, "nope", new JsonObject());
        Assert.Equal(new[] { "set_diameter", "lib", "nope" }, s.History.Select(c => c.Tool));
        Assert.Equal(new[] { "ok", "ok", "error" }, s.History.Select(c => c.Kind));
        Assert.Equal("""{"value":12}""", s.History[0].Arguments);
        Assert.Equal("""{"name":"old"}""", s.History[1].Previous);
        Assert.True(changes >= 3);
    }

    [Fact]
    public async Task UserEdit_ReturnsDiffAndSkipsTool_ThenNextCallRuns()
    {
        var (ws, s, circle) = Setup();
        await Call(s, "set_diameter", new JsonObject { ["value"] = 12 });
        ws.Set("Diameter", () => circle.Diameter, v => circle.Diameter = v, 30.0);

        var r = await Call(s, "set_diameter");
        Assert.Equal("user_changes", (string?)r["kind"]);
        var change = Assert.Single(r["changes"]!.AsArray());
        Assert.Equal($"entity:{circle.Id}", (string?)change!["ref"]);
        var prop = Assert.Single(change["properties"]!.AsArray());
        Assert.Equal(12, (double)prop!["old"]!);
        Assert.Equal(30, (double)prop["new"]!);
        Assert.Equal(30, circle.Diameter);

        Assert.Equal("ok", (string?)(await Call(s, "set_diameter"))["kind"]);
        Assert.Equal(20, circle.Diameter);
    }

    [Fact]
    public async Task SelectionAlone_DoesNotBlock_AndUserChangesCarrySelection()
    {
        var (ws, s, circle) = Setup();
        await Call(s, "set_diameter");
        ws.Select(new Entity[] { circle });
        Assert.Equal("ok", (string?)(await Call(s, "set_diameter"))["kind"]);

        circle.Diameter = 99;
        ws.Touch();
        var r = await Call(s, "set_diameter");
        Assert.Equal("user_changes", (string?)r["kind"]);
        Assert.Equal($"entity:{circle.Id}", (string?)r["selection"]!.AsArray()[0]);
    }

    [Fact]
    public async Task UndoOfAgentStep_IsAUserChange()
    {
        var (ws, s, _) = Setup();
        await Call(s, "set_diameter");
        ws.UndoLast();
        Assert.Equal("user_changes", (string?)(await Call(s, "set_diameter"))["kind"]);
    }

    [Fact]
    public async Task BusyApplication_ReturnsBusy()
    {
        var busy = true;
        var (_, s, circle) = Setup(() => busy);
        Assert.Equal("busy", (string?)(await Call(s, "set_diameter"))["kind"]);
        Assert.Equal(10, circle.Diameter);
        busy = false;
        Assert.Equal("ok", (string?)(await Call(s, "set_diameter"))["kind"]);
    }

    [Fact]
    public async Task UserEditDuringLongCall_Interrupts_WithoutPartialEffect()
    {
        var (ws, s, circle) = Setup();
        var gate = new TaskCompletionSource();
        s.Register(new AgentTool("slow", "Waits, then changes.", new JsonObject(), async (ctx, _) =>
        {
            await gate.Task.WaitAsync(ctx.Cancel);
            ctx.Apply(() => ws.Set("Diameter", () => circle.Diameter, v => circle.Diameter = v, 77.0));
            return new JsonObject();
        }));
        await Call(s, "set_diameter", new JsonObject { ["value"] = 12 });

        var pending = Call(s, "slow");
        Assert.Equal("slow", s.Current);
        ws.Set("Center", () => circle.Center, v => circle.Center = v, new Point3(1, 1, 0));
        var r = await pending;

        Assert.Equal("interrupted", (string?)r["kind"]);
        Assert.Equal(12, circle.Diameter);
        Assert.Equal("center", (string?)r["changes"]![0]!["properties"]![0]!["name"]);
        Assert.Null(s.Current);
        Assert.Equal("ok", (string?)(await Call(s, "set_diameter"))["kind"]);
    }

    [Fact]
    public async Task SelectionDuringLongCall_DoesNotInterrupt()
    {
        var (ws, s, circle) = Setup();
        var gate = new TaskCompletionSource();
        s.Register(new AgentTool("slow", "Waits.", new JsonObject(), async (ctx, _) =>
        {
            await gate.Task.WaitAsync(ctx.Cancel);
            return new JsonObject();
        }));
        var pending = Call(s, "slow");
        ws.Select(new Entity[] { circle });
        gate.SetResult();
        Assert.Equal("ok", (string?)(await pending)["kind"]);
    }

    [Fact]
    public async Task StopButton_Interrupts()
    {
        var (_, s, _) = Setup();
        var gate = new TaskCompletionSource();
        s.Register(new AgentTool("slow", "Waits.", new JsonObject(), async (ctx, _) =>
        {
            await gate.Task.WaitAsync(ctx.Cancel);
            return new JsonObject();
        }));
        var pending = Call(s, "slow");
        s.Stop();
        Assert.Equal("interrupted", (string?)(await pending)["kind"]);
    }

    [Fact]
    public async Task FailingTool_RollsBackAndReportsError()
    {
        var (ws, s, circle) = Setup();
        s.Register(AgentTool.Sync("fails", "Changes, then throws.", new JsonObject(), (ctx, _) =>
        {
            ws.Set("Diameter", () => circle.Diameter, v => circle.Diameter = v, 55.0);
            throw new InvalidOperationException("boom");
        }));
        var r = await Call(s, "fails");
        Assert.Equal("error", (string?)r["kind"]);
        Assert.Equal(10, circle.Diameter);
        Assert.False(ws.Undo.CanUndo);
    }

    [Fact]
    public async Task BlockedTool_ReturnsBlocked()
    {
        var (_, s, _) = Setup();
        s.Register(AgentTool.Sync("write_header", "Writes custom gcode.", new JsonObject(), (_, _) => throw new BlockedException("read-only")));
        Assert.Equal("blocked", (string?)(await Call(s, "write_header"))["kind"]);
    }

    [Theory]
    [InlineData("CustomScript")]
    [InlineData("CustomMopHeader")]
    [InlineData("CustomMopFooter")]
    [InlineData("CustomFileHeader")]
    [InlineData("CustomFileFooter")]
    [InlineData("PostProcessorMacros")]
    public void GcodeProperties_AreBlocked(string name) => Assert.True(AgentPolicy.IsBlocked(name));

    [Fact]
    public void OrdinaryProperties_AreNotBlocked() => Assert.False(AgentPolicy.IsBlocked("Diameter"));

    [Fact]
    public async Task ReplacedDocument_ReturnsDocumentChanged_AndStaleIdIsRefused()
    {
        var (ws, s, _) = Setup();
        await Call(s, "set_diameter");
        var oldId = s.DocumentId;
        ws.New(Units.Mm);

        var r = await Call(s, "set_diameter", new JsonObject { ["value"] = 1, ["document_id"] = oldId });
        Assert.Equal("document_changed", (string?)r["kind"]);
        Assert.NotEqual(oldId, (string?)r["document_id"]);
        var stale = await Call(s, "set_diameter", new JsonObject { ["value"] = 1, ["document_id"] = oldId });
        Assert.Equal("document_changed", (string?)stale["kind"]);
    }

    [Fact]
    public void ListTools_AddsDocumentId()
    {
        var (_, s, _) = Setup();
        var tool = s.ListTools()[0]!;
        Assert.Equal("set_diameter", (string?)tool["name"]);
        Assert.NotNull(tool["inputSchema"]!["properties"]!["document_id"]);
    }

    // WHAT: Every real tool's inputSchema is self-describing (description on every property incl. the
    // document_id ListTools adds, items on arrays, required names present) and every op/detail/type enum
    // member is a known value to its handler, while an unknown op is reported as "Unknown op".
    // HOW: Registers Read+Cad+Cam on a small fixture (a rectangle, a circle and a Profile MOP on the
    // rectangle); each op is called on a fresh fixture with only the prerequisites its handler resolves
    // before dispatch (ids for edit_entities, mop for tabs), so other errors are allowed.
    private static (AgentSession Session, string MopRef) SetupRealTools()
    {
        var ws = new Workspace(null, () => new DateTime(2026, 1, 1));
        var rect = new PolylineEntity();
        rect.Shape.Closed = true;
        rect.Shape.Points.AddRange(new[] { new PolyPoint(0, 0), new PolyPoint(30, 0), new PolyPoint(30, 20), new PolyPoint(0, 20) });
        ws.Drawing.AddEntity(rect);
        ws.Drawing.AddEntity(new CircleEntity { Center = new Point3(15, 10, 0), Diameter = 6 });
        var mop = ws.AddMop(MopType.Profile, new[] { rect });
        var s = new AgentSession(ws, work => work());
        ReadTools.Register(s);
        CadTools.Register(s);
        CamTools.Register(s);
        DescribeTool.Register(s);
        CheckTools.Register(s);
        SvgTool.Register(s);
        return (s, $"mop:{mop.Id}");
    }

    private static JsonObject ToolSchema(AgentSession s, string name) =>
        s.ListTools().Select(t => t!.AsObject()).Single(t => (string?)t["name"] == name)["inputSchema"]!.AsObject();

    [Fact]
    public void ListTools_EveryPropertyDescribed_ArraysHaveItems_RequiredNamesExist()
    {
        var (s, _) = SetupRealTools();
        foreach (var tool in s.ListTools().Select(t => t!.AsObject()))
        {
            var schema = tool["inputSchema"]!.AsObject();
            var props = schema["properties"]!.AsObject();
            Assert.NotEmpty(props);
            foreach (var (name, prop) in props)
            {
                var p = prop!.AsObject();
                Assert.False(string.IsNullOrWhiteSpace((string?)p["description"]), $"{tool["name"]}.{name}: {p.ToJsonString()}");
                if (p["type"]!.ToJsonString().Contains("array"))
                    Assert.NotNull(p["items"]);
            }
            if (schema["required"] is JsonArray required)
                foreach (var r in required)
                    Assert.Contains((string)r!, props.Select(p => p.Key));
        }
    }

    [Fact]
    public async Task OpEnums_EveryValueIsKnown_AndUnknownOpIsReported()
    {
        var cases = new (string Tool, Func<string, string, JsonObject> Args)[]
        {
            ("edit_entities", (op, _) => new JsonObject { ["op"] = op, ["ids"] = new JsonArray { 1 } }),
            ("organize", (op, _) => new JsonObject { ["op"] = op }),
            ("tabs", (op, mop) => new JsonObject { ["op"] = op, ["mop"] = mop }),
            ("manage_library", (op, _) => new JsonObject { ["op"] = op }),
        };
        foreach (var (tool, args) in cases)
        {
            var (s0, _) = SetupRealTools();
            var opProp = ToolSchema(s0, tool)["properties"]!["op"]!.AsObject();
            var ops = opProp["enum"]?.AsArray().Select(v => v!.GetValue<string>()).ToList()
                ?? throw new Xunit.Sdk.XunitException($"{tool} has no op.enum");
            Assert.NotEmpty(ops);
            foreach (var op in ops)
            {
                var (s, mop) = SetupRealTools();
                var r = (JsonObject)await s.CallAsync(tool, args(op, mop));
                var message = (string?)r["message"] ?? "";
                Assert.False(message.Contains("Unknown op"), $"{tool} op {op}: kind={r["kind"]} message={message}");
            }
            var (su, mopu) = SetupRealTools();
            var ru = (JsonObject)await su.CallAsync(tool, args("no_such_op", mopu));
            Assert.Equal("error", (string?)ru["kind"]);
            Assert.Contains("Unknown op", (string?)ru["message"] ?? ru.ToJsonString());
        }
    }

    [Fact]
    public void CreateMop_TypeEnum_IsCreatableMopTypesWithoutNcFile()
    {
        var (s, _) = SetupRealTools();
        var types = ToolSchema(s, "create_mop")["properties"]!["type"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "Profile", "Pocket", "Drill", "Engrave", "VCarve", "Profile3D", "Lathe" }, types);
        Assert.DoesNotContain("NcFile", types);
    }

    [Theory]
    [InlineData("ok", false)]
    [InlineData("user_changes", false)]
    [InlineData("document_changed", false)]
    [InlineData("busy", false)]
    [InlineData("interrupted", false)]
    [InlineData("not_saved", false)]
    [InlineData("error", true)]
    [InlineData("blocked", true)]
    public async Task Server_ToolsCallIsErrorOnlyForErrorAndBlocked(string kind, bool isError)
    {
        var (_, s, _) = Setup();
        s.Register(new AgentTool("kind_tool", "Returns the kind from its argument.", new JsonObject(),
            (_, args) => Task.FromResult(new JsonObject { ["kind"] = args["kind"]!.GetValue<string>() })));
        var port = FreePort();
        using var server = new McpServer(s, port);
        server.Start();
        var call = await Post(port, new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = "kind_tool", arguments = new { kind } } });
        Assert.Equal(isError, (bool)call.Body!["result"]!["isError"]!);
    }

    [Fact]
    public async Task Server_ToolsListTitlesAndAnnotations()
    {
        var ws = new Workspace();
        var s = new AgentSession(ws, work => work());
        ReadTools.Register(s);
        CadTools.Register(s);
        CamTools.Register(s);
        DescribeTool.Register(s);
        CheckTools.Register(s);
        SvgTool.Register(s);
        var port = FreePort();
        using var server = new McpServer(s, port);
        server.Start();
        var list = await Post(port, new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        var tools = list.Body!["result"]!["tools"]!.AsArray().Select(t => t!.AsObject()).ToList();
        Assert.Equal(21, tools.Count); // screenshot is registered only by the app (MainWindow.Agent)
        foreach (var tool in tools)
        {
            var title = (string?)tool["title"];
            Assert.False(string.IsNullOrWhiteSpace(title), tool.ToJsonString());
            var annotations = tool["annotations"]!.AsObject();
            Assert.Equal(title, (string?)annotations["title"]);
            Assert.NotNull(annotations["readOnlyHint"]);
            Assert.NotNull(annotations["destructiveHint"]);
            Assert.NotNull(annotations["idempotentHint"]);
            Assert.False((bool)annotations["openWorldHint"]!);
        }
        JsonObject Ann(string name) => tools.Single(t => (string?)t["name"] == name)["annotations"]!.AsObject();
        Assert.True((bool)Ann("get_document")["readOnlyHint"]!);
        Assert.False((bool)Ann("create_entities")["readOnlyHint"]!);
        Assert.False((bool)Ann("create_entities")["destructiveHint"]!);
        Assert.True((bool)Ann("delete")["destructiveHint"]!);
        Assert.True((bool)Ann("set_properties")["idempotentHint"]!);
        Assert.False((bool)Ann("edit_entities")["idempotentHint"]!);
    }

    // ------------------------------------------------------------------ HTTP transport

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    private static async Task<(HttpStatusCode Status, JsonObject? Body)> Post(int port, object message, Action<HttpRequestMessage>? tweak = null, string host = "127.0.0.1")
    {
        using var http = new HttpClient();
        var req = new HttpRequestMessage(HttpMethod.Post, $"http://{host}:{port}/")
        {
            Content = new StringContent(JsonSerializer.Serialize(message), Encoding.UTF8, "application/json"),
        };
        tweak?.Invoke(req);
        var res = await http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.StartsWith('{') ? JsonNode.Parse(text)!.AsObject() : null);
    }

    [Fact]
    public async Task Server_InitializeListAndCall()
    {
        var (_, s, circle) = Setup();
        var port = FreePort();
        using var server = new McpServer(s, port);
        server.Start();

        var init = await Post(port, new { jsonrpc = "2.0", id = 1, method = "initialize", @params = new { protocolVersion = "2025-06-18" } });
        Assert.Equal("2025-06-18", (string?)init.Body!["result"]!["protocolVersion"]);
        var expectedInstructions = string.Join("\n",
            "CutSense MCP server: you edit the CAD/CAM document open in the CutSense GUI while a human watches and may edit at any time.",
            "Workflow: get_document (overview) -> look: render_svg or screenshot, list_entities, get_object -> learn names and formats: describe -> change: create_entities, set_properties, edit_entities, organize, delete, create_mop -> check: the result's bbox and affected objects, measure, validate -> generate_toolpaths -> post.",
            "References: entity:N, group:N, layer:N, part:N, mop:N, machining, document, tool_library:Name, tool:Library/Index, preset_library:Name, preset:Library/Name. IDs are stable. Entity reference lists in results write runs of 3 or more consecutive IDs as entity:A..B; inputs taking entity IDs accept the same form.",
            "Units: drawing units (get_document.units); points are [x, y] or [x, y, z] (z defaults to 0); Polyline and Region points may add a bulge: [x, y, z, bulge]; angles in degrees.",
            "Many generated entities: write them as a JSON array to a UTF-8 file and call create_entities with path instead of entities.",
            "screenshot returns the PNG as an MCP image block; if your client cannot show images, use render_svg.",
            "Result kinds: ok; user_changes (the user edited the document, your tool did NOT run: read the diff, then retry if still wanted); document_changed (another document is active, tool did not run: call get_document); busy (a dialog or interactive tool is open: retry later); interrupted (the user edited during the call, no change applied: read the diff); not_saved (post cancelled by the user); blocked (not allowed: gcode text, scripts, NC File); error (fix the arguments).",
            "Each document change is one undo step named \"Agent: <tool>\"; undo_agent_step undoes only your last step. Library edits (manage_library) are not undoable.",
            "You never read or write gcode: post writes the file chosen by the application and returns statistics only.");
        Assert.Equal(expectedInstructions, (string?)init.Body!["result"]!["instructions"]);

        var note = await Post(port, new { jsonrpc = "2.0", method = "notifications/initialized" });
        Assert.Equal(HttpStatusCode.Accepted, note.Status);

        var list = await Post(port, new { jsonrpc = "2.0", id = 2, method = "tools/list" }, host: "localhost");
        Assert.Equal("set_diameter", (string?)list.Body!["result"]!["tools"]![0]!["name"]);

        var call = await Post(port, new { jsonrpc = "2.0", id = 3, method = "tools/call", @params = new { name = "set_diameter", arguments = new { value = 25 } } });
        var result = call.Body!["result"]!;
        Assert.False((bool)result["isError"]!);
        Assert.Equal("ok", (string?)JsonNode.Parse((string)result["content"]![0]!["text"]!)!["kind"]);
        Assert.Equal(25, circle.Diameter);
    }

    [Fact]
    public async Task Server_RefusesForeignOriginAndHost_AndGet()
    {
        var (_, s, _) = Setup();
        var port = FreePort();
        using var server = new McpServer(s, port);
        server.Start();
        var ping = new { jsonrpc = "2.0", id = 1, method = "ping" };

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(port, ping, r => r.Headers.Add("Origin", "https://evil.example"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Post(port, ping, r => r.Headers.Add("Origin", "http://localhost:3000"))).Status);
        Assert.NotEqual(HttpStatusCode.OK, (await Post(port, ping, r => r.Headers.Host = "evil.example")).Status);

        using var http = new HttpClient();
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await http.GetAsync($"http://127.0.0.1:{port}/")).StatusCode);
    }

    [Fact]
    public async Task StoppedServer_DoesNotListen()
    {
        var (_, s, _) = Setup();
        var port = FreePort();
        var server = new McpServer(s, port);
        server.Start();
        server.Dispose();
        await Assert.ThrowsAsync<HttpRequestException>(() => Post(port, new { jsonrpc = "2.0", id = 1, method = "ping" }));
    }
}
