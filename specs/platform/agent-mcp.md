# Agent access (MCP server)

WHAT: Lets an external LLM agent read and edit the open document live, object by object, through an MCP server hosted in the application, with every operation visible in the GUI. The agent never writes gcode: the application produces it.
HOW: The server runs inside the Avalonia app over HTTP on 127.0.0.1 and calls the same Core session commands as the GUI on the UI thread, so each tool call is one undo step and the tree, property grid and view refresh as for a user action. Tools and the call pipeline live in Core with no UI types; the app hosts the HTTP listener, UI-thread dispatch, screenshot and save-dialog callbacks, and the Agent panel. The conversation happens in the external client; the user acts in the GUI at any time and always wins: the agent learns of user changes through a diff returned instead of its next tool result.

## Scope

In scope: server and tools (read, CAD, CAM, libraries, post), change-detection protocol, stable IDs for parts, MOPs and layers, Agent panel, exclusions keeping gcode out of agent reach.
Out of scope: chat inside the application, stdio bridge, push channels to the client, authentication token, remote (non-loopback) access, sending gcode to a machine, editing post processors, scripts or NC File MOPs through the server, new/open/save/close of documents by the agent, saving documents or libraries by the agent, multi-document operation (tool contracts carry an optional document_id; currently one document is open).

## Requirements

### [X] Server and transport

MCP over Streamable HTTP, bound to 127.0.0.1 only, JSON-RPC over HTTP POST. Always on while the application runs; port configurable, default 21345, applied at next start. No token. Requests whose Host or Origin header is not local are refused; a taken port is logged and the application continues. Every tool takes an optional document_id (default active document); get_document lists open documents. References are entity:N, group:N, layer:N, part:N, mop:N, tool_library:Name, tool:Library/Index, preset_library:Name, preset:Library/Name, machining; valid within their document. Libraries are global and need no document_id.
Rationale: no token keeps client setup to one command; loopback bind plus header check blocks web pages. document_id is present now so later multi-document support does not change tool contracts.
Sources: `src/CutSense.Core/Agent/McpServer.cs` (`McpServer`), `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`)

### [X] Live execution and user priority

Calls run on the UI thread on the active document; a call is one undo step named "Agent: ...". If a modal dialog or interactive tool is active the call returns busy; a pending save dialog makes other calls busy until closed. Long operations (toolpath generation, nesting, import) run in the background with cancellation and apply their result only on completion; generated toolpaths are stored in one step that is not an undo step. Any user edit of the document (not pan, zoom, selection or opening a dialog) cancels the running call without partial document changes; the call returns interrupted with the diff. An interrupted generate_toolpaths keeps the toolpaths already stored for MOPs completed before the interruption (derived data, not document changes).
Rationale: calls run through the same commands as the GUI, so results are identical and each call is one undo step; generation runs in the background and is stored without an undo step.
Sources: `src/CutSense.Core/Agent/AgentSession.cs` (`AgentSession`), `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`)

### [X] Change detection and diff

After every successful agent call the server keeps a snapshot of the document and libraries (per document; serialized objects keyed by stable ID; derived data such as resolved-value caches and toolpaths excluded). Before executing any tool call, reads included, current state is compared with the snapshot. If different, the tool is not executed; the result is user_changes with the diff, and the snapshot updates to current state. The next call executes normally, so receiving the diff is the acknowledgement; if the client drops the response, the snapshot is not updated and the diff is delivered with the next call. The diff lists added, removed and modified objects (entities, groups, layers, parts, MOPs, tool and preset library items) with changed properties only (old and new value), plus current selection. A selection change alone never triggers user_changes. Undoing an agent step is a user change. A change of active document returns document_changed. Other result kinds: ok, busy, interrupted, blocked, error, and not_saved from post.
Rationale: returning the user diff instead of the next tool result needs no acknowledgement tool and no push channel; a dropped response keeps the snapshot, so the diff is not lost. The agent must not act on a stale picture of a document the user is editing.
Sources: `src/CutSense.Core/Agent/AgentSession.cs` (`CallAsync`), `src/CutSense.Core/Session/DocumentSnapshot.cs` (`DocumentSnapshot`)

### [X] Stable IDs for parts, MOPs and layers

Part, MOP and layer have an integer ID stored in the file and never reused (like entity and group IDs), so renaming does not appear as delete plus add in diffs and references stay valid. Existing files and test fixtures use the new format directly; no migration code.
Rationale: stable IDs keep a rename from showing as delete plus add and keep references valid.
Sources: `src/CutSense.Core/Model/Drawing.cs` (`LastLayerId`), `src/CutSense.Core/Model/Machining.cs` (`LastPartId`), `src/CutSense.Core/Model/Machining.cs` (`LastMopId`)

### [X] Read tools with scope, filters and detail levels

get_document (units, layers, groups, machining, parts, MOPs, active layer and part, selection, open documents; overview fields in [Mutation feedback and document overview](#x-mutation-feedback-and-document-overview)), list_entities(scope, filters, detail, page), get_object(ref, detail), list_library(kind: tool or preset, library?), describe (see [Discovery tool](#x-discovery-tool)), measure and validate (see [Geometry checks](#x-geometry-checks)), screenshot(ids?, zoom?) returning a PNG of the live view. Scope: whole document, layer, group, part, MOP or one object. Entity filters: type, layer, group, visibility, bounding-box region, IDs; results paged at page size 50, maximum 200. detail levels: summary (ID, type, layer, group, key coordinates, dimensions); medium (summary plus name and a few main properties; for MOPs the sources, tool and preset; arrays over 8 items cut to a count); full (all properties and geometry, line width, colors, fill, MOP parameters with resolved values and origin: Own, preset Name, Auto or Schema; lists give at most 200 items per array at full). Very large geometry (splines, meshes) is truncated at full with a truncated marker and point count; whole geometry is obtained by asking for that single object.
Sources: `src/CutSense.Core/Agent/ReadTools.cs` (`ReadTools`), `src/CutSense.Core/Agent/ReadTools.cs` (`GetDocument`), `src/CutSense.Core/Agent/ReadTools.cs` (`ListEntities`)

### [X] CAD tools

create_entities (several entities in one step, JSON as in the file format), set_properties(ref, properties) with the same setter and validation as the property grid (entities, layers, groups, parts, stock, MOPs, machining, library items), edit_entities(op, ids, params) covering all edit and point commands: move, rotate, resize, mirror, align, center, array, polar array, explode, join, offset, open offset, union, subtract, intersect, trim, fillet, break, convert to polylines or region, reverse, clean, arc fit, set start point, remove overlaps, apply transform, divide, step around, fill, centers. organize (create layer, set active layer, move to layer, group, ungroup, create part, set active part, move MOP, rename), delete, import_file (DXF, STL, STEP, Gerber, bitmap; adds to the open document, DXF and Gerber to the active layer), show (select and zoom in the GUI).
Sources: `src/CutSense.Core/Agent/CadTools.cs` (`CadTools`), `src/CutSense.Core/Agent/CadTools.cs` (`CreateEntities`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`), `src/CutSense.Core/Agent/CadTools.cs` (`EditEntities`)

### [X] CAM tools, libraries and post

create_mop(type, part, sources, preset?, properties?), tabs(op, mop, point?), generate_toolpaths(ref?) returning statistics per MOP and new warnings and errors, post(part?), manage_library(op, ...) covering create library, add item, duplicate, delete for tool and preset libraries and their items, undo_agent_step (only if the last undo step is the agent's). Library edits are not undoable in the application; every library change result returns previous values and the Agent panel lists them. Library delete is in-memory and the file stays. Libraries are part of the snapshot and the diff. post returns output path, line count and warnings, never the gcode. The file is written next to the saved document using application naming; if the document is unsaved the application opens the save dialog and the call waits (cancel returns not_saved); the agent never chooses a path and does not save the document or libraries.
Rationale: the save dialog for an unsaved document is opened by the application; the agent never chooses a path. Library edits are not undoable, so results and the panel keep previous values.
Sources: `src/CutSense.Core/Agent/CamTools.cs` (`CamTools`), `src/CutSense.Core/Agent/CamTools.cs` (`CreateMop`), `src/CutSense.Core/Agent/CamTools.cs` (`ManageLibrary`)

### [X] Gcode exclusion

The agent cannot write gcode or code: properties holding free text that reaches output or runs (custom MOP header and footer, custom script, equivalents at part and machining level, custom file header and footer, post macros, tool change text) are read-only for it and return blocked; script entities, scripts, NC File MOPs and post processor definitions cannot be created, edited or run through the server; import_file does not accept gcode or other unsupported types.
Rationale: gcode must be produced only by the application from the model, never composed line by line by the LLM. Blocking free-text properties and script/NC File creation, enforced in the tools, leaves no agent path to the output; post returns statistics only.
Sources: `src/CutSense.Core/Agent/AgentPolicy.cs` (`AgentPolicy`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`)

### [X] Agent panel

A panel in the GUI (Agent rail) shows server state (Not listening, Listening, Connected meaning a request in the last 60 seconds, Working), the current action, and the history of the last 200 agent calls with kind, arguments and previous values of library changes. A Stop button cancels the running call like a user edit. Working state and Stop are verified by unit tests only, not checked in the GUI.
Sources: `src/CutSense.App/MainWindow.Agent.cs` (`MainWindow`), `src/CutSense.App/MainWindow.AgentPanel.cs` (`MainWindow`), `src/CutSense.Core/Agent/AgentSession.cs` (`AgentSession`)

### [X] Protocol results and tool annotations

tools/call sets `isError` true only for result kinds error and blocked; ok, user_changes, document_changed, busy, interrupted and not_saved are protocol states with `isError` false. tools/list gives every tool a `title` and `annotations` {title, readOnlyHint, destructiveHint, idempotentHint, openWorldHint false}. Read-only and idempotent: get_document, list_entities, get_object, list_library, screenshot. Additive (destructiveHint false): create_entities, create_mop, import_file, show, generate_toolpaths. Destructive: set_properties, edit_entities, organize, delete, tabs, manage_library, undo_agent_step, post. Idempotent among changing tools: set_properties, show, generate_toolpaths.
Rationale: clients treated protocol states such as user_changes as failures; annotations let a client approve reads automatically and confirm destructive calls.
Sources: `src/CutSense.Core/Agent/McpServer.cs` (`McpServer`), `src/CutSense.Core/Agent/AgentSession.cs` (`AgentTool`, `ListTools`), `src/CutSense.Core/Agent/ReadTools.cs` (`Read`), `src/CutSense.Core/Agent/CadTools.cs` (`Register`), `src/CutSense.Core/Agent/CamTools.cs` (`Register`), `src/CutSense.App/MainWindow.Agent.cs`

### [ ] Server instructions

Description: initialize returns `instructions`: workflow, reference forms, units, meaning of every result kind, undo and the gcode exclusion. Tools added later (describe, measure, validate, render_svg) are read-only and idempotent.
Acceptance: initialize carries the instructions text.

### [X] Tolerant property names

Property names written by the agent (set_properties, create_mop properties) match case-insensitively with spaces, underscores and hyphens ignored; the blocked-property check uses the same normalization. A few get_object keys that still differ after normalization are aliased to their grid row: color, origin, units, source, toolnumber, sources, source_groups. Every get_object key of a writable property can be written back with its own value: on a MOP, sources and source_groups accept entity:N / group:N references or plain IDs, and the tool rows accept tool:Library/Index or a tool number; a library other than the MOP's tool library for the drawing units is rejected with an error naming the expected library. Values are converted before any write, so a rejected value changes nothing. An unknown name returns an error naming up to 5 closest writable properties of that object (edit distance on normalized names).
Rationale: get_object returns file-format keys (`lowerLeft`) while writes required grid names (`Lower Left`), so read values could not be written back.
Sources: `src/CutSense.Core/Agent/AgentPolicy.cs` (`NormalizePropertyName`, `PropertyNameAliases`, `IsBlocked`), `src/CutSense.Core/Agent/CadTools.cs` (`FindRow`, `SetProperties`, `ConvertMopValue`), `src/CutSense.Core/Agent/CamTools.cs` (`CreateMop`)

### [X] CAD tools

create_entities (several entities in one step, JSON as in the file format), set_properties(ref, properties) with the same setter and validation as the property grid (entities, layers, groups, parts, stock, MOPs, machining, library items), edit_entities(op, ids, params) covering all edit and point commands: move, rotate, resize, mirror, align, center, array, polar array, explode, join, offset, open offset, union, subtract, intersect, trim, fillet, break, convert to polylines or region, reverse, clean, arc fit, set start point, remove overlaps, apply transform, divide, step around, fill, centers. organize (create layer, set active layer, move to layer, group, ungroup, create part, set active part, move MOP, rename), delete, import_file (DXF, STL, STEP, Gerber, bitmap; adds to the open document, DXF and Gerber to the active layer), show (select and zoom in the GUI).
Sources: `src/CutSense.Core/Agent/CadTools.cs` (`CadTools`), `src/CutSense.Core/Agent/CadTools.cs` (`CreateEntities`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`), `src/CutSense.Core/Agent/CadTools.cs` (`EditEntities`)

### [X] CAM tools, libraries and post

create_mop(type, part, sources, preset?, properties?), tabs(op, mop, point?), generate_toolpaths(ref?) returning statistics per MOP and new warnings and errors, post(part?), manage_library(op, ...) covering create library, add item, duplicate, delete for tool and preset libraries and their items, undo_agent_step (only if the last undo step is the agent's). Library edits are not undoable in the application; every library change result returns previous values and the Agent panel lists them. Library delete is in-memory and the file stays. Libraries are part of the snapshot and the diff. post returns output path, line count and warnings, never the gcode. The file is written next to the saved document using application naming; if the document is unsaved the application opens the save dialog and the call waits (cancel returns not_saved); the agent never chooses a path and does not save the document or libraries.
Rationale: the save dialog for an unsaved document is opened by the application; the agent never chooses a path. Library edits are not undoable, so results and the panel keep previous values.
Sources: `src/CutSense.Core/Agent/CamTools.cs` (`CamTools`), `src/CutSense.Core/Agent/CamTools.cs` (`CreateMop`), `src/CutSense.Core/Agent/CamTools.cs` (`ManageLibrary`)

### [X] Gcode exclusion

The agent cannot write gcode or code: properties holding free text that reaches output or runs (custom MOP header and footer, custom script, equivalents at part and machining level, custom file header and footer, post macros, tool change text) are read-only for it and return blocked; script entities, scripts, NC File MOPs and post processor definitions cannot be created, edited or run through the server; import_file does not accept gcode or other unsupported types.
Rationale: gcode must be produced only by the application from the model, never composed line by line by the LLM. Blocking free-text properties and script/NC File creation, enforced in the tools, leaves no agent path to the output; post returns statistics only.
Sources: `src/CutSense.Core/Agent/AgentPolicy.cs` (`AgentPolicy`), `src/CutSense.Core/Agent/CadTools.cs` (`SetProperties`)

### [X] Agent panel

A panel in the GUI (Agent rail) shows server state (Not listening, Listening, Connected meaning a request in the last 60 seconds, Working), the current action, and the history of the last 200 agent calls with kind, arguments and previous values of library changes. A Stop button cancels the running call like a user edit. Working state and Stop are verified by unit tests only, not checked in the GUI.
Sources: `src/CutSense.App/MainWindow.Agent.cs` (`MainWindow`), `src/CutSense.App/MainWindow.AgentPanel.cs` (`MainWindow`), `src/CutSense.Core/Agent/AgentSession.cs` (`AgentSession`)

### [X] Protocol results and tool annotations

tools/call sets `isError` true only for result kinds error and blocked; ok, user_changes, document_changed, busy, interrupted and not_saved are protocol states with `isError` false. tools/list gives every tool a `title` and `annotations` {title, readOnlyHint, destructiveHint, idempotentHint, openWorldHint false}. Read-only and idempotent: get_document, list_entities, get_object, list_library, screenshot. Additive (destructiveHint false): create_entities, create_mop, import_file, show, generate_toolpaths. Destructive: set_properties, edit_entities, organize, delete, tabs, manage_library, undo_agent_step, post. Idempotent among changing tools: set_properties, show, generate_toolpaths.
Rationale: clients treated protocol states such as user_changes as failures; annotations let a client approve reads automatically and confirm destructive calls.
Sources: `src/CutSense.Core/Agent/McpServer.cs` (`McpServer`), `src/CutSense.Core/Agent/AgentSession.cs` (`AgentTool`, `ListTools`), `src/CutSense.Core/Agent/ReadTools.cs` (`Read`), `src/CutSense.Core/Agent/CadTools.cs` (`Register`), `src/CutSense.Core/Agent/CamTools.cs` (`Register`), `src/CutSense.App/MainWindow.Agent.cs`

### [ ] Server instructions

Description: initialize returns `instructions`: workflow, reference forms, units, meaning of every result kind, undo and the gcode exclusion. Tools added later (describe, measure, validate, render_svg) are read-only and idempotent.
Acceptance: initialize carries the instructions text.

### [X] Self-describing input schemas

Every tool parameter has a description; closed sets are enums (detail, list_library kind, create_mop type without NcFile, import_file format, op of edit_entities, organize, tabs and manage_library); arrays declare items; mandatory parameters are listed in `required`; defaults appear as `default` or in the description. Tools with an op parameter list the fields of each op in the params description; tool descriptions state purpose and result shape only. The op enums are the arrays the handlers validate against, so every advertised op is accepted and any other value fails with "Unknown op '<op>'" before other argument checks.
Sources: `src/CutSense.Core/Agent/ReadTools.cs` (`P`, `Schema`, `DetailValues`, `LibraryKinds`), `src/CutSense.Core/Agent/CadTools.cs` (`EditOps`, `OrganizeOps`), `src/CutSense.Core/Agent/CamTools.cs` (`TabsOps`, `ManageOps`, `CreatableMopTypes`)

### [X] Discovery tool

describe is a read-only tool with at most one parameter. describe{ref} (same references as set_properties) lists the object's property grid rows: name, category, kind, unit, choices, value, read_only, blocked, active (row shown) and help; rows with an own value add own and the inherited value, and MOP schema rows add their origin as get_object full detail reports it. describe{entity_type} returns the file-format JSON of a default instance (without id) usable unchanged in create_entities, its field names and its writable properties; Script is excluded. describe{mop_type} lists the properties that apply to the type with schema default, kind, unit, choices and help; NC File is excluded. describe{} lists the creatable entity and MOP types. Rows come from the same builders set_properties uses, so every writable name is accepted there; MOP type rows are built for an unattached MOP, and describe never changes the document, its revision or the undo stack.
Rationale: names, units and allowed values were learned only by trial and error.
Sources: `src/CutSense.Core/Agent/DescribeTool.cs` (`DescribeTool`), `src/CutSense.Core/Session/PropertyRows.cs` (`MopRows`, `MopRowLabel`), `src/CutSense.App/MainWindow.Agent.cs`

### [X] Toolpath state and metrics

Each stored toolpath records the document ContentRevision at storing; a MOP's toolpath state is none (nothing stored), current (stored at the current ContentRevision) or stale (content changed since), the same whole-document granularity as the GUI regeneration rule. get_document MOP lines, part MOP lines and get_object MOPs (medium, full) return `toolpath: none|current|stale`. generate_toolpaths returns per MOP `metrics`: cut_length, rapid_length, time {cut, rapid, total} in minutes, bbox [minX,minY,minZ,maxX,maxY,maxZ] (arc extremes included), min_z, max_z, move_count and nested follow_up; omitted when the toolpath has no moves. The statistics text is built from the same computation, unchanged. post returns `metrics` of the written gcode read back by the NC interpreter (cycles expanded): cut_length, rapid_length, bbox, min_z, max_z, move_count, tools_used; no times, never the gcode. JSON numbers are rounded to 6 decimals.
Rationale: the agent cannot read gcode, so structured metrics are its only way to check a result.
Sources: `src/CutSense.Core/Cam/ToolpathMetrics.cs` (`ToolpathMetrics`), `src/CutSense.Core/Session/Workspace.cs` (`ToolpathStateFor`, `MetricsFor`, `StoreToolpath`), `src/CutSense.Core/Agent/CamTools.cs` (`Generate`, `Post`), `src/CutSense.Core/Agent/ReadTools.cs` (`MopLine`)

### [X] Mutation feedback and document overview

create_entities (created), edit_entities (still existing input entities plus created), import_file (created) and set_properties when its refs include entities (those entities) add `bbox` [minX,minY,minZ,maxX,maxY,maxZ] after the change (null when none remain), `affected` (at most 20 entities at summary detail) and `affected_count`; set_properties on other objects only omits the three fields. organize returns per op: create_layer {ref}, set_active_layer {active_layer}, move_to_layer {layer, moved (entities that changed layer)}, group {ref, members}, ungroup {ungrouped (released groups)}, create_part {ref}, set_active_part {active_part}, move_mop {mop, part, index after the move}, rename {ref, name as stored}. tabs adds `tab_points`. get_document adds file_path (null when unsaved), dirty, extents of visible entities (null when none), entity_types {type: count}, selection_bbox (null without selection) and stock {defined, size [x,y,z], offset [x,y]} of the machining stock. Box coordinates are rounded to 6 decimals. edit_entities move treats a missing dx, dy or dz as 0.
Rationale: verifying a change required a second read call.
Sources: `src/CutSense.Core/Agent/CadTools.cs` (`AddAffected`, `Organize`), `src/CutSense.Core/Agent/CamTools.cs` (`Tabs`), `src/CutSense.Core/Agent/ReadTools.cs` (`GetDocument`, `BboxArray`)

### [X] Geometry checks

measure{ids} (entity IDs or entity:N) returns count, bbox, size, center, length (sum of flattened outline lengths), area (closed outlines per entity, holes subtracted), closed_count and open_count (an entity is closed when it has outlines and all are closed), plus per-entity ref, length, area and closed for at most 20 entities; numbers are rounded to 6 decimals. validate{ref?} (mop:N, part:N, or all MOPs when omitted) returns issues {severity error or warning, ref, message} with error and warning counts, without generating: no sources, missing source objects or groups and no usable source shapes (errors), sources the MOP type cannot use (warnings), open source shapes for Pocket and V-carve (errors), tool not in its library except NC File and Lathe (error), and enabled MOPs with no or stale toolpath (warnings). Source messages come from the same SourceShapes reports generation logs. Both tools are read-only.
Sources: `src/CutSense.Core/Agent/CheckTools.cs` (`Measure`, `Validate`), `src/CutSense.Core/Cam/SourceShapes.cs` (`MissingWarnings`, `Collect`)

### [ ] Visual output for agents

Description: render_svg(scope?, ids?, labels?, toolpaths?) returns an SVG of visible entities in drawing units with Y up: one group per entity with id `entity:N` and its layer, layer colors, non-scaling strokes, optional entity number labels and optional stored toolpaths with dashed rapids; more than 1000 entities is refused with advice to narrow the scope. screenshot renders offscreen with its own camera and never changes the user's view; parameters ids (number or entity:N), frame (view, all or ids), highlight, size (default 1024×768, 64 to 2048 per side) and annotate; the result includes the visible model rectangle and pixels per unit for a top orthographic view (null with the projection otherwise). Annotation draws coordinate ticks at major grid spacing, the origin, a scale bar and entity number labels when at most 100 entities are in frame (otherwise only the requested ones, reported as labels omitted). The zoom parameter is removed.
Acceptance: a 10×10 rectangle gives valid SVG with group entity:N and a viewBox covering it; toolpaths appear when requested; the user's view is unchanged after screenshot; annotation layout for a known view rectangle gives the expected tick values; more than 100 entities reports labels omitted.
Rationale: text-only clients drop images, and an image without coordinates or IDs does not tell the agent where things are or what to change.
