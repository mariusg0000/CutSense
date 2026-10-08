# Active Task

Status: planned (awaiting go on implementation)

## Task
UI redesign of CamAll: modern, ergonomic shell with three themes (Dark, Warm, Cool). P2/P3 work is paused until it is done (user, 2026-10-08).

## Class and plan
- Class: feature / architectural change, full Workflow.
- Design: `specs/design/ui-workspace.md` (rewritten), `specs/design/ui-theme.md` (new), theme overrides in `specs/design/config-system.md`.
- Plan: `plan.md`, section "UI redesign", tasks U1 to U7, one commit per task.

## Workflow stage
Design written; implementation not started.

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`.
- Subagents: none.

## Next action
On go: U1 theme system.
