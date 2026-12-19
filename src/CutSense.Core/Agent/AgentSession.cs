// WHAT: Runs the tool calls of an external agent against the open document (platform-agent-mcp.md,
// "Live execution and user priority" and "Change detection and diff"). Every call is checked first:
// a changed document or an unseen user edit returns `document_changed` or `user_changes` instead of
// running the tool. Result kinds: ok, user_changes, document_changed, busy, interrupted, blocked, error; a tool may set its own kind (`not_saved`).
// HOW: Calls run through the UI invoker, so tools touch the Workspace on the UI thread; a tool changes
// the document only inside ToolContext.Apply, which makes the changes one undo step "Agent: <tool>".
// A change that arrives outside Apply (a user edit) cancels the running call. The snapshot of the last
// state the agent has seen is replaced whenever the agent is told about a difference or a call ends.
using System.Text.Json.Nodes;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

/// <summary>Runs `work` on the UI thread.</summary>
public delegate Task<JsonNode> UiInvoker(Func<Task<JsonNode>> work);

/// <summary>One finished call for the Agent panel; Previous holds the values a change overwrote (library edits are not undoable).</summary>
public sealed record AgentCall(DateTime Time, string Tool, string Kind, string Arguments, string? Previous);

/// <summary>A tool handler returns the fields of its result; the session adds `kind`. Title, ReadOnly, Destructive and
/// Idempotent are the MCP tool annotations emitted by tools/list; the defaults keep test fakes concise, production
/// registrations set them explicitly, and tools/list falls back to Name when Title is empty.</summary>
public sealed record AgentTool(string Name, string Description, JsonObject InputSchema, Func<ToolContext, JsonObject, Task<JsonObject>> Run,
    string Title = "", bool ReadOnly = false, bool Destructive = false, bool Idempotent = false)
{
    /// <summary>A tool that runs entirely inside one Apply.</summary>
    public static AgentTool Sync(string name, string description, JsonObject schema, Func<ToolContext, JsonObject, JsonObject> run,
        string title = "", bool readOnly = false, bool destructive = false, bool idempotent = false) =>
        new(name, description, schema, (ctx, args) =>
        {
            JsonObject? result = null;
            ctx.Apply(() => result = run(ctx, args));
            return Task.FromResult(result!);
        }, title, readOnly, destructive, idempotent);
}

public sealed class ToolContext
{
    private readonly AgentSession _session;

    internal ToolContext(AgentSession session, string tool, CancellationToken cancel)
    {
        _session = session;
        Tool = tool;
        Cancel = cancel;
    }

    public string Tool { get; }
    public Workspace Workspace => _session.Workspace;

    /// <summary>Cancelled when the user edits the document or presses Stop.</summary>
    public CancellationToken Cancel { get; }

    /// <summary>Changes the document as one undo step; throws OperationCanceledException if the user edited meanwhile.</summary>
    public void Apply(Action change) => _session.Apply(Tool, change);
}

public sealed class AgentSession
{
    private readonly UiInvoker _onUi;
    private readonly Func<bool> _isBusy;
    private readonly Dictionary<string, AgentTool> _tools = new();
    private DocumentSnapshot? _snapshot;
    private Model.Drawing? _drawing;
    private int _documentNumber;
    private bool _applying;
    private int _revision;
    private CancellationTokenSource? _running;
    private readonly List<AgentCall> _history = new();

    public AgentSession(Workspace workspace, UiInvoker onUi, Func<bool>? isBusy = null)
    {
        Workspace = workspace;
        _onUi = onUi;
        _isBusy = isBusy ?? (() => false);
        workspace.Changed += OnChanged;
        workspace.LibrariesChanged += OnChanged;
    }

    public Workspace Workspace { get; }

    /// <summary>Id of the active document; changes when the document is replaced (new, open).</summary>
    public string DocumentId => $"doc{_documentNumber}";

    /// <summary>Name of the call being executed; null when idle (shown in the Agent panel).</summary>
    public string? Current { get; private set; }

    /// <summary>Calls of this run of the application, oldest first (last 200).</summary>
    public IReadOnlyList<AgentCall> History => _history;

    public event Action? StateChanged;

    public void Register(AgentTool tool) => _tools[tool.Name] = tool;

    public JsonArray ListTools()
    {
        var list = new JsonArray();
        foreach (var t in _tools.Values)
        {
            var schema = (JsonObject)t.InputSchema.DeepClone();
            var props = schema["properties"] as JsonObject ?? new JsonObject();
            props["document_id"] = new JsonObject { ["type"] = "string", ["description"] = "Document to act on; default the active document." };
            schema["properties"] = props;
            var title = string.IsNullOrWhiteSpace(t.Title) ? t.Name : t.Title;
            list.Add(new JsonObject
            {
                ["name"] = t.Name, ["title"] = title, ["description"] = t.Description, ["inputSchema"] = schema,
                ["annotations"] = new JsonObject
                {
                    ["title"] = title, ["readOnlyHint"] = t.ReadOnly, ["destructiveHint"] = t.Destructive,
                    ["idempotentHint"] = t.Idempotent, ["openWorldHint"] = false,
                },
            });
        }
        return list;
    }

    /// <summary>Cancels the running call like a user edit (Stop button).</summary>
    public void Stop() => _running?.Cancel();

    public Task<JsonNode> CallAsync(string name, JsonObject args) => _onUi(async () =>
    {
        var shown = args.ToJsonString(); // before the tool runs: tools may consume their arguments
        var result = (JsonObject)await Run(name, args);
        var previous = (result["previous"] ?? result["changed"])?.ToJsonString();
        if (_history.Count == 200) _history.RemoveAt(0);
        _history.Add(new AgentCall(DateTime.Now, name, result["kind"]?.GetValue<string>() ?? "", shown, previous));
        StateChanged?.Invoke();
        return result;
    });

    private void OnChanged()
    {
        if (_applying || _running is null) return;
        _running.Cancel();
    }

    internal void Apply(string tool, Action change)
    {
        _running?.Token.ThrowIfCancellationRequested();
        _applying = true;
        try { Workspace.Undo.Group($"Agent: {tool}", change); }
        finally
        {
            _applying = false;
            _revision = Workspace.Revision;
        }
    }

    private async Task<JsonNode> Run(string name, JsonObject args)
    {
        if (!_tools.TryGetValue(name, out var tool)) return Result("error", ("message", $"Unknown tool {name}."));
        if (_running is not null || _isBusy()) return Result("busy", ("message", "The application is busy; try again."));

        var current = DocumentSnapshot.Take(Workspace);
        var adopted = _drawing != Workspace.Drawing;
        if (adopted)
        {
            var first = _drawing is null;
            _drawing = Workspace.Drawing;
            _documentNumber++;
            _snapshot = current;
            if (!first) return Result("document_changed", ("document_id", DocumentId));
        }
        if (args["document_id"]?.GetValue<string>() is { } id && id != DocumentId)
            return Result("document_changed", ("document_id", DocumentId));
        if (_snapshot is null) _snapshot = current;
        var changes = _snapshot.Diff(current);
        if (changes.Count > 0)
        {
            _snapshot = current;
            return UserChanges(changes);
        }

        _running = new CancellationTokenSource();
        Current = name;
        _revision = Workspace.Revision;
        StateChanged?.Invoke();
        try
        {
            var result = await tool.Run(new ToolContext(this, name, _running.Token), args);
            _running.Token.ThrowIfCancellationRequested();
            result["kind"] ??= "ok";
            _snapshot = DocumentSnapshot.Take(Workspace);
            return result;
        }
        catch (OperationCanceledException)
        {
            var now = DocumentSnapshot.Take(Workspace);
            var diff = _snapshot.Diff(now);
            _snapshot = now;
            var r = UserChanges(diff);
            r["kind"] = "interrupted";
            return r;
        }
        catch (BlockedException e)
        {
            return Result("blocked", ("message", e.Message));
        }
        catch (Exception e)
        {
            return Result("error", ("message", e.Message));
        }
        finally
        {
            _running.Dispose();
            _running = null;
            Current = null;
            StateChanged?.Invoke();
        }
    }

    private JsonObject UserChanges(IReadOnlyList<ObjectChange> changes)
    {
        var list = new JsonArray();
        foreach (var c in changes)
        {
            var o = new JsonObject { ["ref"] = c.Ref, ["change"] = c.Kind };
            if (c.Properties.Count > 0)
            {
                var props = new JsonArray();
                foreach (var p in c.Properties)
                    props.Add(new JsonObject { ["name"] = p.Name, ["old"] = p.Old?.DeepClone(), ["new"] = p.New?.DeepClone() });
                o["properties"] = props;
            }
            list.Add(o);
        }
        var selection = new JsonArray();
        foreach (var e in Workspace.Selection) selection.Add($"entity:{e.Id}");
        return new JsonObject { ["kind"] = "user_changes", ["changes"] = list, ["selection"] = selection };
    }

    private static JsonObject Result(string kind, params (string, string)[] fields)
    {
        var o = new JsonObject { ["kind"] = kind };
        foreach (var (k, v) in fields) o[k] = v;
        return o;
    }
}
