# Active Task

Status: in progress

## Request
MOP parameters redesign: presets replace styles (MOP only), two states (Own/Inherited), tool chosen from the library (diameter/profile/angle as info), V-Carve Flat Clearing Tool (separate flat tool in the same MOP), dedicated MOP Inspector. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-parameters-presets.md`.

## Workflow stage
T0 design recorded (cam-parameters-presets.md, cross-notes in 4 design docs, index). Next: compaction, then T1.

## Subagents
None.

## Blockers
None.

## Next action
T1 per plan.md (Core presets and two-state properties). Each task close: tests pass, update plan/active_task, commit on main, compaction. Specs implemented at T8. Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Previous plan (V-Carve modes) completed and committed.
