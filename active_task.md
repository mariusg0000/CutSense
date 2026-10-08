# Active Task

Status: in progress, T3 done, T4 next

## Task
Configurable toolbox: the overlay palette over the drawing becomes user-configurable (add, remove, reorder, persistent, minimal default); all commands reachable through an "All tools" dropdown; the top workspace bars become optional and hidden by default.

## Class and plan
- Class: feature (new capability and persisted settings), full Workflow.
- Plan: `plan.md` (tasks T0..T4, decisions assumed, findings). Previous plans are complete and kept in git history.
- Design: recorded in `specs/design/ui-workspace.md` (Configurable toolbox, `[ ]`).

## Workflow stage
Plan approved. Compaction before T0 done at the boundary; then work T0..T4, one commit each.

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; `run.sh` starts the app.
- Subagents: none.
- `malz_cad6.pdf` (reference manual, untracked) is not part of the task; do not commit it unless asked.

## Next action
After "Continue": do T4 (specify): update specs/implemented/ui-shell.md (toolbox, All tools dropdown incl. Customize toolbox, "+" picker, right-click Remove/Move up/Move down/Reset, workspace bar toggle, save-on-exit persistence; limits: no drag and drop, no custom icon/label, one toolbox, edit mode not persisted, no edit marker on buttons); mark requirement [X] in specs/design/ui-workspace.md with Implemented link; check specs/specs.md; set Status: completed; commit. Code: MainWindow.Toolbox.cs, Overlays.cs.
