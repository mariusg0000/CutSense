# Active Task

Status: in progress

## Task
Agent access: MCP server in CamAll.App so an external LLM agent edits the open document live, object by object; user actions interrupt and win; agent never writes gcode.

## Class and plan
- Class: feature (new component, public contract, data model: stable IDs), full Workflow.
- Plan: `plan.md` (tasks T1..T8). Approved 2026-10-08 ("go"). Design recorded in `specs/design/platform-agent-mcp.md` (marks `[ ]`).

## Workflow stage
T1, T2, T3 done and committed; T4 next (not started).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": delete `need_compaction.md`, read `plan.md` (T3 Done line) and the design, do T4 read tools: register `AgentTool`s on `AgentSession` (App: `_agent` in `MainWindow.Agent.cs`; tests build `AgentSession(ws, w => w())`). Reads return JSON fields; paging/truncation limits to be recorded in Implemented.
