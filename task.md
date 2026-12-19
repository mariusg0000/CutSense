# MCP agent interface: AI-friendly visualization and editing

## Request
User (Romanian): "da, implementeaza tot. go" — implement everything from the merged analysis of the MCP server (own analysis + user's second analysis): AI must see clearly and easily what is drawn, and know easily what and how to change. First wave, second wave, and toolpath staleness.

## Decisions
- Pre-existing uncommitted change (server always on, `AgentServerEnabled` removed, panel state "Not listening") committed separately before plan: same module and spec, consistent, complete.
- Excluded: Blaze client image fix (`mcp_client.py` lives in other repo `bench-cutsense`); `agent.json` discovery (fixed default port 21345, README command suffices); push notifications / MCP sessions (spec out of scope; diff on next call covers it); snapshot performance (not measured).
- `isError` true only for kinds `error` and `blocked`; `user_changes`, `document_changed`, `busy`, `interrupted`, `not_saved` are protocol states, not errors.
- Property names in agent writes: case-insensitive, spaces, underscores and hyphens ignored; explicit aliases only where a file-format key still differs from the grid name. Goal: every key `get_object` returns for a writable property is accepted by `set_properties` (round trip). Unknown name: error lists up to 5 closest writable names.
- Toolpath staleness uses `Workspace.ContentRevision` (whole document granularity, same rule as GUI `_generatedRevision`): toolpath state `none | current | stale`, replaces `has_toolpath` (project status development: no compatibility).
- Toolpath metrics: one Core computation reused by existing statistics text (text unchanged) and agent results.
- One discovery tool `describe` (object properties, entity type format, MOP type properties) instead of several.
- `screenshot` must not change the user's view; renders offscreen with its own camera. `zoom` parameter removed (replaced by `frame`).
- Visual for text-only clients: `render_svg` in Core (reuses `EntityConvert.ToPolylines` + `Flatten` as `PrintPdf`).
- No new package dependencies (no Avalonia.Headless); App rendering logic that needs tests goes to Core (layout math), App only draws.
- Server `instructions` written last, when all tools exist; text given verbatim in task 11.

## Tasks
### [X] 1. Protocol: isError and tool annotations — isError only error/blocked; title + annotations per tool
- Scope: `src/CutSense.Core/Agent/McpServer.cs`, `AgentSession.cs` (`AgentTool`), registrations in `ReadTools.cs`, `CadTools.cs`, `CamTools.cs`, `src/CutSense.App/MainWindow.Agent.cs` (screenshot), tests `tests/CutSense.Tests/AgentSessionTests.cs` (or new `McpServerTests.cs`).
- `isError`: true only for result kind `error` or `blocked`.
- `AgentTool` carries MCP annotations; `tools/list` emits `title` and `annotations {title, readOnlyHint, destructiveHint, idempotentHint, openWorldHint:false}`.
- readOnly true: get_document, list_entities, get_object, list_library, screenshot (and later describe, measure, validate, render_svg).
- readOnly false, destructive false (additive): create_entities, create_mop, import_file, show, generate_toolpaths.
- readOnly false, destructive true: set_properties, edit_entities, organize, delete, tabs, manage_library, undo_agent_step, post.
- idempotent true: all read-only tools, set_properties, show, generate_toolpaths; others false.
- Titles: short human phrase per tool (e.g. "Get document overview").
- Acceptance: tools/call returning user_changes, busy, interrupted, not_saved → isError false; error, blocked → true; tools/list: every tool has title and the four hints as above.
- Specs: platform/agent-mcp.md "Server and transport".

### [X] 2. Tolerant property names and suggestions — normalized names, 5 aliases, suggestions; MOP sources/source_groups/tool refs not round-trippable
- Scope: `CadTools.cs` (`SetProperties`, `Norm`), `CamTools.cs` (`CreateMop`), `AgentPolicy.cs` (same normalization), tests `AgentCadToolsTests.cs`, `AgentCamToolsTests.cs`.
- Normalize names: case-insensitive; ignore spaces, underscores, hyphens. Blocked check uses same normalization.
- Alias table only for file keys (DrawingFile/MachiningJson/LibraryFiles JSON as returned by get_object) that still differ from grid row names after normalization.
- Unknown property: ArgumentException message names up to 5 closest writable property names of that object (similarity ranking; worker chooses metric).
- Acceptance: round-trip test: for each creatable entity type, each machining-level object (machining, part, document, layer) and a MOP: every key from get_object full that maps to a writable grid row, written back with its own value via set_properties, succeeds. `set_properties entity:N {"diameter":12}` and `{"lower_left":[1,2,0]}` work. `{"Diamter":3}` → error containing "Diameter". Blocked property in any spelling (`custom_mop_header`) → blocked.
- Specs: agent-mcp.md "CAD tools".

### [X] 3. Rich input schemas — descriptions, enums (shared with dispatch), items, required
- Scope: `ReadTools.cs` (`Schema` helper replaced or extended), all registrations in `ReadTools.cs`, `CadTools.cs`, `CamTools.cs`, `MainWindow.Agent.cs`; tests.
- Every parameter: `description`; `enum` for closed sets (detail, op of edit_entities/organize/manage_library/tabs, kind, MOP type, format, scope kinds not enumerable → described); arrays have `items`; `required` lists the mandatory parameters; defaults stated in description or `default`.
- Mega-tools: `op` enum; `params` description lists fields per op (move{dx,dy,dz}, ...). Tool description: purpose in 1-3 sentences, no duplication of per-parameter text.
- Acceptance: test over tools/list: every property of every inputSchema has non-empty description; every array has items; every tool with `op` has enum; each enum value of `op` is recognized by its tool (calling with it never yields "Unknown op"); a value outside enum yields "Unknown op".
- Specs: agent-mcp.md (schema conventions).

### [X] 4. Toolpath state and structured metrics — ToolpathState via ContentRevision, ToolpathMetrics shared with statistics, post metrics via NcInterpreter
- Scope: `src/CutSense.Core/Session/Workspace.cs` (`StoreToolpath`, `Statistics`), new Core metrics type (Cam or Session), `CamTools.cs` (`Generate`, `Post`), `ReadTools.cs` (MopJson, MopLine), `NcInterpreter` use for post; tests.
- Workspace records ContentRevision per MOP at StoreToolpath; state: none (no toolpath), current (revision equal), stale (different). Removing toolpath on undo of AddMop unchanged.
- Metrics of a Toolpath: cut_length, rapid_length, time minutes {cut, rapid, total} (same formulas as Statistics), bbox [minX,minY,minZ,maxX,maxY,maxZ], min_z, max_z, move count; follow_up metrics nested when FollowUp present. Statistics text built from it, text unchanged.
- generate_toolpaths per MOP: add `metrics`.
- post: add `metrics` from produced gcode parsed with NcInterpreter: bbox, min_z, max_z, feed length, rapid length, tools used. Never gcode text.
- get_object MOP (medium, full) and get_document MOP lines: `toolpath: none|current|stale` replaces `has_toolpath`.
- Acceptance: generate → current; edit a source entity → stale; regenerate → current; MOP never generated → none; metrics of a known rectangle profile: bbox and min_z equal expected (tool radius offset, target depth); statistics text identical to before (existing tests pass); post metrics min_z equals deepest cut.
- Specs: agent-mcp.md "CAM tools, libraries and post"; cam/operations-common.md if generation contract mentions statistics.

### [X] 5. Mutation feedback and document overview — bbox/affected in mutation results, organize and tabs details, get_document overview
- Scope: `CadTools.cs`, `CamTools.cs` (`Tabs`), `ReadTools.cs` (`GetDocument`); tests.
- create_entities, edit_entities, import_file, set_properties (entity refs): add `bbox` (union of extents after the op of created and still-existing input entities) and `affected` (summary-detail entity objects, at most 20) with `affected_count`.
- organize results: create_layer {ref}; set_active_layer {active_layer}; move_to_layer {layer, moved:[refs]}; group {ref, members}; ungroup {ungrouped:[refs]}; create_part {ref}; set_active_part {active_part}; move_mop {mop, part, index}; rename {ref, name}.
- tabs: add `tab_points` ([x,y,z] list).
- get_document adds: file_path (null if unsaved), dirty (Workspace.Dirty), extents (visible entities bbox, null if none), entity_types {TypeName: count}, selection_bbox, stock {defined, size [x,y,z], offset [x,y]}, MOP lines with toolpath state (task 4).
- Acceptance: move {dx:5} of a 10×10 rectangle at origin → bbox [5,0,0,15,10,0]; rename returns new name; get_document of fixture: extents, counts per type, dirty false after save/true after edit, file_path.
- Specs: agent-mcp.md "Read tools", "CAD tools".

### [ ] 5b. MOP reference keys round trip (depends on 5)
- Scope: `CadTools.cs` (`SetProperties` value conversion for MOP rows), tests `AgentCadToolsTests.cs` (round-trip test: remove skip of sources/source_groups/tool).
- Reason: task 2 left MOP `sources`, `source_groups`, `tool` not round-trippable (get_object returns refs entity:N, group:N, tool:Library/Index; setters take plain ids / tool number). Global rule: in-scope limitation must be fixed.
- set_properties on MOP accepts the get_object forms: sources [entity:N or N], source_groups [group:N or N], tool "tool:Library/Index" (library must be the MOP's tool library for its units, else error) or number. Plain forms keep working.
- Acceptance: round-trip test covers all MOP keys incl. sources, source_groups, tool; `{"tool":"tool:Other/1"}` with wrong library → error naming the expected library.
- Specs: agent-mcp.md "Tolerant property names" (remove the exception).

### [ ] 6. describe tool (depends on 5)
- Scope: new `src/CutSense.Core/Agent/DescribeTool.cs` (or in ReadTools), registration, tests.
- describe{ref}: rows from PropertyRows.For / LibraryRows.For: name, category, kind, unit, choices, value, own/inherited and inherited value (MOP: origin as in get_object), read_only, blocked (AgentPolicy), active (row shown), help (row description).
- describe{entity_type}: file-format JSON example of a default instance (DrawingFile.EntityToJson), field list, writable properties after creation; creatable types only (no Script).
- describe{mop_type}: applicable properties (MopSchema.Applies) with default, kind, unit, choices, help (MopHelp); NcFile excluded.
- describe{} : lists entity types and MOP types.
- Read-only annotations; rich schema (task 3).
- Acceptance: describe{entity_type:"Arc"} example passes create_entities unchanged; describe{mop_type:"Pocket"} contains TargetDepth with default and help; describe{ref:"mop:N"} marks CustomMopHeader blocked; describe{ref} names accepted by set_properties.
- Specs: agent-mcp.md "Read tools".

### [ ] 7. measure and validate tools (depends on 6)
- Scope: new tools in Core Agent folder; tests.
- measure{ids}: count, bbox, size, center, total length (flattened), total area of closed shapes, closed_count, open_count; per-entity {ref, length, area, closed} when ≤ 20 ids.
- validate{ref?} (mop:N, part:N or all): issues [{severity: error|warning, ref, message}]: MOP without sources; missing sources; tool number not in its library; source shapes not applicable to MOP type (reuse existing applicability/source checks; none found → skip and report); enabled MOP toolpath none or stale (warning). Read-only.
- Acceptance: closed 10×20 rectangle → length 60, area 200, closed_count 1; Pocket on an open line → issue; MOP whose source was deleted → missing sources error; clean fixture → no issues.
- Specs: agent-mcp.md "Read tools".

### [ ] 8. render_svg tool (depends on 7)
- Scope: new Core file (Io or Agent) + registration; tests.
- Params: scope (as list_entities, default document), ids (override), labels (bool, default true), toolpaths (bool, default false).
- Visible entities only; each entity group id `entity:N`, attribute data-layer `layer:M`; paths from EntityConvert.ToPolylines + Flatten (tolerance from extents); layer colors; non-scaling stroke; viewBox in drawing units with Y up; labels: entity number at bbox center; toolpaths: stored toolpaths of scoped MOPs, rapids dashed; coordinates rounded (3 decimals mm, 4 inch). Over 1000 entities → error advising narrower scope.
- Result: svg (string), entity count, bbox.
- Acceptance: rectangle 10×10 at origin → valid XML, one group id "entity:N", viewBox covers bbox; labels false → no text; toolpaths true after generation → toolpath group present.
- Specs: agent-mcp.md "Read tools".

### [ ] 9. Offscreen screenshot with view transform and highlight (depends on 8)
- Scope: `src/CutSense.App/MainWindow.Agent.cs` (`Screenshot`), `ViewportControl.cs` (offscreen use), Core helper for view rectangle math if tested; tests where possible (Core).
- Renders offscreen with own camera and fixed size; user's view (camera, zoom) unchanged; offscreen control does not stay subscribed to workspace events.
- Params: ids (int or entity:N), frame: view (copy of user camera, default when no ids) | all | ids (default when ids), highlight (bool, default true when ids: existing ViewportControl.Highlight), size [w,h] default [1024,768], each 64..2048.
- Result: width, height, view {min_x, min_y, max_x, max_y, px_per_unit, units} for top orthographic view; view null plus projection name otherwise.
- Stop if offscreen rendering is impossible without new dependencies.
- Acceptance: Core test of view rectangle math; manual: screenshot leaves user view unchanged.
- Specs: agent-mcp.md "Read tools".

### [ ] 10. Screenshot annotations (depends on 9)
- Scope: `ViewportControl.cs` (overlay drawing), Core layout helper + tests, `MainWindow.Agent.cs`.
- annotate (bool, default true): coordinate tick labels along bottom and left edges at major grid spacing (drawing units), origin label when visible, scale bar with length label, entity number labels at bbox center for entities in frame when ≤ 100 (otherwise only ids/highlighted) — result labeled count and labels_omitted. Theme colors.
- Acceptance: Core test: layout for a known view rect gives expected tick values and label positions; >100 entities → labels_omitted true.
- Specs: agent-mcp.md "Read tools".

### [ ] 11. Server instructions and documentation (depends on 10)
- Scope: `McpServer.cs` (initialize `instructions`), test; `README.md` (connection command, tool list, security note: loopback, no token, any local process can call); project `CLAUDE.md` overview ("off by default" stale).
- instructions text (verbatim):
```text
CutSense MCP server: you edit the CAD/CAM document open in the CutSense GUI while a human watches and may edit at any time.
Workflow: get_document (overview) -> look: render_svg or screenshot, list_entities, get_object -> learn names and formats: describe -> change: create_entities, set_properties, edit_entities, organize, delete, create_mop -> check: the result's bbox and affected objects, measure, validate -> generate_toolpaths -> post.
References: entity:N, group:N, layer:N, part:N, mop:N, machining, document, tool_library:Name, tool:Library/Index, preset_library:Name, preset:Library/Name. IDs are stable.
Units: drawing units (get_document.units); points are [x, y, z]; angles in degrees.
Result kinds: ok; user_changes (the user edited the document, your tool did NOT run: read the diff, then retry if still wanted); document_changed (another document is active, tool did not run: call get_document); busy (a dialog or interactive tool is open: retry later); interrupted (the user edited during the call, no change applied: read the diff); not_saved (post cancelled by the user); blocked (not allowed: gcode text, scripts, NC File); error (fix the arguments).
Each change is one undo step named "Agent: <tool>"; undo_agent_step undoes only your last step.
You never read or write gcode: post writes the file chosen by the application and returns statistics only.
```
- Acceptance: initialize result contains instructions exactly; README lists all tools and `claude mcp add --transport http cutsense http://127.0.0.1:21345/`.
- Specs: agent-mcp.md "Server and transport".
