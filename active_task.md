# Active Task

Status: planned (plan written and committed; implementation NOT approved yet)

## Task
UI redesign of CamAll: modern, ergonomic shell with three themes (Dark, Warm, Cool). P2/P3 work is paused until it is done (user, 2026-10-08).

## Class and plan
- Class: feature / architectural change, full Workflow.
- Design: `specs/design/ui-workspace.md` (rewritten), `specs/design/ui-theme.md` (new), theme overrides in `specs/design/config-system.md`.
- Plan: `plan.md`, section "UI redesign" (tasks U1 to U7, design notes, P2/P3 backlog), one commit per task.

## Workflow stage
Design and plan written. The user has NOT given a go for implementation: the "go" so far covered writing the plan only.

## Uncommitted work in progress (started by mistake, decision pending)
U1 was started without a go. Uncommitted: `src/CamAll.Core/Session/Palette.cs` (new), `Options.cs` (Theme, nullable view colours, nullable rows), `tests/CamAll.Tests/PaletteTests.cs` (372 tests passed with it), App edits (`Theme.cs` new; `ViewportControl.cs`, `MainWindow*.cs`, `PropertyGrid.cs`, `DrawingTree.cs`, `App.axaml*`; App does not build yet: `MainWindow.axaml.cs` line 31 needs `new TextBlock {` instead of `new() {` before `.Use(...)`). The user must choose: keep them (continue U1 on go) or revert (`git checkout .` and delete the new files).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; `run.sh` starts the app.
- Subagents: none.

## Next action
Ask the user: keep or revert the uncommitted U1 work, then wait for an explicit go before any implementation.
