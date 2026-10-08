# Active Task

Status: in progress (user go given 2026-10-08: "continua ce ai inceput si apoi stick to the plan"; U1 done)

## Task
UI redesign of CamAll: modern, ergonomic shell with three themes (Dark, Warm, Cool). P2/P3 work is paused until it is done (user, 2026-10-08).

## Class and plan
- Class: feature / architectural change, full Workflow.
- Design: `specs/design/ui-workspace.md` (rewritten), `specs/design/ui-theme.md` (new), theme overrides in `specs/design/config-system.md`.
- Plan: `plan.md`, section "UI redesign" (tasks U1 to U7, design notes, P2/P3 backlog), one commit per task.

## Workflow stage
Implementing U1..U7 in order, one commit per task; compact between tasks. U1, U2 committed (U2: styles in Styles.axaml, Fluent key mapping in Theme.cs, Icons.cs from MDI, Def() requires an icon per command; 379 tests pass).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; `run.sh` starts the app.
- Subagents: none.

## Next action
Start U3 (shell and command search) per plan.md. Command table is MainWindow.Commands.cs (Def per command, MenuSpec); icons for new commands go into Icons.cs. Update plan.md progress table when done.
