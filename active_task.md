# Active Task

Status: in progress, T2 next

## Task
Workspace modes: the Design, Machining, Output tabs become real modes with one toolbox each (filtered picker), a tab strip with an Active Tool button above the left panel, CAD lock and undo rule in Machining, toolpath regeneration on entering Machining or Output, and an Output gcode panel with an out-of-date state. Simulator postponed.

## Class and plan
- Class: feature (new capability, persisted settings, changed UI structure), full Workflow.
- Plan: `plan.md` (decisions 1..12, assumptions A..D, tasks T0..T7, findings). Approved 2026-10-08 ("go").
- Previous plan (configurable toolbox) is complete; kept in git history.

## Workflow stage
T0, T1 done and committed; compaction before T2. T1 left a bridge in App: `ToolboxIds` (Overlays.cs) = current workspace list; T2 must rebuild the toolbox in SetWorkspace and filter picker/All tools.

## Resources
- Environment: `export PATH=$HOME/.dotnet:$PATH`; solution `CamAll.slnx`; GUI checks under Xvfb :99 with `/tmp/claude-1000/gui/start.sh` and `shot.sh`; `run.sh` starts the app; close the app with Ctrl+Q so options are saved.
- Subagents: none.
- `malz_cad6.pdf` (untracked) is not part of the task; never commit it.

## Next action
After "Continue": do T2 (UI: three toolboxes, filtered picker and All tools) per plan.md; GUI screenshots; tests; commit. Options backup: ~/.config/CamAll/settings.json.pre-t1 (obsolete key already removed).
