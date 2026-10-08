# Active Task

Status: in progress

## Task
Agent access: MCP server in CamAll.App so an external LLM agent edits the open document live, object by object; user actions interrupt and win; agent never writes gcode.

## Class and plan
- Class: feature (new component, public contract, data model: stable IDs), full Workflow.
- Plan: `plan.md` (tasks T1..T8). Approved 2026-10-08 ("go"). Design recorded in `specs/design/platform-agent-mcp.md` (marks `[ ]`).

## Workflow stage
T1..T4 done and committed; T5 next (not started).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, read `plan.md` (T3/T4 Done lines) and the design, do T5 CAD tools: register with `session.Register(AgentTool.Sync(...))`; change the document only inside `ctx.Apply`; reuse the GUI commands (Workspace/EditCommands/TreeCommands/PropertyRows setters) so results equal the GUI; blocked names via `AgentPolicy.IsBlocked` -> `BlockedException`; refs/helpers in `Agent/ReadTools.cs`. Limits for the Implemented doc (T8): page 50/max 200, 200 items per array at full in lists, medium cuts arrays over 8.
