# Agent access (MCP server)

WHAT: Lets an external LLM agent read and edit the open document live, object by object, through an MCP server hosted in the application, with every operation visible in the GUI. The agent never writes gcode: the application produces it.
HOW: The server runs inside the Avalonia app over HTTP on 127.0.0.1 and calls the same Core session commands as the GUI on the UI thread, so each tool call is one undo step and the tree, property grid and view refresh as for a user action. Tools and the call pipeline live in Core with no UI types; the app hosts the HTTP listener, UI-thread dispatch, screenshot and save-dialog callbacks, and the Agent panel. The conversation happens in the external client; the user acts in the GUI at any time and always wins: the agent learns of user changes through a diff returned instead of its next tool result.

## Scope

In scope: server and tools (read, CAD, CAM, libraries, post), change-detection protocol, stable IDs for parts, MOPs and layers, Agent panel, exclusions keeping gcode out of agent reach.
Out of scope: chat inside the application, stdio bridge, push channels to the client, authentication token, remote (non-loopback) access, sending gcode to a machine, editing post processors, scripts or NC File MOPs through the server, new/open/save/close of documents by the agent, saving documents or libraries by the agent, multi-document operation (tool contracts carry an optional document_id; currently one document is open).

## Requirements

### [X] Server and transport

MCP over Streamable HTTP, bound to 127.0.0.1 only, JSON-RPC over HTTP POST. Off by default; switched on in [configuration](../config/config.md); port configurable, default 21345; both applied at next start. No token. Requests whose Host or Origin header is not local are refused; a taken port is logged and the application continues. Every tool takes an optional document_id (default active document); get_document lists open documents. References are entity:N, group:N, layer:N, part:N, mop:N, tool_library:Name, tool:Library/Number, style_library:Name, style:Library/Name, machining; valid within their document. Libraries are global and need no document_id.
Rationale: no token keeps client setup to one command; loopback bind plus header check blocks web pages. document_id is present now so later multi-document support does not change tool contracts.
Sources: `src/CutSense.Core/Agent/McpServer.cs` (`McpServer`), `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`)

### [X] Live execution and user priority

Calls run on the UI thread on the active document; a call is one undo step named "Agent: ...". If a modal dialog or interactive tool is active the call returns busy; a pending save dialog makes other calls busy until closed. Long operations (toolpath generation, nesting, import) run in the background with cancellation and apply their result only on completion; generated toolpaths are stored in one step that is not an undo step. Any user edit of the document (not pan, zoom, selection or opening a dialog) cancels the running call without partial effects; the call returns interrupted with the diff.
Rationale: calls run through the same commands as the GUI, so results are identical and each call is one undo step; generation runs in the background and is stored without an undo step.
Sources: `src/CutSense.Core/Agent/AgentSession.cs` (`AgentSession`), `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`)

### [X] Change detection and diff

After every successful agent call the server keeps a snapshot of the document and libraries (per document; serialized objects keyed by stable ID; derived data such as resolved-value caches and toolpaths excluded). Before executing any tool call, reads included, current state is compared with the snapshot. If different, the tool is not executed; the result is user_changes with the diff, and the snapshot updates to current state. The next call executes normally, so receiving the diff is the acknowledgement; if the client drops the response, the snapshot is not updated and the diff is delivered with the next call. The diff lists added, removed and modified objects (entities, groups, layers, parts, MOPs, tool and style library items) with changed properties only (old and new value), plus current selection. A selection change alone never triggers user_changes. Undoing an agent step is a user change. A change of active document returns document_changed. Other result kinds: ok, busy, interrupted, blocked, error, and not_saved from post.
Rationale: returning the user diff instead of the next tool result needs no acknowledgement tool and no push channel; a dropped response keeps the snapshot, so the diff is not lost. The agent must not act on a stale picture of a document the user is editing.
Sources: `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`), `src/CutSense.Core/Session/DocumentSnapshot.cs` (`DocumentSnapshot`)

### [X] Stable IDs for parts, MOPs and layers

Part, MOP and layer have an integer ID stored in the file and never reused (like entity and group IDs), so renaming does not appear as delete plus add in diffs and references stay valid. Existing files and test fixtures use the new format directly; no migration code.
Rationale: stable IDs keep a rename from showing as delete plus add and keep references valid.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`LastLayerId`), `src/CutSense.Core/Model/Machining.cs` (`LastPartId`), `src/CutSense.Core/Model/Machining.cs` (`LastMopId`)

### [X] Read tools with scope, filters and detail levels

get_document (units, layers, groups, machining, parts, MOPs, active layer and part, selection, open documents), list_entities(scope, filters, detail, page), get_object(ref, detail), list_library(kind), screenshot(ids?, zoom?) returning a PNG of the live view. Scope: whole document, layer, group, part, MOP or one object. Entity filters: type, layer, group, visibility, bounding-box region, IDs; results paged at page size 50, maximum 200. detail levels: summary (ID, type, layer, group, key coordinates, dimensions); medium (summary plus name and a few main properties; for MOPs the sources, tool and style; arrays over 8 items cut to a count); full (all properties and geometry, line width, colors, fill, MOP parameters with resolved values and origin: explicit, style or auto; lists give at most 200 items per array at full). Very large geometry (splines, meshes) is truncated at full with a truncated marker and point count; whole geometry is obtained by asking for that single object.
Sources: `src/CutSense.Core/Agent/ReadTools.cs` (`ReadTools`), `src/CutSense.Core/Agent/ReadTools.cs` (`GetDocument`), `src/CutSense.Core/Agent/ReadTools.cs` (`ListEntities`)

### [X] CAD tools

create_entities (several entities in one step, JSON as in the file format), set_properties(ref, properties) with the same setter and validation as the property grid (entities, layers, groups, parts, stock, MOPs, machining, library items), edit_entities(op, ids, params) covering all edit and point commands: move, rotate, resize, mirror, align, center, array, polar array, explode, join, offset, open offset, union, subtract, intersect, trim, fillet, break, convert to polylines or region, reverse, clean, arc fit, set start point, remove overlaps, apply transform, divide, step around, fill, centers. organize (create layer, set active layer, move to layer, group, ungroup, create part, set active part, move MOP, rename), delete, import_file (DXF, STL, STEP, Gerber, bitmap; adds to the open document, DXF and Gerber to the active layer), show (select and zoom in the GUI).
Sources: `src/CutSense.Core/Agent/CadTools.cs` (`CadTools`), `src/CutSense.Core/Agent/CadTools.cs` (`CreateEntities`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`), `src/CutSense.Core/Agent/CadTools.cs` (`EditEntities`)

### [X] CAM tools, libraries and post

create_mop(type, part, sources, style?, properties?), tabs(op, mop, point?), generate_toolpaths(ref?) returning statistics per MOP and new warnings and errors, post(part?), manage_library(op, ...) covering create library, add item, duplicate, delete for tool and style libraries and their items, undo_agent_step (only if the last undo step is the agent's). Library edits are not undoable in the application; every library change result returns previous values and the Agent panel lists them. Library delete is in-memory and the file stays. Libraries are part of the snapshot and the diff. post returns output path, line count and warnings, never the gcode. The file is written next to the saved document using application naming; if the document is unsaved the application opens the save dialog and the call waits (cancel returns not_saved); the agent never chooses a path and does not save the document or libraries.
Rationale: the save dialog for an unsaved document is opened by the application; the agent never chooses a path. Library edits are not undoable, so results and the panel keep previous values.
Sources: `src/CutSense.Core/Agent/CamTools.cs` (`CamTools`), `src/CutSense.Core/Agent/CamTools.cs` (`CreateMop`), `src/CutSense.Core/Agent/CamTools.cs` (`ManageLibrary`)

### [X] Gcode exclusion

The agent cannot write gcode or code: properties holding free text that reaches output or runs (custom MOP header and footer, custom script, equivalents at part and machining level, custom file header and footer, post macros, tool change text) are read-only for it and return blocked; script entities, scripts, NC File MOPs and post processor definitions cannot be created, edited or run through the server; import_file does not accept gcode or other unsupported types.
Rationale: gcode must be produced only by the application from the model, never composed line by line by the LLM. Blocking free-text properties and script/NC File creation, enforced in the tools, leaves no agent path to the output; post returns statistics only.
Sources: `src/CutSense.Core/Agent/AgentPolicy.cs` (`AgentPolicy`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`)

### [X] Agent panel

A panel in the GUI (Agent rail) shows server state (Off, Listening, Connected meaning a request in the last 60 seconds, Working), the current action, and the history of the last 200 agent calls with kind, arguments and previous values of library changes. A Stop button cancels the running call like a user edit. Working state and Stop are verified by unit tests only, not checked in the GUI.
Sources: `src/CutSense.App/MainWindow.Agent.cs` (`MainWindow`), `src/CutSense.App/MainWindow.AgentPanel.cs` (`MainWindow`), `src/CutSense.Core/Agent/AgentSession.cs` (`AgentSession`)
