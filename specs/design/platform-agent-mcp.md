# Agent access (MCP server)

WHAT: Lets an external LLM agent (for example Claude Code) read and edit the open document live, object by object, through an MCP server hosted in the application, with every operation visible in the GUI. The agent never writes gcode: the application produces it.
HOW: The server runs inside `CutSense.App` over HTTP on `127.0.0.1` and calls the same Core session commands as the GUI on the UI thread, so each tool call is one undo step and the tree, property grid and view refresh as for a user action. The conversation happens in the external client; the application only exposes tools. The user acts in the GUI at any time and always wins: the agent learns of the user's changes through a diff returned instead of its next tool result.

## Scope

In scope: the server and its tools (read, CAD, CAM, libraries, post), the change-detection protocol, stable IDs for parts, MOPs and layers, the Agent panel, the exclusions that keep gcode out of the agent's reach.
Out of scope: a chat inside the application, a stdio bridge, push channels from the application to the client, authentication token, remote (non-loopback) access, sending gcode to a machine, editing post processors, scripts, NC File MOPs, new/open/save/close of documents by the agent.

Approval (document scope): approved 2026-10-08 ("go") for implementation in tasks T1..T8 of `plan.md`.

## Requirements

### [X] Server and transport

**Description:** MCP over Streamable HTTP, bound to `127.0.0.1` only. Off by default; switched on in Options; port configurable, default 21345. No token. Requests whose `Host` or `Origin` header is not local are rejected. Every tool takes an optional `document_id` (default: the active document); `get_document` lists the open documents (currently one). References are `entity:N`, `group:N`, `layer:N`, `part:N`, `mop:N`, `tool_library:Name`, `tool:Library/Number`, `style_library:Name`, `style:Library/Name`, `machining`; they are valid within their document. Libraries are global and need no `document_id`.
**Acceptance:** with the server on, an MCP client connects on the configured port; with it off, nothing listens; a request with a foreign `Origin` is refused.
**Rationale:** no token keeps client setup to one command; the loopback bind plus the header check blocks web pages from reaching it. `document_id` is added now so later multi-document support does not change the tool contracts.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] Live execution and user priority

**Description:** Calls run on the UI thread on the active document; a call is one undo step named "Agent: ...". If a modal dialog or an interactive tool is active the call returns `busy`. Long operations (toolpath generation, nesting, import) run in the background with cancellation and apply their result only on completion. Any user edit of the document (not pan, zoom, selection or opening a dialog) cancels the running call without partial effects; the call returns `interrupted` with the diff.
**Acceptance:** an edit made by the user while a toolpath generation runs cancels it, nothing is applied, and the agent receives `interrupted` with the diff; a pan or zoom does not interrupt.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] Change detection and diff

**Description:** After every successful agent call the server keeps a snapshot of the document and the libraries (per document; serialized objects keyed by stable ID; derived data such as resolved-value caches and toolpaths is excluded). Before executing any tool call (reads included) the server compares the current state with the snapshot. If they differ, the tool is not executed; the result is `user_changes` with the diff, and the snapshot is updated to the current state. The next call executes normally, so receiving the diff is the acknowledgement; if the client drops the response, the snapshot is not updated and the diff is delivered with the next call. The diff lists added, removed and modified objects (entities, groups, layers, parts, MOPs, tool and style library items), with changed properties only (old and new value), plus the current selection. A selection change alone never triggers `user_changes`. Undoing an agent step is a user change. A change of the active document returns `document_changed`.
**Acceptance:** edit an entity in the GUI, then any agent call returns `user_changes` listing only that property with old and new values and does not execute; the following identical call executes; a selection change alone does not block.
**Rationale:** the agent must not act on a stale picture of a document the user is editing; delivering the diff as the answer to the next call needs no extra tool, no acknowledgement and no push channel.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] Stable IDs for parts, MOPs and layers

**Description:** Part, MOP and layer get an integer ID that is stored in the file and never reused (like entity and group IDs), so renaming does not appear as delete plus add in diffs and references stay valid. Existing files and test fixtures are transformed directly to the new format (project status development; no migration code).
**Acceptance:** a document round-trips with the same IDs; rename keeps the ID; deleting then creating an object never reuses an ID.
**Implemented:** [document-session.md](../implemented/document-session.md).

### [X] Read tools with scope, filters and detail levels

**Description:** `get_document` (units, layers, groups, machining, parts, MOPs, active layer and part, selection, open documents), `list_entities(scope, filters, detail, page)`, `get_object(ref, detail)`, `list_library(kind)`, `screenshot(ids?, zoom?)` (PNG of the live view). Scope: the whole document, a layer, a group, a part, a MOP or one object. Filters for entities: type, layer, group, visibility, bounding-box region, IDs; results are paged. `detail` has three levels: `summary` (ID, type, layer, group, key coordinates, dimensions), `medium` (summary plus name and a few main properties, for MOPs the sources, tool and style), `full` (all properties and geometry, line width, colors, fill, MOP parameters with resolved values and their origin: explicit, style or auto). Very large geometry (splines, meshes) is truncated at `full` with a "truncated" marker and the point count; the whole geometry is obtained by asking for that single object.
**Acceptance:** each scope and detail level returns the stated content; an object with more points than the limit is marked truncated; paging covers all entities exactly once.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] CAD tools

**Description:** `create_entities` (several entities in one step, JSON as in the file format), `set_properties(ref, {name: value})` (same setter and validation as the property grid; entities, layers, groups, parts, stock, MOPs, machining, library items), `edit_entities(op, ids, params)` (all operations of the edit and point commands: move, rotate, resize, mirror, align, center, array, polar array, explode, join, offset, open offset, union, subtract, intersect, trim, fillet, break, convert to polylines or region, reverse, clean, arc fit, set start point, remove overlaps, apply transform, divide, step around, fill, centers), `organize` (create layer, set active layer, move to layer, group, ungroup, create part, set active part, move MOP, rename), `delete`, `import_file` (DXF, STL, STEP, Gerber, bitmap), `show` (select and zoom in the GUI).
**Acceptance:** each operation gives the same document result as the corresponding GUI command and is undone in one Undo.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] CAM tools, libraries and post

**Description:** `create_mop(type, part, sources, style?, properties?)`, `tabs(op, mop, point?)`, `generate_toolpaths(ref?)` (statistics per MOP and the new warnings and errors), `post(part?)`, `manage_library(op, ...)` (create, add, duplicate, delete for tool and style libraries and their items), `undo_agent_step` (only if the last undo step is the agent's). Library edits are not undoable in the application; the result of every library change returns the previous values and the Agent panel lists them. Libraries are part of the snapshot and the diff. `post` returns the output path, line count and warnings, never the gcode. The file is written next to the saved document using the application's naming; if the document is unsaved the application opens the Save dialog and the call waits (cancel returns `not_saved`); the agent never chooses a path. The agent does not save the document or the libraries.
**Acceptance:** an agent-driven job (draw, create MOP, generate, post) yields a .nc file identical to the one produced by the same steps in the GUI; the tool results never contain gcode text.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] Gcode exclusion

**Description:** The agent cannot write gcode or code: the properties holding free text that reaches the output or runs (custom MOP header and footer, custom script, equivalents at part and machining level) are read-only for it; script entities, scripts, NC File MOPs and post processor definitions cannot be created, edited or run through the server; `import_file` does not accept gcode. Rejected writes return `blocked`.
**Acceptance:** `set_properties` on each blocked property returns `blocked` and changes nothing; no tool can create a script entity or an NC File MOP.
**Rationale:** the product owner requires gcode to be produced only by the application from the model, never composed line by line by the LLM.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

### [X] Agent panel

**Description:** A panel in the GUI shows the server state (Off, Listening, Connected, Working), the current action, the history of agent calls (with the previous values of library changes) and a Stop button that cancels the running call like a user edit.
**Acceptance:** the panel reflects a running call, lists completed calls, and Stop cancels a long toolpath generation.
**Implemented:** [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

## Open Questions

- None. Limits (page size, truncation) are recorded in Implemented.
