# Agent access (MCP server)

WHAT: An MCP server inside `CutSense.App` lets an external LLM agent read and edit the open document live. Every call is one undo step, the GUI refreshes as for a user action, and the agent never writes gcode.
HOW: `CutSense.Core/Agent` holds the tools and the call pipeline (no UI types); `CutSense.App` hosts the HTTP listener, the UI-thread dispatch, the screenshot and Save-dialog callbacks and the Agent panel. Design: [platform-agent-mcp.md](../design/platform-agent-mcp.md).

## Scope

Delivered: server, change detection, stable IDs, read, CAD, CAM, library and post tools, gcode exclusion, Agent panel. Checked end to end with Claude Code (draw, create MOP, generate, post) against the running application. Not delivered: see the Design out-of-scope list (chat, stdio, push, token, remote access, multi-document).

## Behavior and Contracts

- Transport: JSON-RPC over HTTP POST on `127.0.0.1`, option `AgentServerEnabled` (default off) and `AgentServerPort` (default 21345), both applied at the next start. A request with a non-local `Host` or `Origin` is refused. A taken port is logged and the application continues.
- Pipeline (`AgentSession.CallAsync`): runs on the UI thread; refused as `busy` while a dialog or an interactive tool is active; compares the document and libraries with the snapshot taken after the last agent call and, if they differ, returns `user_changes` (diff with old/new values, plus selection) without executing; a tool changes the document only inside `ctx.Apply` (one undo step "Agent: ..."); a user edit during a call cancels it with `interrupted`. Other result kinds: `ok`, `blocked`, `document_changed`, `not_saved`. A selection change alone never blocks.
- Stable IDs: parts, MOPs and layers have file-stored IDs that are never reused; references are `entity:N`, `part:N`, `tool:Library/Number`, etc.
- Read tools: `get_document`, `list_entities`, `get_object`, `list_library`, `screenshot`. Page size 50 (max 200); lists give at most 200 items per array at `full`; `medium` cuts arrays over 8 items to `<name>Count`; `full` marks large geometry `truncated` with the point count.
- CAD tools: `create_entities`, `set_properties`, `edit_entities`, `organize`, `delete`, `import_file`, `show`. Same setters and commands as the GUI. `import_file` adds to the open document (DXF and Gerber to the active layer, meshes, bitmaps); gcode and other types are blocked.
- CAM tools: `create_mop`, `tabs`, `generate_toolpaths` (per MOP on a worker thread, stored in one step that is not an undo step), `post`, `manage_library` (create library, add item, duplicate, delete; the previous content is returned; library delete is in-memory and the file stays), `undo_agent_step`. `post` returns path, line count and warnings, never gcode; for an unsaved document it opens the Save dialog and waits (cancel returns `not_saved`).
- Gcode exclusion (`AgentPolicy`): writes to Script, ToolChange, custom MOP script/header/footer, custom file header/footer and post macros return `blocked`; script entities and NC File MOPs cannot be created.
- Agent panel (rail "Agent"): Off, Listening, Connected (a request in the last 60 s), Working; current action; history of the last 200 calls with kind, arguments and previous values; Stop cancels the running call like a user edit.

## Integration and Constraints

- Libraries are not undoable; the history is their only record of previous values.
- A pending Save dialog makes every other call `busy` until it is closed.
- Not checked in the GUI: Working state and Stop (unit tests only).

## References

- `src/CutSense.Core/Agent/` (`McpServer`, `AgentSession`, `AgentPolicy`, `ReadTools`, `CadTools`, `CamTools`), `src/CutSense.Core/Session/DocumentSnapshot.cs`
- `src/CutSense.App/MainWindow.Agent.cs`, `src/CutSense.App/MainWindow.AgentPanel.cs`
- Tests: `tests/CutSense.Tests/Agent*Tests.cs`
- Design: [platform-agent-mcp.md](../design/platform-agent-mcp.md); decision: `specs/decisions/2026-10-08-2420-platform-agent-mcp-diff-instead-of-result-http-loopback-no-token.md`
