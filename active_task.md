# Active Task

Status: in progress

## Task
Agent access: MCP server in CamAll.App so an external LLM agent edits the open document live, object by object; user actions interrupt and win; agent never writes gcode.

## Class and plan
- Class: feature (new component, public contract, data model: stable IDs), full Workflow.
- Plan: `plan.md` (tasks T1..T8). Approved 2026-10-08 ("go"). Design recorded in `specs/design/platform-agent-mcp.md` (marks `[ ]`).

## Workflow stage
T1..T5 done and committed; T6 next (not started).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, read `plan.md` (T5 Done line) and the design (CAM tools section), do T6: `create_mop`, `tabs`, `generate_toolpaths` (background, cancellable), `post` (Save dialog when unsaved, no gcode in result), `manage_library`, `undo_agent_step`. Register like `CadTools.Register` (in `Core/Agent/`; App-only parts, e.g. the Save dialog, via callbacks set in `App/MainWindow.Agent.cs`). Reuse `Workspace.AddMop`, `TabCommands`, `Workspace.GenerateToolpaths`, `ProduceGcode`, `LibraryRows`; NC File MOP and scripts stay blocked; library edits return previous values. Limits for the Implemented doc (T8): page 50/max 200, 200 items per array at full in lists, medium cuts arrays over 8.
