# Active Task

Status: P2 backlog in progress (P2-4 done)

## Task
UI redesign of CamAll: modern, ergonomic shell with three themes (Dark, Warm, Cool). P2/P3 work is paused until it is done (user, 2026-10-08).

## Class and plan
- Class: feature / architectural change, full Workflow.
- Design: `specs/design/ui-workspace.md` (rewritten), `specs/design/ui-theme.md` (new), theme overrides in `specs/design/config-system.md`.
- Plan: `plan.md`, section "UI redesign" (tasks U1 to U7, design notes, P2/P3 backlog), one commit per task.

## Workflow stage
Implementing U1..U7 in order, one commit per task; compact between tasks. U1 to U6 committed (U6: MainWindow.Messages.cs, Dialogs.Frame; 387 tests pass) (U5: MainWindow.Overlays.cs palette/view controls/HUD; 387 tests pass; U4: MainWindow.Panels.cs rail/side panels/Inspector/status bar, PropertyRows.Filter/Common, Options panel state; 387 tests pass). U3 earlier ( MainWindow.Shell.cs header/workspace bars/Ctrl+K search, Core CommandSearch; 384 tests pass). U2: styles in Styles.axaml, Fluent key mapping in Theme.cs, Icons.cs from MDI, Def() requires an icon per command; 379 tests pass).

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; `run.sh` starts the app.
- Subagents: none.

## Next action
P2-4 committed (408 tests pass; gaps: macro apertures, G74, Excellon slots/zero-suppression; Gerber icon reuses the DXF one). Next: P2-5 STEP import (kernel choice pending in platform-architecture.md; pick a pure-C# approach, KISS), then P2-6, P2-7, P3. Each task gets its own plan section, commit and compaction.
