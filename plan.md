# Plan: Agent access (MCP server)

Objective: an external LLM agent reads and edits the open document live, object by object, through an MCP server in CamAll.App; the user's GUI actions always win; the agent never writes gcode. Design: `specs/design/platform-agent-mcp.md` (authoritative; read it first).

Status: APPROVED 2026-10-08 ("go"). One git commit after each task.

## Working rules

- Commit messages end with the session attribution lines (`Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`, `Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy`). Stage with `git add -A ':!need_compaction.md' ':!malz_cad6.pdf'`.
- Per task: implement, test from the design's acceptance criteria, specify (Implemented doc, Design marks, index) when the task completes a design requirement; decision record at the end (T8).
- Tests: `export PATH=$HOME/.dotnet:$PATH`; `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1`, then grep `" error |Passed!|Failed|\[FAIL\]"`. `Scenario9` is flaky (header timestamp); re-run once. GUI checks under Xvfb :99 (`/tmp/claude-1000/gui/start.sh`, `shot.sh`); close the app with Ctrl+Q. Never `pkill -f CamAll.App`.
- KISS; English code/docs/commits; `WHAT:`/`HOW:` headers on new files; no migration code (development status): transform existing files and fixtures directly after a backup outside version control.
- Task boundary compaction between tasks (see global rules). Chat in Romanian, telegraphic.
- Never commit `malz_cad6.pdf` or `need_compaction.md`.

## Tasks

- [X] T1 Stable IDs for Part, Mop, Layer: model, file format (`DrawingFile`, `MachiningJson`), transform existing files and test fixtures, rename keeps ID, no reuse. Verify: full test suite, round-trip test.
- [X] T2 Snapshot and diff engine in Core (per document, keyed by stable ID, derived data excluded, libraries and selection included; changed properties only with old/new). Verify: unit tests (add, remove, modify, rename, selection-only, library change). Done: `Session/DocumentSnapshot.cs` (`Take(ws)`, `Diff`); selection is not in the engine, the server (T3/T4) returns it next to the diff.
- [X] T3 MCP server host in CamAll.App: HTTP on 127.0.0.1 (Options: enable, port 21345), Host/Origin check, UI-thread dispatch, `document_id`, result kinds `user_changes`, `busy`, `interrupted`, `document_changed`, cancellation on user edit, blocked-property list. Verify: tests with an in-process MCP client. Done: `Core/Agent/` (`McpServer` HttpListener JSON-RPC, `AgentSession` pipeline + `AgentTool`/`ToolContext.Apply`, `AgentPolicy` blocked names), `UndoStack.Group`, Options `AgentServerEnabled`/`AgentServerPort` (applied at next start), `App/MainWindow.Agent.cs`; tests `AgentSessionTests`. Tools register with `session.Register(AgentTool)`; a tool changes the document only inside `ctx.Apply`; `BlockedException` -> `blocked`.
- [X] T4 Read tools: `get_document`, `list_entities` (scope, filters, paging, detail levels, truncation), `get_object`, `list_library`, `screenshot`. Verify: tests per scope and level. Done: `Core/Agent/ReadTools.cs` (`ReadTools.Register`, `Read(...)`/`Schema(...)` helpers for later tools), page size 50 (max 200), `MaxItems` 200 per array at full in lists, medium cuts arrays over 8 to `<name>Count`; `screenshot` in `App/MainWindow.Agent.cs` (result field `image_png` becomes an MCP image block in `McpServer`; `ids` frames entities, `zoom` fit or factor); tests `AgentReadToolsTests`; GUI check ok.
- [X] T5 CAD tools: `create_entities`, `set_properties`, `edit_entities`, `organize`, `delete`, `import_file`, `show`. Verify: result equals the GUI command; one Undo. Done: `Core/Agent/CadTools.cs` (`CadTools.Register(session, zoom?)`; `show` zoom callback set in `App/MainWindow.Agent.cs`); property keys = grid names with spaces ignored, null = style default, `{"auto":true}` = Auto, result lists previous values; "Script" added to `AgentPolicy`; `import_file` adds to the open document (DXF/Gerber to the active layer, meshes, bitmaps; gcode and other types blocked); polyline points in `create_entities` are [x,y,z,bulge]; tests `AgentCadToolsTests` (31 ops compared with the GUI commands).
- [ ] T6 CAM tools and libraries: `create_mop`, `tabs`, `generate_toolpaths` (background, cancellable), `post` (Save dialog when unsaved, no gcode in result), `manage_library`, `undo_agent_step`. Verify: tests incl. blocked properties and no-gcode-in-results; generation cancelled by a user edit.
- [ ] T7 Agent panel: state, current action, history (with previous library values), Stop. Verify: GUI check under Xvfb.
- [ ] T8 End-to-end check with a real client (Claude Code via `claude mcp add --transport http`) on a real drawing; Implemented doc `specs/implemented/platform-agent-mcp.md`, Design marks, index, project-context update, decision record.
