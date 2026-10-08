# Active Task

Status: in progress

## Task
Agent access: MCP server in CamAll.App so an external LLM agent edits the open document live, object by object; user actions interrupt and win; agent never writes gcode.

## Class and plan
- Class: feature (new component, public contract, data model: stable IDs), full Workflow.
- Plan: `plan.md` (tasks T1..T8). Approved 2026-10-08 ("go"). Design recorded in `specs/design/platform-agent-mcp.md` (marks `[ ]`).

## Workflow stage
T1..T7 done and committed; T8 next (not started).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, read `plan.md` and the design, do T8: end-to-end check with Claude Code (`claude mcp add --transport http camall http://127.0.0.1:21345/`; set `AgentServerEnabled` true in the settings only for the check, restore false), then Implemented doc `specs/implemented/platform-agent-mcp.md`, Design marks, `specs/specs.md`, project-context update, decision record. Limits to record: read page 50/max 200, 200 items per array at full in lists, medium cuts arrays over 8; `import_file` adds to the open document; result kind `not_saved`; library delete is in-memory; history keeps 200 calls; Connected = request in the last 60 s.
