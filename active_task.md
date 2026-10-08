# Active Task

Status: in progress

## Task
Agent access: MCP server in CamAll.App so an external LLM agent edits the open document live, object by object; user actions interrupt and win; agent never writes gcode.

## Class and plan
- Class: feature (new component, public contract, data model: stable IDs), full Workflow.
- Plan: `plan.md` (tasks T1..T8). Approved 2026-10-08 ("go"). Design recorded in `specs/design/platform-agent-mcp.md` (marks `[ ]`).

## Workflow stage
T1..T6 done and committed; T7 next (not started).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, read `plan.md` and the design (Agent panel section), do T7: Agent panel in the GUI (server state Off/Listening/Connected/Working from `AgentSession.Current`/`StateChanged`, current action, history of calls with previous library values, Stop button = `AgentSession.Stop()`); the session needs a call history (name, kind, summary, library previous values). GUI check under Xvfb :99 (set `AgentServerEnabled` true in `/tmp/claude-1000/sys/settings.json` only for the check, restore false). Limits for the Implemented doc (T8): page 50/max 200, 200 items per array at full in lists, medium cuts arrays over 8; import_file adds to the open document; result kind `not_saved`; library delete is in-memory.
